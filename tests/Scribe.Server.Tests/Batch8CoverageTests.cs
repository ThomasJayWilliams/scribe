using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// Batch 8: Comfy/Project/Model/Seaweed/Exif/AppUpdate leftovers.
/// </summary>
[Collection(AppUpdateTestCollection.Name)]
public sealed class Batch8CoverageTests : IDisposable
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

    public Batch8CoverageTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-b8-{Guid.NewGuid():N}.db");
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
        using (var image = new Image<Rgba32>(16, 16))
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

    private static string FullDirListing(int count)
    {
        var sb = new StringBuilder("{\"Entries\":[");
        for (var i = 0; i < count; i++)
        {
            if (i > 0)
            {
                sb.Append(',');
            }

            sb.Append($"{{\"FullPath\":\"/x/{i}\"}}");
        }

        sb.Append("]}");
        return sb.ToString();
    }

    // ---- ComfyCloudService ----

    [Fact]
    public async Task Comfy_GetJobPrompt_InvalidStored_AndEmptyCloudId()
    {
        await SetLocalBaseAsync();
        var badId = await _jobCommands.InsertAsync(
            "cloud-bad-prompt",
            null,
            "succeeded",
            null,
            "{not-json",
            CancellationToken.None);
        var (http, _) = TestHttp.Create();
        var service = CreateComfy(http);
        await Assert.ThrowsAsync<ServerException>(
            () => service.GetJobPromptAsync(badId, CancellationToken.None));

        var emptyCloud = await _jobCommands.InsertAsync(
            " ",
            null,
            "succeeded",
            null,
            null,
            CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => service.GetJobPromptAsync(emptyCloud, CancellationToken.None));
    }

    [Fact]
    public async Task Comfy_GetJobPrompt_RecoversApiFormat()
    {
        await SetLocalBaseAsync();
        var jobId = await _jobCommands.InsertAsync(
            "cloud-recover-api",
            null,
            "succeeded",
            null,
            null,
            CancellationToken.None);
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"format":"api","workflow":{"1":{"class_type":"X","inputs":{}}}}""");
        var service = CreateComfy(http);
        var vm = await service.GetJobPromptAsync(jobId, CancellationToken.None);
        Assert.Equal(JsonValueKind.Object, vm.Prompt.ValueKind);
    }

    [Fact]
    public async Task Comfy_GetOutput_RecoversSaveFormatWorkflow()
    {
        await SetLocalBaseAsync();
        var outputsJson =
            """[{"id":"out-save","url":"https://signed/x","name":"out.png","contentType":"image/png","type":"image"}]""";
        var jobId = await _jobCommands.InsertAsync(
            "cloud-save-tag",
            null,
            "succeeded",
            null,
            null,
            CancellationToken.None);
        await _jobCommands.UpdateStatusAsync(
            jobId, "succeeded", 1, "Ready.", null, null, CancellationToken.None, outputsJson: outputsJson);

        var (http, handler) = TestHttp.Create();
        handler.EnqueueBytes(HttpStatusCode.OK, [], "image/png");
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"format":"save","workflow":{"nodes":[],"links":[]}}""");
        var service = CreateComfy(http);
        var (bytes, _, name) = await service.GetOutputContentAsync(jobId, "out-save", CancellationToken.None);
        Assert.Equal("out.png", name);
        Assert.NotNull(bytes);
        Assert.Contains("/workflow", handler.Requests[1].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Comfy_GetOutput_CopiesWorkflowFromSourceAsset()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertAssetAsync("src-wf.png", "hash-src-wf");
        var outputsJson =
            """[{"id":"out-src","url":"https://signed/x","name":"out.png","contentType":"image/png","type":"image"}]""";
        var jobId = await _jobCommands.InsertAsync(
            "cloud-src-wf",
            assetId,
            "succeeded",
            null,
            null,
            CancellationToken.None);
        await _jobCommands.UpdateStatusAsync(
            jobId, "succeeded", 1, "Ready.", null, null, CancellationToken.None, outputsJson: outputsJson);

        var (http, handler) = TestHttp.Create();
        handler.EnqueueBytes(HttpStatusCode.OK, [], "image/png");
        handler.Enqueue(HttpStatusCode.NotFound, "no workflow");
        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3], "image/png");
        var service = CreateComfy(http);

        var (bytes, _, _) = await service.GetOutputContentAsync(jobId, "out-src", CancellationToken.None);
        Assert.NotNull(bytes);
    }

    [Fact]
    public async Task Comfy_UploadLibrary_LongName_AndSeaweedFail()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertAssetAsync("lib.png", "hash-lib-b8");
        var (http, _) = TestHttp.Create();
        var service = CreateComfy(http);

        var longName = new string('a', 260) + ".png";
        await Assert.ThrowsAsync<ServerException>(
            () => service.UploadLibraryAssetAsync(
                assetId,
                new ComfyCloudUploadAssetRequest { FileName = longName, StripMetadata = false },
                CancellationToken.None));

        _seaweedHandler.Enqueue(_ => throw new HttpRequestException("down"));
        await Assert.ThrowsAsync<ServerException>(
            () => service.UploadLibraryAssetAsync(
                assetId,
                new ComfyCloudUploadAssetRequest { StripMetadata = false },
                CancellationToken.None));
    }

    [Fact]
    public async Task Comfy_GetCredits_NoKey_AndHttpFailure()
    {
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudBaseUrl,
            "https://cloud.comfy.org/",
            CancellationToken.None);
        // no API key
        var (http1, _) = TestHttp.Create();
        var noKey = await CreateComfy(http1).GetCreditsBalanceAsync(CancellationToken.None);
        Assert.False(noKey.Available);
        Assert.Contains("API key", noKey.Message!, StringComparison.OrdinalIgnoreCase);

        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudApiKey,
            "sk-test-abcdefghijklmnopqrstuvwxyz",
            CancellationToken.None);
        var (http2, handler) = TestHttp.Create();
        handler.Enqueue(_ => throw new HttpRequestException("refused"));
        var fail = await CreateComfy(http2).GetCreditsBalanceAsync(CancellationToken.None);
        Assert.False(fail.Available);
    }

    // ---- ComfyCloudClient ----

    [Fact]
    public async Task ComfyClient_UploadLibrary_DeleteFailureStillReuploads()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"id":"old","name":"a.png","hash":"h1","tags":["x"],"created_new":false}""");
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"hash","name":"a.png","hash":"h1","tags":["x"],"created_new":false}""");
        // deletes fail with 500 — logged, continue
        handler.Enqueue(HttpStatusCode.InternalServerError, "nope");
        handler.Enqueue(HttpStatusCode.InternalServerError, "nope");
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"new","name":"a.png","hash":"h1","tags":["input"],"created_new":true}""");
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);
        var dto = await client.UploadLibraryAssetAsync(
            "https://cloud.comfy.org/",
            "key",
            [1, 2, 3],
            "image/png",
            "a.png",
            CancellationToken.None);
        Assert.Equal("new", dto.Id);
    }

    [Fact]
    public async Task ComfyClient_UploadAsset_HttpError_AndWeirdFileName()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.BadRequest, "bad");
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);
        await Assert.ThrowsAsync<ServerException>(
            () => client.UploadAssetAsync(
                "http://127.0.0.1:8180/",
                null,
                [1],
                "image/png",
                "  ",
                CancellationToken.None));

        // long stem triggers MakeImportedDisplayName truncation path via library upload
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"id":"old","name":"x.png","hash":"h2","tags":[],"created_new":false}""");
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"imp","name":"x.png","hash":"h2","tags":["input"],"created_new":true}""");
        var longStem = new string('z', 300) + ".png";
        var dto = await client.UploadLibraryAssetAsync(
            "https://cloud.comfy.org/",
            "key",
            [1],
            null!,
            longStem,
            CancellationToken.None);
        Assert.Equal("imp", dto.Id);
    }

    [Fact]
    public async Task ComfyClient_Download_SignedFallbackFails()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Unauthorized, "no");
        handler.Enqueue(HttpStatusCode.Forbidden, "signed-fail");
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);
        await Assert.ThrowsAsync<ServerException>(
            () => client.DownloadAssetContentAsync(
                "https://cloud.comfy.org/",
                "key",
                "a1",
                "https://signed.example/x",
                CancellationToken.None));
    }

    // ---- ProjectCommands ----

    [Fact]
    public async Task Project_UnlinkAsset_AllRoles_AndNotFound()
    {
        var assetId = await InsertAssetAsync("ua.png", "hash-ua");
        var project = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "b8-unlink" },
            CancellationToken.None);
        await _projects.LinkAssetAsync(
            project.Id,
            new ProjectLinkAssetRequest { AssetId = assetId, Role = "Source" },
            CancellationToken.None);
        await _projects.LinkAssetAsync(
            project.Id,
            new ProjectLinkAssetRequest { AssetId = assetId, Role = "Output" },
            CancellationToken.None);

        await _projects.UnlinkAssetAsync(project.Id, assetId, null, CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => _projects.UnlinkAssetAsync(project.Id, assetId, "Source", CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _projects.UnlinkAssetAsync(0, assetId, null, CancellationToken.None));
    }

    [Fact]
    public async Task Project_DeleteOutputAssets_AndUpdateConflict()
    {
        EnqueueSeaweedUpload();
        var bytes = await PngBytesAsync();
        var uploaded = await _assetCommands.InsertAssetFromBytesAsync(
            bytes, "out.png", "image/png", null, false, false, CancellationToken.None);
        var project = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "b8-out-del" },
            CancellationToken.None);
        await _projects.LinkAssetAsync(
            project.Id,
            new ProjectLinkAssetRequest { AssetId = uploaded.Asset!.Id, Role = "Output" },
            CancellationToken.None);
        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);
        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);
        await _projects.DeleteAsync(
            project.Id,
            new ProjectDeleteRequest { DeleteOutputAssets = true },
            CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => _assetQueries.GetAssetByIdAsync(uploaded.Asset.Id, CancellationToken.None));

        var a = await _projects.CreateAsync(new ProjectCreateRequest { Name = "b8-name-a" }, CancellationToken.None);
        await _projects.CreateAsync(new ProjectCreateRequest { Name = "b8-name-b" }, CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => _projects.UpdateAsync(
                a.Id,
                new ProjectUpdateRequest { Name = "b8-name-b" },
                CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _projects.DeleteAsync(0, null, CancellationToken.None));
    }

    [Fact]
    public async Task Project_AutoAttachFromPipeline_WithPinAndEarlyReturn()
    {
        var wf = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b8-pin-wf", Prompt = JE(ApiPrompt) },
            CancellationToken.None);
        var pipe = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "b8-pin-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);
        var project = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "b8-pin-proj" },
            CancellationToken.None);
        await _projects.LinkPipelineAsync(
            project.Id,
            new ProjectLinkPipelineRequest { PipelineId = pipe.Id },
            CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            "cloud-b8-pin",
            null,
            "running",
            null,
            null,
            CancellationToken.None,
            pipelineId: pipe.Id,
            pipelineStageOrder: 0);

        await _projects.AutoAttachJobFromPipelineAsync(0, pipe.Id, CancellationToken.None);
        await _projects.AutoAttachJobFromPipelineAsync(
            jobId, pipe.Id, CancellationToken.None, projectId: project.Id);
        var jobs = await _jobQueries.ListRecentAsync(20, CancellationToken.None, project.Id);
        Assert.Contains(jobs, j => j.Id == jobId);

        await Assert.ThrowsAsync<ServerException>(
            () => _projects.LinkPipelineAsync(project.Id, null, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _projects.UnlinkPipelineAsync(project.Id, 999999, CancellationToken.None));
    }

    [Fact]
    public async Task Project_LinkAssetsBatch_Validation()
    {
        var project = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "b8-batch-link" },
            CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => _projects.LinkAssetsBatchAsync(project.Id, null, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _projects.LinkAssetsBatchAsync(
                project.Id,
                new ProjectLinkAssetsBatchRequest { AssetIds = [] },
                CancellationToken.None));
    }

    // ---- ModelCommands ----

    [Fact]
    public async Task Model_UpdateVersion_ClearThumbnail_AndDirRollover()
    {
        var model = await _models.CreateAsync(
            new ModelCreateRequest { Name = "b8-clear" },
            CancellationToken.None);
        var version = await _models.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "Other",
                Filename = "b8-clear.safetensors"
            },
            CancellationToken.None);

        EnqueueSeaweedUpload();
        await using var png = new MemoryStream(await PngBytesAsync());
        await _models.SetVersionImageFromStreamAsync(model.Id, version.Id, png, CancellationToken.None);

        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);
        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);
        await _models.UpdateVersionAsync(
            model.Id,
            version.Id,
            new ModelVersionUpdateRequest
            {
                Name = "v1",
                ModelType = "Other",
                Filename = "b8-clear.safetensors",
                ClearThumbnail = true,
                ReleaseDate = "2024-01-01T00:00:00Z",
                CivitAIURL = "https://civitai.com/models/1"
            },
            CancellationToken.None);
        var cleared = await _modelQueries.GetVersionAsync(model.Id, version.Id, CancellationToken.None);
        Assert.True(string.IsNullOrWhiteSpace(cleared.ImageStorageKey));

        await Assert.ThrowsAsync<ServerException>(
            () => _models.UpdateVersionAsync(model.Id, version.Id, null, CancellationToken.None));

        await _models.CreateAsync(
            new ModelCreateRequest { Name = "b8-civit-a", CivitAIId = 4242 },
            CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => _models.CreateAsync(
                new ModelCreateRequest { Name = "b8-civit-dup", CivitAIId = 4242 },
                CancellationToken.None));
    }

    [Fact]
    public async Task Model_ImageDirRollover_PersistsDirectories()
    {
        // Fresh commands so dir cache is cold and RefreshModelDirCache runs.
        var models = new ModelCommands(
            _options,
            _seaweed,
            new ThumbnailGenerator(),
            _modelQueries,
            _tags,
            NullLogger<ModelCommands>.Instance);
        var model = await models.CreateAsync(
            new ModelCreateRequest { Name = "b8-rollover" },
            CancellationToken.None);
        var version = await models.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "Other",
                Filename = "b8-rollover.safetensors"
            },
            CancellationToken.None);

        var full = FullDirListing(ModelCommands.MaxFilesPerDir + 1);
        _seaweedHandler.Enqueue(HttpStatusCode.OK, full);
        _seaweedHandler.Enqueue(HttpStatusCode.OK, full);
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        await using var png = new MemoryStream(await PngBytesAsync());
        await models.SetVersionImageFromStreamAsync(model.Id, version.Id, png, CancellationToken.None);
        var got = await _modelQueries.GetVersionAsync(model.Id, version.Id, CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(got.ImageStorageKey));
    }

    // ---- ExiftoolWrapper ----

    [Fact]
    public async Task Exif_WriteComfyTags_Edges_AndCtorFailures()
    {
        Assert.Throws<InvalidOperationException>(() =>
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>())
                .Build();
            _ = new ExiftoolWrapper(config, new AppUpdateEnv());
        });

        Assert.Throws<InvalidOperationException>(() =>
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Exiftool:ExecutableRelativePath"] = "tools/missing-exif.sh"
                })
                .Build();
            _ = new ExiftoolWrapper(config, new AppUpdateEnv { ContentRootPath = Path.GetTempPath() });
        });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _exif.WriteComfyTagsAsync([], "image/png", "{}", null, CancellationToken.None));

        var passthrough = await _exif.WriteComfyTagsAsync(
            [1, 2, 3],
            "image/png",
            null,
            null,
            CancellationToken.None);
        Assert.Equal([1, 2, 3], passthrough);

        var tagged = await _exif.WriteComfyTagsAsync(
            [4, 5, 6],
            "image/png",
            null,
            """{"nodes":[]}""",
            CancellationToken.None);
        Assert.NotEmpty(tagged);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _exif.StripAllAsync([], "image/png", CancellationToken.None));
    }

    // ---- AppUpdateService ----

    [Fact]
    public async Task AppUpdate_Check_NoRelease_AndApplyHashOkElevationFails()
    {
        AppUpdatePlatform.IsSupportedOverride = () => true;
        AppUpdateService.StartUpdaterProcess = _ => throw new System.ComponentModel.Win32Exception("elevation cancelled");
        try
        {
            var missing = new AppUpdateService(
                new HttpClient(new AppUpdateResponder(_ =>
                    new HttpResponseMessage(HttpStatusCode.NotFound)))
                {
                    BaseAddress = new Uri("https://api.github.com/")
                },
                Options.Create(new UpdateOptions()),
                new AppUpdateLifetime(),
                new AppUpdateEnv(),
                NullLogger<AppUpdateService>.Instance);
            var status = await missing.CheckAsync(CancellationToken.None);
            Assert.Equal("error", status.State);
            Assert.Contains("release", status.Message!, StringComparison.OrdinalIgnoreCase);

            var msiName = AppUpdatePlatform.ResolveMsiAssetCandidates(new UpdateOptions())[0];
            var shaName = AppUpdatePlatform.Sha256AssetName(msiName);
            var msiBytes = Encoding.UTF8.GetBytes("msi-payload-b8");
            var hash = Convert.ToHexString(SHA256.HashData(msiBytes)).ToLowerInvariant();
            var release = $$"""
                {"tag_name":"v9.9.9","name":"v9.9.9","html_url":"https://x/v9.9.9","assets":[
                  {"name":"{{msiName}}","browser_download_url":"https://example.test/{{msiName}}"},
                  {"name":"{{shaName}}","browser_download_url":"https://example.test/{{shaName}}"}
                ]}
                """;

            var handler = new AppUpdateResponder(req =>
            {
                var path = req.RequestUri!.AbsolutePath;
                if (path.Contains("releases/latest", StringComparison.Ordinal))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(release, Encoding.UTF8, "application/json")
                    };
                }

                if (path.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent($"{hash}  {msiName}\n")
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(msiBytes)
                };
            });

            var sut = new AppUpdateService(
                new HttpClient(handler) { BaseAddress = new Uri("https://api.github.com/") },
                Options.Create(new UpdateOptions()),
                new AppUpdateLifetime(),
                new AppUpdateEnv(),
                NullLogger<AppUpdateService>.Instance);

            // Updater launch fails → elevation cancelled path (never runs a real installer).
            var result = await sut.ApplyAsync(CancellationToken.None);
            Assert.False(result.Accepted);
            Assert.True(
                result.Message!.Contains("Elevation", StringComparison.OrdinalIgnoreCase)
                || result.Message.Contains("updater", StringComparison.OrdinalIgnoreCase)
                || result.Message.Contains("Update failed", StringComparison.OrdinalIgnoreCase),
                result.Message);

            // Not installable → early reject
            var upToDate = new AppUpdateService(
                new HttpClient(new AppUpdateResponder(_ =>
                    new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(
                            $$"""{"tag_name":"{{AppVersion.Display}}","name":"x","html_url":"https://x","assets":[{"name":"{{msiName}}","browser_download_url":"https://example.test/{{msiName}}"}]}""",
                            Encoding.UTF8,
                            "application/json")
                    }))
                {
                    BaseAddress = new Uri("https://api.github.com/")
                },
                Options.Create(new UpdateOptions()),
                new AppUpdateLifetime(),
                new AppUpdateEnv(),
                NullLogger<AppUpdateService>.Instance);
            var denied = await upToDate.ApplyAsync(CancellationToken.None);
            Assert.False(denied.Accepted);
        }
        finally
        {
            AppUpdateService.StartUpdaterProcess = Process.Start;
            AppUpdatePlatform.IsSupportedOverride = null;
        }
    }

    // ---- SeaweedFSHostedService ----

    [Fact]
    public async Task Seaweed_Startup_ProcessStarts_MasterNeverReady()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-weed-b8-{Guid.NewGuid():N}");
        var weedDir = Path.Combine(root, "seaweed");
        Directory.CreateDirectory(weedDir);
        File.WriteAllText(Path.Combine(weedDir, "weed"), "fake");
        try
        {
            var (http, handler) = TestHttp.Create();
            // InvalidOperationException is not Polly-retried (unlike 5xx / HttpRequestException).
            handler.Enqueue(_ => throw new InvalidOperationException("down"));
            for (var i = 0; i < 8; i++)
            {
                handler.Enqueue(_ => throw new InvalidOperationException("down"));
            }

            Process? fake = null;
            using var readiness = new SeaweedReadiness(WeedOpts(root));
            var lifetime = new WeedLifetime();
            var service = new SeeweadFSHostedService(
                NullLogger<SeeweadFSHostedService>.Instance,
                WeedOpts(root),
                readiness,
                lifetime,
                http,
                processStarter: _ =>
                {
                    fake = Process.Start(new ProcessStartInfo
                    {
                        FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sleep",
                        Arguments = OperatingSystem.IsWindows() ? "/c ping -n 30 127.0.0.1 >nul" : "30",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    })!;
                    return fake;
                });

            await service.RunStartupCoreForTestsAsync(CancellationToken.None);
            Assert.False(readiness.IsFilerReady);
            Assert.True(lifetime.StoppingRequested);
            await service.StopAsync(CancellationToken.None);
            try
            {
                if (fake is { HasExited: false })
                {
                    fake.Kill(entireProcessTree: true);
                }

                fake?.Dispose();
            }
            catch
            {
                // ignore
            }
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public async Task Seaweed_Startup_E2EFails_AfterHealthy()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-weed-b8e-{Guid.NewGuid():N}");
        var weedDir = Path.Combine(root, "seaweed");
        Directory.CreateDirectory(weedDir);
        File.WriteAllText(Path.Combine(weedDir, "weed"), "fake");
        File.WriteAllBytes(Path.Combine(root, "appsettings.json"), "{}"u8.ToArray());
        var prev = Directory.GetCurrentDirectory();
        Process? fake = null;
        try
        {
            Directory.SetCurrentDirectory(root);
            var (http, handler) = TestHttp.Create();
            handler.Enqueue(_ => throw new InvalidOperationException("down"));
            // master 4 + volume 1 + filer 2
            for (var i = 0; i < 7; i++)
            {
                handler.Enqueue(HttpStatusCode.OK);
            }

            // E2E mkdir fails without Polly retry
            handler.Enqueue(_ => throw new InvalidOperationException("e2e-fail"));

            using var readiness = new SeaweedReadiness(WeedOpts(root));
            var lifetime = new WeedLifetime();
            var service = new SeeweadFSHostedService(
                NullLogger<SeeweadFSHostedService>.Instance,
                WeedOpts(root),
                readiness,
                lifetime,
                http,
                processStarter: _ =>
                {
                    fake = Process.Start(new ProcessStartInfo
                    {
                        FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sleep",
                        Arguments = OperatingSystem.IsWindows() ? "/c ping -n 30 127.0.0.1 >nul" : "30",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    })!;
                    return fake;
                });

            await service.RunStartupCoreForTestsAsync(CancellationToken.None);
            // Filer marked ready before e2e; e2e failure still stops host
            Assert.True(lifetime.StoppingRequested);
            await service.StopAsync(CancellationToken.None);
        }
        finally
        {
            try { Directory.SetCurrentDirectory(prev); } catch { /* ignore */ }
            try
            {
                if (fake is { HasExited: false })
                {
                    fake.Kill(entireProcessTree: true);
                }

                fake?.Dispose();
            }
            catch
            {
                // ignore
            }

            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    private static SeaweedFSOptions WeedOpts(string root) => new()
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
