using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// Batch 6: largest remaining gaps — Project/Pipeline/Workflow/Model/Comfy (+ light Asset).
/// </summary>
public sealed class Batch6CoverageTests : IDisposable
{
    private const string ApiPrompt = """{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"}}}""";
    private const string UiWorkflow = """{"nodes":[{"id":1,"type":"CheckpointLoaderSimple"}],"links":[]}""";
    private const string LoadPrompt = """{"1":{"class_type":"LoadImage","inputs":{"image":"x.png"}}}""";

    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly TagCommands _tags;
    private readonly ProjectCommands _projects;
    private readonly ProjectQueries _projectQueries;
    private readonly PipelineCommands _pipelines;
    private readonly PipelineQueries _pipelineQueries;
    private readonly WorkflowCommands _workflows;
    private readonly WorkflowQueries _workflowQueries;
    private readonly ModelCommands _models;
    private readonly ModelQueries _modelQueries;
    private readonly ComfyCloudJobCommands _jobCommands;
    private readonly ComfyCloudJobQueries _jobQueries;
    private readonly AppSettingsCommands _settingsCommands;
    private readonly AppSettingsQueries _settingsQueries;
    private readonly IDisposable _exifLifetime;
    private readonly ExiftoolWrapper _exif;
    private readonly HttpClient _seaweedHttp;
    private readonly QueueHttpHandler _seaweedHandler;
    private readonly SeaweedFSClient _seaweed;
    private readonly AssetQueries _assetQueries;
    private readonly AssetCommands _assetCommands;

