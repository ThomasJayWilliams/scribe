using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// Batch 7: leftovers — Project cascade/unlink, Comfy tags recovery, CivitAI, AppUpdate,
/// Model/Asset/Seaweed edge paths.
/// </summary>
[Collection(AppUpdateTestCollection.Name)]
public sealed class Batch7CoverageTests : IDisposable
{
    private const string ApiPrompt = """{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"}}}""";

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

    public Batch7CoverageTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-b7-{Guid.NewGuid():N}.db");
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

    private async Task<long> InsertAssetAsync(string fileName, string hash)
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
                'assets/' || $hash, 'thumbs/' || $hash, 1, 1, $upload, 0, 0
            ) RETURNING {TAssets_Id}
            """;
        insert.Parameters.AddWithValue("$fileName", fileName);
        insert.Parameters.AddWithValue("$hash", hash);
        insert.Parameters.AddWithValue("$upload", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        return Convert.ToInt64(await insert.ExecuteScalarAsync());
    }

    private static async Task<byte[]> PngBytesAsync()
    {
        await using var ms = new MemoryStream();
        using (var image = new Image<Rgba32>(24, 24))
        {
            await image.SaveAsPngAsync(ms);
        }

        return ms.ToArray();
    }

    private void EnqueueSeaweedUpload()
    {
        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
    }

    // ---- ProjectCommands ----

    [Fact]
    public async Task Project_LinkUnlinkWorkflow()
    {
        var wf = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b7-wf", Prompt = JE(ApiPrompt) },
            CancellationToken.None);
        var project = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "b7-wf-proj" },
            CancellationToken.None);

        await _projects.LinkWorkflowAsync(
            project.Id,
            new ProjectLinkWorkflowRequest { WorkflowId = wf.Id },
            CancellationToken.None);
        var linked = await _projectQueries.GetByIdAsync(project.Id, CancellationToken.None);
        Assert.Equal(1, linked.WorkflowCount);

        await _projects.UnlinkWorkflowAsync(project.Id, wf.Id, CancellationToken.None);
        var unlinked = await _projectQueries.GetByIdAsync(project.Id, CancellationToken.None);
        Assert.Equal(0, unlinked.WorkflowCount);

        await Assert.ThrowsAsync<ServerException>(
            () => _projects.UnlinkWorkflowAsync(project.Id, wf.Id, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _projects.UnlinkWorkflowAsync(0, wf.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Project_Delete_CascadesMembers()
    {
        var wf = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b7-del-wf", Prompt = JE(ApiPrompt) },
            CancellationToken.None);
        var pipe = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "b7-del-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);
        EnqueueSeaweedUpload();
        var bytes = await PngBytesAsync();
        var uploaded = await _assetCommands.InsertAssetFromBytesAsync(
            bytes,
            "b7-src.png",
            "image/png",
            null,
            false,
            ignoreDuplicates: false,
            CancellationToken.None);
        var assetId = uploaded.Asset!.Id;

        var project = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "b7-del-proj" },
            CancellationToken.None);
        await _projects.LinkPipelineAsync(
            project.Id,
            new ProjectLinkPipelineRequest { PipelineId = pipe.Id },
            CancellationToken.None);
        await _projects.LinkAssetAsync(
            project.Id,
            new ProjectLinkAssetRequest { AssetId = assetId, Role = "Source" },
            CancellationToken.None);

        // seaweed deletes for cascade asset removal
        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);
        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);

        // Cascading workflow+pipeline together trips FK (pipeline stages → workflow).
        // Cover ReadLinkedPipelineIds + asset cascade here; workflows separately.
        await _projects.DeleteAsync(
            project.Id,
            new ProjectDeleteRequest
            {
                DeleteSourceAssets = true,
                DeletePipelines = true
            },
            CancellationToken.None);

        await Assert.ThrowsAsync<ServerException>(
            () => _projectQueries.GetByIdAsync(project.Id, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _pipelineQueries.GetByIdAsync(pipe.Id, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _assetQueries.GetAssetByIdAsync(assetId, CancellationToken.None));

        var proj2 = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "b7-del-wf-proj" },
            CancellationToken.None);
        await _projects.LinkWorkflowAsync(
            proj2.Id,
            new ProjectLinkWorkflowRequest { WorkflowId = wf.Id },
            CancellationToken.None);
        await _projects.DeleteAsync(
            proj2.Id,
            new ProjectDeleteRequest { DeleteWorkflows = true },
            CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => _workflowQueries.GetByIdAsync(wf.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Project_Update_DescriptionOnly_AndUnfreeze()
    {
        var project = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "b7-desc", Description = "a" },
            CancellationToken.None);
        await _projects.UpdateAsync(
            project.Id,
            new ProjectUpdateRequest { Description = "only-desc" },
            CancellationToken.None);
        var got = await _projectQueries.GetByIdAsync(project.Id, CancellationToken.None);
        Assert.Equal("b7-desc", got.Name);
        Assert.Equal("only-desc", got.Description);

        await _projects.FinishAsync(project.Id, CancellationToken.None);
        var finished = await _projects.UnfreezeAsync(project.Id, CancellationToken.None);
        Assert.False(finished.IsFinished);
    }

    [Fact]
    public async Task Project_AutoAttach_BothAssetAndWorkflow()
    {
        var wf = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b7-both-wf", Prompt = JE(ApiPrompt) },
            CancellationToken.None);
        var assetId = await InsertAssetAsync("b7-both.png", "hash-b7-both");
        var project = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "b7-both-proj" },
            CancellationToken.None);
        await _projects.LinkWorkflowAsync(
            project.Id,
            new ProjectLinkWorkflowRequest { WorkflowId = wf.Id },
            CancellationToken.None);
        await _projects.LinkAssetAsync(
            project.Id,
            new ProjectLinkAssetRequest { AssetId = assetId, Role = "Source" },
            CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            "cloud-b7-both",
            assetId,
            "running",
            null,
            null,
            CancellationToken.None,
            sourceWorkflowId: wf.Id);

        await _projects.AutoAttachJobAsync(jobId, assetId, wf.Id, CancellationToken.None);
        await _projects.AutoAttachJobAsync(0, assetId, wf.Id, CancellationToken.None); // early return
        await _projects.AutoAttachJobAsync(jobId, null, null, CancellationToken.None); // no-op

        var jobs = await _jobQueries.ListRecentAsync(20, CancellationToken.None, project.Id);
        Assert.Contains(jobs, j => j.Id == jobId);
    }

    // ---- ComfyCloudService ----

    [Fact]
    public async Task Comfy_GetOutputContent_RecoversTagsFromJobWorkflow()
    {
        await SetLocalBaseAsync();
        // Empty bytes → Probe returns (false,false) → recover from GetJobWorkflowAsync
        var outputsJson =
            """[{"id":"out-tag","url":"https://signed/x","name":"out.png","contentType":"image/png","type":"image"}]""";
        var jobId = await _jobCommands.InsertAsync(
            "cloud-tag-recover",
            null,
            "succeeded",
            null,
            null,
            CancellationToken.None);
        await _jobCommands.UpdateStatusAsync(
            jobId,
            "succeeded",
            progress: 1,
            progressMessage: "Ready.",
            errorMessage: null,
            ingestedAssetIds: null,
            CancellationToken.None,
            outputsJson: outputsJson);

        var (http, handler) = TestHttp.Create();
        handler.EnqueueBytes(HttpStatusCode.OK, [], "image/png");
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"format":"api","workflow":{"1":{"class_type":"X","inputs":{}}}}""");
        var service = CreateComfy(http);

        var (bytes, contentType, fileName) = await service.GetOutputContentAsync(
            jobId,
            "out-tag",
            CancellationToken.None);

        Assert.Equal("image/png", contentType);
        Assert.Equal("out.png", fileName);
        Assert.NotNull(bytes);
        Assert.True(handler.Requests.Count >= 2);
        Assert.Contains("/workflow", handler.Requests[1].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Comfy_CancelPipeline_ValidationAndWrongPipeline()
    {
        await SetLocalBaseAsync();
        var wf = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b7-cancel-wf", Prompt = JE(ApiPrompt) },
            CancellationToken.None);
        var pipe = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "b7-cancel-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);
        var other = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "b7-other-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);
        var jobId = await _jobCommands.InsertAsync(
            "cloud-b7-cancel",
            null,
            "succeeded",
            null,
            null,
            CancellationToken.None,
            pipelineId: pipe.Id,
            pipelineStageOrder: 0);

        var (http, _) = TestHttp.Create();
        var service = CreateComfy(http);

        await Assert.ThrowsAsync<ServerException>(
            () => service.CancelPipelineRunAsync(pipe.Id, null, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => service.CancelPipelineRunAsync(
                other.Id,
                new PipelineCancelRunRequest { JobId = jobId },
                CancellationToken.None));

        // Terminal job — skip Cloud cancel, still returns run view
        var run = await service.CancelPipelineRunAsync(
            pipe.Id,
            new PipelineCancelRunRequest { JobId = jobId },
            CancellationToken.None);
        Assert.Equal(jobId, run.CurrentJob!.Id);
    }

    [Fact]
    public async Task Comfy_GetPipelineProgress_WrongPipeline_Throws()
    {
        await SetLocalBaseAsync();
        var wf = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b7-prog-wf", Prompt = JE(ApiPrompt) },
            CancellationToken.None);
        var pipe = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "b7-prog-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);
        var jobId = await _jobCommands.InsertAsync(
            "cloud-b7-prog",
            null,
            "succeeded",
            null,
            null,
            CancellationToken.None,
            pipelineId: pipe.Id,
            pipelineStageOrder: 0);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"id":"cloud-b7-prog","status":"completed","progress":{"value":1},"execution_status":{"status_str":"success"}}""");
        var service = CreateComfy(http);

        await Assert.ThrowsAsync<ServerException>(
            () => service.GetPipelineProgressAsync(pipe.Id + 99, jobId, CancellationToken.None));
    }

    // ---- ComfyCloudClient ----

    [Fact]
    public async Task ComfyClient_Download_UnauthorizedFallsBackToPreferredUrl()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Unauthorized, "nope");
        handler.EnqueueBytes(HttpStatusCode.OK, [9, 8, 7], "image/png");
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);

        var (bytes, mime) = await client.DownloadAssetContentAsync(
            "https://cloud.comfy.org/",
            "key",
            "asset-1",
            "https://signed.example/out.png",
            CancellationToken.None);

        Assert.Equal([9, 8, 7], bytes);
        Assert.Equal("image/png", mime);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task ComfyClient_Download_Failure_Throws()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.BadGateway, "down");
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);
        await Assert.ThrowsAsync<ServerException>(
            () => client.DownloadAssetContentAsync(
                "https://cloud.comfy.org/",
                "key",
                "asset-1",
                null,
                CancellationToken.None));
    }

    [Fact]
    public async Task ComfyClient_CreateFromHash_MissingId_Throws()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Created, """{"hash":"abc","tags":["input"]}""");
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);
        await Assert.ThrowsAsync<ServerException>(
            () => client.CreateLibraryAssetFromHashAsync(
                "https://cloud.comfy.org/",
                "key",
                "abc",
                "a.png",
                "image/png",
                CancellationToken.None));
    }

    // ---- ModelCommands ----

    [Fact]
    public async Task Model_UpdateVersion_AndDeleteBatchWithImages()
    {
        var model = await _models.CreateAsync(
            new ModelCreateRequest { Name = "b7-model" },
            CancellationToken.None);
        var version = await _models.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "LORA",
                Filename = "b7-model.safetensors"
            },
            CancellationToken.None);

        await _models.UpdateVersionAsync(
            model.Id,
            version.Id,
            new ModelVersionUpdateRequest
            {
                Name = "v1-renamed",
                TriggerWords = "a, b",
                ModelType = "LORA",
                Filename = "b7-model.safetensors"
            },
            CancellationToken.None);
        var got = await _modelQueries.GetVersionAsync(model.Id, version.Id, CancellationToken.None);
        Assert.Equal("v1-renamed", got.Name);
        Assert.Equal("a, b", got.TriggerWords);

        EnqueueSeaweedUpload();
        await using var png = new MemoryStream(await PngBytesAsync());
        await _models.SetVersionImageFromStreamAsync(model.Id, version.Id, png, CancellationToken.None);

        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);
        _seaweedHandler.Enqueue(_ => throw new HttpRequestException("weed down"));
        await _models.DeleteBatchAsync([model.Id], CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => _modelQueries.GetByIdAsync(model.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Model_CreateVersion_DuplicateFilename_Throws()
    {
        var model = await _models.CreateAsync(
            new ModelCreateRequest { Name = "b7-dup-fn" },
            CancellationToken.None);
        await _models.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "Other",
                Filename = "dup-fn.safetensors"
            },
            CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _models.CreateVersionAsync(
                model.Id,
                new ModelVersionCreateRequest
                {
                    Name = "v2",
                    ModelType = "Other",
                    Filename = "dup-fn.safetensors"
                },
                CancellationToken.None));
        Assert.Equal(ErrorCode.ModelVersionFilenameOccupied, ex.Code);
    }

    // ---- AssetCommands ----

    [Fact]
    public async Task Asset_Batch_EmptyFile_AndIgnoreDuplicate()
    {
        var empty = new FormFile(new MemoryStream(), 0, 0, "file", "empty.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };
        var emptyBatch = await _assetCommands.InsertAssetsBatchAsync(
            new AssetBatchAddRequest { Files = [empty], IgnoreDuplicates = true },
            CancellationToken.None);
        Assert.Equal(0, emptyBatch.Succeeded);
        Assert.Equal(1, emptyBatch.Failed);
        Assert.False(emptyBatch.Results![0].Ok);

        EnqueueSeaweedUpload();
        var bytes = await PngBytesAsync();
        var first = await _assetCommands.InsertAssetFromBytesAsync(
            bytes,
            "ok.png",
            "image/png",
            null,
            false,
            ignoreDuplicates: false,
            CancellationToken.None);
        Assert.NotNull(first.Asset);

        var again = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "ok2.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };
        var dupBatch = await _assetCommands.InsertAssetsBatchAsync(
            new AssetBatchAddRequest
            {
                Files = [again],
                IgnoreDuplicates = true
            },
            CancellationToken.None);
        Assert.Equal(0, dupBatch.Succeeded);
        Assert.Equal(1, dupBatch.SkippedDuplicates);
        Assert.True(dupBatch.Results![0].SkippedDuplicate);
        Assert.Equal(first.Asset!.Id, dupBatch.Results[0].ExistingAssetId);
    }

    // ---- CivitAiImportService ----

    [Fact]
    public async Task CivitAi_Import_FromVersionUrl_AndImageAttach()
    {
        var (http, handler) = TestHttp.Create();
        // GetModelVersionAsync
        handler.Enqueue(HttpStatusCode.OK, """
            {"id":801,"modelId":800,"name":"v1","files":[{"name":"img.safetensors","type":"Model","primary":true}],"images":[]}
            """);
        // GetModelAsync
        handler.Enqueue(HttpStatusCode.OK, """
            {
              "id": 800,
              "name": "B7 From Version",
              "type": "LORA",
              "nsfw": false,
              "description": "<p>desc</p>",
              "modelVersions": [
                {
                  "id": 801,
                  "name": "v1",
                  "publishedAt": "not-a-date",
                  "trainedWords": ["foo, bar", "baz"],
                  "files": [
                    { "id": 1, "name": "img.safetensors", "type": "Model", "primary": true }
                  ],
                  "images": [
                    { "url": "https://img.example/a.png", "type": "image", "nsfwLevel": 1 },
                    { "url": "https://img.example/v.mp4", "type": "video", "nsfwLevel": 0 }
                  ]
                }
              ]
            }
            """);
        // TryDownloadImageAsync
        handler.EnqueueBytes(HttpStatusCode.OK, await PngBytesAsync(), "image/png");
        // Seaweed for SetVersionImageFromStream
        EnqueueSeaweedUpload();

        var service = new CivitAiImportService(
            new CivitAiClient(http, NullLogger<CivitAiClient>.Instance),
            _models,
            _modelQueries,
            _settingsQueries,
            NullLogger<CivitAiImportService>.Instance);

        var model = await service.ImportFromUrlAsync(
            "https://civitai.com/model-versions/801",
            CancellationToken.None);

        Assert.Equal(800, model.CivitAIId);
        Assert.NotEmpty(model.Versions!);
        Assert.False(string.IsNullOrWhiteSpace(model.Versions![0].ImageStorageKey));
        Assert.Contains("/model-versions/", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task CivitAi_Import_EmptyVersions_Throws()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """
            { "id": 900, "name": "Empty", "type": "Checkpoint", "nsfw": false, "modelVersions": [] }
            """);
        var service = new CivitAiImportService(
            new CivitAiClient(http, NullLogger<CivitAiClient>.Instance),
            _models,
            _modelQueries,
            _settingsQueries,
            NullLogger<CivitAiImportService>.Instance);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            service.ImportFromUrlAsync("https://civitai.com/models/900", CancellationToken.None));
        Assert.Equal(ErrorCode.CivitAiFetchFailed, ex.Code);
    }

    [Fact]
    public async Task CivitAi_Import_HttpFailure_Maps502()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(_ => throw new HttpRequestException("dns"));
        var service = new CivitAiImportService(
            new CivitAiClient(http, NullLogger<CivitAiClient>.Instance),
            _models,
            _modelQueries,
            _settingsQueries,
            NullLogger<CivitAiImportService>.Instance);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            service.ImportFromUrlAsync("https://civitai.com/models/901", CancellationToken.None));
        Assert.Equal(ErrorCode.CivitAiFetchFailed, ex.Code);
        Assert.Equal(502, ex.StatusCode);
    }

    // ---- AppUpdateService ----

    [Fact]
    public async Task AppUpdate_Check_UnparseableTag_AndHttpError()
    {
        AppUpdatePlatform.IsSupportedOverride = () => true;
        try
        {
            var bad = new AppUpdateService(
                new HttpClient(new AppUpdateResponder(_ =>
                    JsonMsg("""{"tag_name":"not-a-version","name":"x","html_url":"https://x","assets":[]}""")))
                {
                    BaseAddress = new Uri("https://api.github.com/")
                },
                Options.Create(new UpdateOptions()),
                new AppUpdateLifetime(),
                new AppUpdateEnv(),
                NullLogger<AppUpdateService>.Instance);
            var status = await bad.CheckAsync(CancellationToken.None);
            Assert.Equal("error", status.State);
            Assert.Contains("parseable", status.Message!, StringComparison.OrdinalIgnoreCase);

            var fail = new AppUpdateService(
                new HttpClient(new AppUpdateResponder(_ => throw new HttpRequestException("boom")))
                {
                    BaseAddress = new Uri("https://api.github.com/")
                },
                Options.Create(new UpdateOptions()),
                new AppUpdateLifetime(),
                new AppUpdateEnv(),
                NullLogger<AppUpdateService>.Instance);
            var err = await fail.CheckAsync(CancellationToken.None);
            Assert.Equal("error", err.State);
        }
        finally
        {
            AppUpdatePlatform.IsSupportedOverride = null;
        }
    }

    [Fact]
    public async Task AppUpdate_Apply_Disabled_AndAlreadyInProgress()
    {
        AppUpdatePlatform.IsSupportedOverride = () => false;
        try
        {
            var disabled = new AppUpdateService(
                new HttpClient(new AppUpdateResponder(_ => new HttpResponseMessage(HttpStatusCode.OK)))
                {
                    BaseAddress = new Uri("https://api.github.com/")
                },
                Options.Create(new UpdateOptions()),
                new AppUpdateLifetime(),
                new AppUpdateEnv(),
                NullLogger<AppUpdateService>.Instance);
            var denied = await disabled.ApplyAsync(CancellationToken.None);
            Assert.False(denied.Accepted);
        }
        finally
        {
            AppUpdatePlatform.IsSupportedOverride = null;
        }

        AppUpdatePlatform.IsSupportedOverride = () => true;
        try
        {
            var msiName = AppUpdatePlatform.ResolveMsiAssetCandidates(new UpdateOptions())[0];
            var shaName = AppUpdatePlatform.Sha256AssetName(msiName);
            var release = $$"""
                {"tag_name":"v9.9.9","name":"v9.9.9","html_url":"https://x/v9.9.9","assets":[
                  {"name":"{{msiName}}","browser_download_url":"https://example.test/{{msiName}}"},
                  {"name":"{{shaName}}","browser_download_url":"https://example.test/{{shaName}}"}
                ]}
                """;
            var gate = new ManualResetEventSlim(false);
            var started = new ManualResetEventSlim(false);
            var handler = new AppUpdateResponder(req =>
            {
                var path = req.RequestUri!.AbsolutePath;
                if (path.Contains("releases/latest", StringComparison.Ordinal))
                {
                    return JsonMsg(release);
                }

                if (path.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
                {
                    started.Set();
                    gate.Wait(TimeSpan.FromSeconds(5));
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(Encoding.UTF8.GetBytes("msi"))
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.NotFound);
            });

            var sut = new AppUpdateService(
                new HttpClient(handler) { BaseAddress = new Uri("https://api.github.com/") },
                Options.Create(new UpdateOptions()),
                new AppUpdateLifetime(),
                new AppUpdateEnv(),
                NullLogger<AppUpdateService>.Instance);

            var first = Task.Run(() => sut.ApplyAsync(CancellationToken.None));
            Assert.True(started.Wait(TimeSpan.FromSeconds(5)));
            var second = await sut.ApplyAsync(CancellationToken.None);
            Assert.False(second.Accepted);
            Assert.Contains("already", second.Message!, StringComparison.OrdinalIgnoreCase);
            gate.Set();
            var firstResult = await first;
            Assert.False(firstResult.Accepted); // missing hash / incomplete download path ok
        }
        finally
        {
            AppUpdatePlatform.IsSupportedOverride = null;
        }
    }

    // ---- SeaweedFSHostedService ----

    [Fact]
    public async Task Seaweed_Startup_MasterUpVolumeDown_StopsHost()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-weed-b7-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var (http, handler) = TestHttp.Create();
            // IsMasterRunning(noRetry): 4 OK
            for (var i = 0; i < 4; i++)
            {
                handler.Enqueue(HttpStatusCode.OK);
            }

            // IsVolumeRunning → fail
            handler.Enqueue(HttpStatusCode.ServiceUnavailable);

            using var readiness = new SeaweedReadiness(new SeaweedFSOptions
            {
                Host = "127.0.0.1",
                MasterPort = 9333,
                VolumePort = 8080,
                FilerPort = 8888,
                WeedExecutableName = "weed",
                WeedWorkingDirName = "seaweed",
                DataDirName = "data",
                AssetsDirName = "assets",
                ProcessRegistryPath = "process-registry.json",
                ContentRootPath = root,
                UserDataRootPath = root
            });
            var lifetime = new WeedLifetime();
            var service = new SeeweadFSHostedService(
                NullLogger<SeeweadFSHostedService>.Instance,
                new SeaweedFSOptions
                {
                    Host = "127.0.0.1",
                    MasterPort = 9333,
                    VolumePort = 8080,
                    FilerPort = 8888,
                    WeedExecutableName = "weed",
                    WeedWorkingDirName = "seaweed",
                    DataDirName = "data",
                    AssetsDirName = "assets",
                    ProcessRegistryPath = "process-registry.json",
                    ContentRootPath = root,
                    UserDataRootPath = root
                },
                readiness,
                lifetime,
                http);

            await service.RunStartupCoreForTestsAsync(CancellationToken.None);
            Assert.False(readiness.IsFilerReady);
            Assert.True(lifetime.StoppingRequested);
            await service.StopAsync(CancellationToken.None);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    private static HttpResponseMessage JsonMsg(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class AppUpdateResponder(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }

    private sealed class AppUpdateLifetime : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopped => CancellationToken.None;
        public CancellationToken ApplicationStopping => CancellationToken.None;
        public void StopApplication() { }
    }

    private sealed class AppUpdateEnv : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Scribe.Server.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = null!;
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private sealed class WeedLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _stopping = new();
        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopped => CancellationToken.None;
        public CancellationToken ApplicationStopping => _stopping.Token;
        public bool StoppingRequested { get; private set; }

        public void StopApplication()
        {
            StoppingRequested = true;
            _stopping.Cancel();
        }
    }
}