    public Batch6CoverageTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-b6-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();
        _tags = new TagCommands(_options);
        (_exif, _, _exifLifetime) = FakeExiftoolFactory.Create();
        (_seaweedHttp, _seaweedHandler) = TestHttp.Create();
        _seaweed = new SeaweedFSClient(new SeaweedFSOptions
        {
            Host = "127.0.0.1",
            FilerPort = 8888,
            MasterPort = 9333,
            VolumePort = 8080,
            WeedExecutableName = "weed",
            WeedWorkingDirName = "seaweed",
            DataDirName = "data",
            AssetsDirName = "assets",
            ProcessRegistryPath = "process-registry.json"
        }, _seaweedHttp);
        _assetQueries = new AssetQueries(_exif, _seaweed, _options);
        _assetCommands = new AssetCommands(
            _options,
            _exif,
            _seaweed,
            new ThumbnailGenerator(),
            _tags,
            NullLogger<AssetCommands>.Instance);
        _workflowQueries = new WorkflowQueries(_options);
        _workflows = new WorkflowCommands(
            _options,
            _tags,
            new Lazy<ExiftoolWrapper>(() => _exif),
            new Lazy<SeaweedFSClient>(() => _seaweed),
            new Lazy<AssetQueries>(() => _assetQueries));
        _pipelineQueries = new PipelineQueries(_options);
        _pipelines = new PipelineCommands(_options, _pipelineQueries);
        _projectQueries = new ProjectQueries(_options);
        _projects = new ProjectCommands(
            _options,
            _projectQueries,
            assetCommands: new Lazy<AssetCommands>(() => _assetCommands),
            workflowCommands: new Lazy<WorkflowCommands>(() => _workflows),
            pipelineCommands: new Lazy<PipelineCommands>(() => _pipelines));
        _modelQueries = new ModelQueries(_options);
        _models = new ModelCommands(
            _options,
            _seaweed,
            new ThumbnailGenerator(),
            _modelQueries,
            _tags,
            NullLogger<ModelCommands>.Instance);
        _jobCommands = new ComfyCloudJobCommands(_options);
        _jobQueries = new ComfyCloudJobQueries(_options);
        _settingsCommands = new AppSettingsCommands(_options);
        _settingsQueries = new AppSettingsQueries(_options);
    }

    public void Dispose()
    {
        _seaweed.Dispose();
        _exifLifetime.Dispose();
        try
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath))
            {
                File.Delete(_dbPath);
            }
        }
        catch
        {
            // best-effort
        }
    }

    private ComfyCloudService CreateComfy(HttpClient http) =>
        new(
            _settingsCommands,
            _settingsQueries,
            new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance),
            new ComfyCloudOptions { BaseUrl = "https://cloud.comfy.org/" },
            _jobCommands,
            _jobQueries,
            _assetQueries,
            _workflowQueries,
            _projects,
            _pipelines,
            _pipelineQueries,
            _exif,
            _seaweed,
            NullLogger<ComfyCloudService>.Instance);

    private async Task SetLocalBaseAsync()
    {
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudBaseUrl,
            "http://127.0.0.1:8180/",
            CancellationToken.None);
    }

    private static JsonElement JE(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private async Task<long> InsertAssetAsync(string fileName, string hash, bool hasPrompt = false)
    {
        await using var connection = new SqliteConnection(SqliteHelper.BuildConnectionString(_dbPath));
        await connection.OpenAsync();
        await using var insert = connection.CreateCommand();
        insert.CommandText = $"""
            INSERT INTO {TAssets} (
                {TAssets_FileName}, {TAssets_FileType}, {TAssets_MIMEType}, {TAssets_ContentHash},
                {TAssets_IsNSFW}, {TAssets_SizeBytes}, {TAssets_AssetStorageKey}, {TAssets_ThumbnailStorageKey},
                {TAssets_PixelWidth}, {TAssets_PixelHeight}, {TAssets_UploadDate},
                {TAssets_HasWorkflow}, {TAssets_HasPrompt}
            ) VALUES (
                $fileName, 'image', 'image/png', $hash, 0, 10,
                'assets/' || $hash, 'thumbs/' || $hash, 1, 1, $upload, 0, $hasPrompt
            ) RETURNING {TAssets_Id}
            """;
        insert.Parameters.AddWithValue("$fileName", fileName);
        insert.Parameters.AddWithValue("$hash", hash);
        insert.Parameters.AddWithValue("$upload", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        insert.Parameters.AddWithValue("$hasPrompt", hasPrompt ? 1 : 0);
        return Convert.ToInt64(await insert.ExecuteScalarAsync());
    }

    // ---- ProjectCommands ----

    [Fact]
    public async Task Project_Update_RenameAndClearDescription()
    {
        var p = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "proj-update", Description = "old" },
            CancellationToken.None);

        await _projects.UpdateAsync(
            p.Id,
            new ProjectUpdateRequest { Name = "proj-renamed", Description = null },
            CancellationToken.None);

        var got = await _projectQueries.GetByIdAsync(p.Id, CancellationToken.None);
        Assert.Equal("proj-renamed", got.Name);
        Assert.True(string.IsNullOrEmpty(got.Description));
    }

    [Fact]
    public async Task Project_Update_NullRequest_Throws()
    {
        var p = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "proj-null" },
            CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => _projects.UpdateAsync(p.Id, null, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _projects.UpdateAsync(0, new ProjectUpdateRequest { Name = "x" }, CancellationToken.None));
    }

    [Fact]
    public async Task Project_LinkUnlinkPipeline()
    {
        var wf = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "pipe-link-wf", Prompt = JE(ApiPrompt) },
            CancellationToken.None);
        var pipe = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "linkable-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);
        var project = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "pipe-project" },
            CancellationToken.None);

        await _projects.LinkPipelineAsync(
            project.Id,
            new ProjectLinkPipelineRequest { PipelineId = pipe.Id },
            CancellationToken.None);
        var linked = await _projectQueries.GetByIdAsync(project.Id, CancellationToken.None);
        Assert.Equal(1, linked.PipelineCount);

        await _projects.UnlinkPipelineAsync(project.Id, pipe.Id, CancellationToken.None);
        var unlinked = await _projectQueries.GetByIdAsync(project.Id, CancellationToken.None);
        Assert.Equal(0, unlinked.PipelineCount);
    }

    [Fact]
    public async Task Project_AutoAttachJobFromPipeline()
    {
        var wf = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "auto-pipe-wf", Prompt = JE(ApiPrompt) },
            CancellationToken.None);
        var pipe = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "auto-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);
        var project = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "auto-pipe-proj" },
            CancellationToken.None);
        await _projects.LinkPipelineAsync(
            project.Id,
            new ProjectLinkPipelineRequest { PipelineId = pipe.Id },
            CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            "cloud-auto-pipe",
            null,
            "running",
            null,
            null,
            CancellationToken.None,
            sourceWorkflowId: wf.Id,
            pipelineId: pipe.Id,
            pipelineStageOrder: 0);

        await _projects.AutoAttachJobFromPipelineAsync(jobId, pipe.Id, CancellationToken.None);
        var jobs = await _jobQueries.ListRecentAsync(20, CancellationToken.None, project.Id);
        Assert.Contains(jobs, j => j.Id == jobId);
    }

    // ---- PipelineCommands ----

    [Fact]
    public async Task Pipeline_Update_RenamesAndReplacesStages()
    {
        var wf0 = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "upd-pipe-0", Prompt = JE(ApiPrompt) },
            CancellationToken.None);
        var wf1 = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "upd-pipe-1", Prompt = JE(LoadPrompt) },
            CancellationToken.None);
        var pipe = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "upd-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf0.Id }]
            },
            CancellationToken.None);

        await _pipelines.UpdateAsync(
            pipe.Id,
            new PipelineUpdateRequest
            {
                Name = "upd-pipe-new",
                Description = "desc",
                Stages =
                [
                    new PipelineStageWriteModel { WorkflowId = wf0.Id },
                    new PipelineStageWriteModel
                    {
                        WorkflowId = wf1.Id,
                        HandoffPins =
                        [
                            new PipelineHandoffPin
                            {
                                From = new() { NodeId = "1", Slot = 0 },
                                To = new() { NodeId = "1", Slot = 0 }
                            }
                        ]
                    }
                ]
            },
            CancellationToken.None);

        var got = await _pipelineQueries.GetByIdAsync(pipe.Id, CancellationToken.None);
        Assert.Equal("upd-pipe-new", got.Name);
        Assert.Equal("desc", got.Description);
        Assert.Equal(2, got.Stages.Count);
    }

    [Fact]
    public async Task Pipeline_Update_NullAndInvalid_Throw()
    {
        await Assert.ThrowsAsync<ServerException>(
            () => _pipelines.UpdateAsync(1, null, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _pipelines.UpdateAsync(0, new PipelineUpdateRequest { Name = "xxxxx" }, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _pipelines.CreateAsync(null, CancellationToken.None));
    }

    // ---- WorkflowCommands ----

    [Fact]
    public async Task Workflow_SaveFromAsset_UsesExifAndSeaweed()
    {
        var assetId = await InsertAssetAsync("wf.png", "hash-wf-save", hasPrompt: true);
        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3, 4], "image/png");

        var saved = await _workflows.SaveFromAssetAsync(
            assetId,
            new WorkflowSaveFromAssetRequest { Name = "saved-from-asset" },
            CancellationToken.None);

        Assert.Equal("saved-from-asset", saved.Name);
        Assert.True(saved.HasPrompt);
    }

    [Fact]
    public async Task Workflow_Update_ClearsWorkflowKeepsPrompt()
    {
        var created = await _workflows.CreateAsync(
            new WorkflowCreateRequest
            {
                Name = "upd-wf-keep",
                Prompt = JE(ApiPrompt),
                Workflow = JE(UiWorkflow)
            },
            CancellationToken.None);

        await _workflows.UpdateAsync(
            created.Id,
            new WorkflowUpdateRequest
            {
                Workflow = JsonDocument.Parse("null").RootElement.Clone()
            },
            CancellationToken.None);

        var got = await _workflowQueries.GetByIdAsync(created.Id, CancellationToken.None);
        Assert.True(got.HasPrompt);
        Assert.False(got.HasWorkflow);
    }

    [Fact]
    public async Task Workflow_Update_InvalidIdsAndBodies_Throw()
    {
        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.UpdateAsync(0, new WorkflowUpdateRequest(), CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.UpdateAsync(1, null, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.CreateAsync(null, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.DeleteAsync(0, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.DeleteAsync(999999, CancellationToken.None));
    }

    // ---- ModelCommands ----

    [Fact]
    public async Task Model_DeleteVersion_WithImages_DeletesSeaweedKeys()
    {
        var model = await _models.CreateAsync(
            new ModelCreateRequest { Name = "del-img-model" },
            CancellationToken.None);
        var version = await _models.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "LORA",
                Filename = "del-img.safetensors"
            },
            CancellationToken.None);

        // image upload
        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        await using var png = new MemoryStream();
        using (var image = new Image<Rgba32>(40, 30))
        {
            await image.SaveAsPngAsync(png);
        }

        png.Position = 0;
        await _models.SetVersionImageFromStreamAsync(model.Id, version.Id, png, CancellationToken.None);

        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);
        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);
        await _models.DeleteVersionAsync(model.Id, version.Id, CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => _modelQueries.GetVersionAsync(model.Id, version.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Model_Create_NullAndUploadThumbAlias()
    {
        await Assert.ThrowsAsync<ServerException>(
            () => _models.CreateAsync(null, CancellationToken.None));

        var model = await _models.CreateAsync(
            new ModelCreateRequest { Name = "thumb-alias" },
            CancellationToken.None);
        var version = await _models.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "Other",
                Filename = "thumb-alias.safetensors"
            },
            CancellationToken.None);

        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        await using var png = new MemoryStream();
        using (var image = new Image<Rgba32>(20, 20))
        {
            await image.SaveAsPngAsync(png);
        }

        var form = new FormFile(png, 0, png.Length, "file", "t.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };
        png.Position = 0;
        var updated = await _models.UploadVersionThumbnailAsync(
            model.Id, version.Id, form, CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(updated.ThumbnailStorageKey));
    }

    // ---- ComfyCloudService ----

    [Fact]
    public async Task Comfy_GetPromptAsync_FromAsset()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertAssetAsync("prompt.png", "hash-prompt", hasPrompt: true);
        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3], "image/png");
        var (http, _) = TestHttp.Create();
        var service = CreateComfy(http);

        var vm = await service.GetPromptAsync(assetId, CancellationToken.None);
        Assert.Equal(assetId, vm.AssetId);
        Assert.Equal(JsonValueKind.Object, vm.Prompt.ValueKind);
    }

    [Fact]
    public async Task Comfy_UploadLibraryAsset_StripMetadata_Default()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertAssetAsync("strip.png", "hash-strip");
        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, "payload"u8.ToArray(), "image/png");
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"lib-strip","name":"strip.png","hash":"x","tags":["input"],"created_new":true,"mime_type":"image/png"}""");
        var service = CreateComfy(http);

        var result = await service.UploadLibraryAssetAsync(assetId, null, CancellationToken.None);
        Assert.Equal("lib-strip", result.ComfyAssetId);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Comfy_GetPrompt_NoPrompt_Throws()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertAssetAsync("nop.png", "hash-nop", hasPrompt: false);
        var (http, _) = TestHttp.Create();
        var service = CreateComfy(http);
        var ex = await Assert.ThrowsAsync<ServerException>(
            () => service.GetPromptAsync(assetId, CancellationToken.None));
        Assert.Equal(ErrorCode.AssetHasNoPrompt, ex.Code);
    }

    [Fact]
    public async Task Comfy_TestConnection_HttpFailure_ReturnsNotOk()
    {
        await SetLocalBaseAsync();
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(_ => throw new HttpRequestException("refused"));
        var service = CreateComfy(http);
        var result = await service.TestConnectionAsync(CancellationToken.None);
        Assert.False(result.Ok);
        Assert.Contains("127.0.0.1", result.Message!);
    }

    [Fact]
    public async Task Comfy_GetCredits_BalanceNull_Unavailable()
    {
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudApiKey,
            "sk-test-abcdefghijklmnopqrstuvwxyz",
            CancellationToken.None);
        var (http, handler) = TestHttp.Create();
        // balance 404 → timeseries without summary.balance
        handler.Enqueue(HttpStatusCode.NotFound);
        handler.Enqueue(HttpStatusCode.OK, """{"summary":{}}""");
        var service = CreateComfy(http);
        var bal = await service.GetCreditsBalanceAsync(CancellationToken.None);
        Assert.False(bal.Available);
    }

    [Fact]
    public async Task Comfy_GetJobPrompt_SaveFormat_Throws()
    {
        await SetLocalBaseAsync();
        var jobId = await _jobCommands.InsertAsync(
            "cloud-save-fmt",
            null,
            "succeeded",
            null,
            null,
            CancellationToken.None);
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"format":"save","workflow":{"nodes":[],"links":[]}}""");
        var service = CreateComfy(http);
        await Assert.ThrowsAsync<ServerException>(
            () => service.GetJobPromptAsync(jobId, CancellationToken.None));
    }

    // ---- ComfyCloudClient ----

    [Fact]
    public async Task ComfyClient_GetJob_AndCancel_HttpErrors()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.NotFound, "missing");
        handler.Enqueue(HttpStatusCode.BadGateway, "down");
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);

        await Assert.ThrowsAsync<ServerException>(
            () => client.GetJobAsync("http://127.0.0.1:8180/", null, "j1", CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => client.CancelJobAsync("http://127.0.0.1:8180/", null, "j1", CancellationToken.None));
    }

    [Fact]
    public async Task ComfyClient_GetJobWorkflow_HttpError()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.InternalServerError, "boom");
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);
        await Assert.ThrowsAsync<ServerException>(
            () => client.GetJobWorkflowAsync("http://127.0.0.1:8180/", "k", "j1", CancellationToken.None));
    }

    [Fact]
    public async Task ComfyClient_UploadLibrary_ConflictAfterReupload_Throws()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"id":"old","name":"a.png","hash":"h1","tags":["x"],"created_new":false}""");
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"hash","name":"a.png","hash":"h1","tags":["x"],"created_new":false}""");
        handler.Enqueue(HttpStatusCode.NoContent);
        handler.Enqueue(HttpStatusCode.NoContent);
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"again","name":"a.png","hash":"h1","tags":["x"],"created_new":false}""");
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);

        var ex = await Assert.ThrowsAsync<ServerException>(
            () => client.UploadLibraryAssetAsync(
                "https://cloud.comfy.org/",
                "key",
                [1, 2, 3],
                "image/png",
                "a.png",
                CancellationToken.None));
        Assert.Equal(ErrorCode.ComfyCloudRequestFailed, ex.Code);
        Assert.Equal(StatusCodes.Status409Conflict, ex.StatusCode);
    }

    // ---- AssetCommands light ----

    [Fact]
    public async Task Asset_Update_CommentAndNsfw()
    {
        // insert via SQL then update through commands (no seaweed needed for metadata update)
        var id = await InsertAssetAsync("upd.png", "hash-upd-asset");
        await _assetCommands.UpdateAssetAsync(
            id,
            new AssetUpdateRequest { Comment = "hi", IsNSFW = true, Tags = ["t1"] },
            CancellationToken.None);
        var got = await _assetQueries.GetAssetByIdAsync(id, CancellationToken.None);
        Assert.Equal("hi", got.Comment);
        Assert.True(got.IsNSFW);
        Assert.Contains(got.Tags!, t => t.Name == "t1");
    }
}
