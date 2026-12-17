using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// Batch 9: push toward ~84% — Comfy, Workflow, Model, Seaweed, Exif leftovers.
/// </summary>
public sealed class Batch9CoverageTests : IDisposable
{
    private const string ApiPrompt = """{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"}}}""";
    private const string LoadPrompt = """{"1":{"class_type":"LoadImage","inputs":{"image":"x.png"}}}""";
    private const string UiWorkflow = """{"nodes":[{"id":1,"type":"CheckpointLoaderSimple"}],"links":[]}""";

    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly TagCommands _tags;
    private readonly ProjectCommands _projects;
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

    public Batch9CoverageTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-b9-{Guid.NewGuid():N}.db");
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
            _options, _exif, _seaweed, new ThumbnailGenerator(), _tags,
            NullLogger<AssetCommands>.Instance);
        _workflowQueries = new WorkflowQueries(_options);
        _workflows = new WorkflowCommands(
            _options, _tags,
            new Lazy<ExiftoolWrapper>(() => _exif),
            new Lazy<SeaweedFSClient>(() => _seaweed),
            new Lazy<AssetQueries>(() => _assetQueries));
        _pipelineQueries = new PipelineQueries(_options);
        _pipelines = new PipelineCommands(_options, _pipelineQueries);
        var projectQueries = new ProjectQueries(_options);
        _projects = new ProjectCommands(
            _options, projectQueries,
            assetCommands: new Lazy<AssetCommands>(() => _assetCommands),
            workflowCommands: new Lazy<WorkflowCommands>(() => _workflows),
            pipelineCommands: new Lazy<PipelineCommands>(() => _pipelines));
        _modelQueries = new ModelQueries(_options);
        _models = new ModelCommands(
            _options, _seaweed, new ThumbnailGenerator(), _modelQueries, _tags,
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
            _settingsCommands, _settingsQueries,
            new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance),
            new ComfyCloudOptions { BaseUrl = "https://cloud.comfy.org/" },
            _jobCommands, _jobQueries, _assetQueries, _workflowQueries,
            _projects, _pipelines, _pipelineQueries, _exif, _seaweed,
            NullLogger<ComfyCloudService>.Instance);

    private async Task SetLocalBaseAsync()
    {
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudBaseUrl, "http://127.0.0.1:8180/", CancellationToken.None);
    }

    private static JsonElement JE(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private async Task<long> InsertAssetAsync(string fileName, string hash, bool hasPrompt = true)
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

    // ---- ComfyEndpoint (internal) ----

    [Fact]
    public void ComfyEndpoint_Helpers_CoverBranches()
    {
        Assert.True(ComfyEndpoint.IsCloudBase(null));
        Assert.True(ComfyEndpoint.IsCloudBase(""));
        Assert.True(ComfyEndpoint.IsCloudBase("https://cloud.comfy.org/"));
        Assert.False(ComfyEndpoint.IsCloudBase("not-a-url"));
        Assert.False(ComfyEndpoint.IsCloudBase("https://example.com/"));

        Assert.False(ComfyEndpoint.IsLocalBase(null));
        Assert.False(ComfyEndpoint.IsLocalBase("bad"));
        Assert.True(ComfyEndpoint.IsLocalBase("http://127.0.0.1:8180/"));
        Assert.True(ComfyEndpoint.IsLocalBase("http://localhost:8180/"));

        Assert.True(ComfyEndpoint.RequiresApiKey("https://cloud.comfy.org/"));
        Assert.False(ComfyEndpoint.RequiresApiKey("http://127.0.0.1:8180/"));

        Assert.Equal("https://fallback", ComfyEndpoint.NormalizeBaseUrl(null, "https://fallback/"));
        Assert.Equal("https://cloud.comfy.org", ComfyEndpoint.NormalizeBaseUrl("https://cloud.comfy.org/", "x"));
        Assert.Throws<ServerException>(() => ComfyEndpoint.NormalizeBaseUrl("ftp://x", "https://f"));
        Assert.Throws<ServerException>(() => ComfyEndpoint.NormalizeBaseUrl("not-absolute", "https://f"));
    }

    // ---- ComfyCloudClient credits parsing ----

    [Fact]
    public async Task ComfyClient_Credits_DirectAndMicrosFormats()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """
            {"credits_remaining":12.5,"credits_used":1,"credits_total":20,"currency":"USD"}
            """);
        handler.Enqueue(HttpStatusCode.OK, """
            {
              "effective_balance_micros": 21100,
              "prepaid_balance_micros": 1000,
              "cloud_credit_balance_micros": 20100,
              "currency": "USD"
            }
            """);
        handler.Enqueue(HttpStatusCode.NotFound);
        handler.Enqueue(HttpStatusCode.OK, """
            {"summary":{"balance":{"amount_cents":422,"currency":"USD"}}}
            """);
        handler.Enqueue(HttpStatusCode.OK, "");
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);

        var direct = await client.GetCreditsBalanceAsync("https://cloud.comfy.org/", "key", CancellationToken.None);
        Assert.Equal(12.5, direct!.CreditsRemaining);

        var micros = await client.GetCreditsBalanceAsync("https://cloud.comfy.org/", "key", CancellationToken.None);
        Assert.NotNull(micros);
        Assert.True(micros!.CreditsRemaining > 0);

        var usage = await client.GetCreditsBalanceAsync("https://cloud.comfy.org/", "key", CancellationToken.None);
        Assert.NotNull(usage);

        Assert.Null(await client.GetCreditsBalanceAsync("http://127.0.0.1:8180/", "key", CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => client.GetCreditsBalanceAsync("https://cloud.comfy.org/", "  ", CancellationToken.None));
    }

    [Fact]
    public async Task ComfyClient_TestConnection_AndUploadEmptyBody()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, "{}");
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);
        await client.TestConnectionAsync("http://127.0.0.1:8180/", null, CancellationToken.None);

        handler.Enqueue(HttpStatusCode.Created, "{}");
        await Assert.ThrowsAsync<ServerException>(
            () => client.UploadAssetAsync(
                "http://127.0.0.1:8180/", null, [1], "image/png", "a.png", CancellationToken.None));
    }

    // ---- ComfyCloudService ----

    [Fact]
    public async Task Comfy_SetSettings_AndTestConnectionCloud()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, "{}");
        handler.Enqueue(HttpStatusCode.OK, """{"credits_remaining":3}""");
        var service = CreateComfy(http);

        await Assert.ThrowsAsync<ServerException>(
            () => service.SetSettingsAsync(null, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => service.SetSettingsAsync(new ComfyCloudApiKeyRequest(), CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => service.SetSettingsAsync(
                new ComfyCloudApiKeyRequest { ApiKey = "   " }, CancellationToken.None));

        await service.SetSettingsAsync(
            new ComfyCloudApiKeyRequest
            {
                BaseUrl = "https://cloud.comfy.org/",
                ApiKey = "comfyui-abcdefghijklmnopqrstuvwxyz"
            },
            CancellationToken.None);

        var test = await service.TestConnectionAsync(CancellationToken.None);
        Assert.True(test.Ok);
        Assert.NotNull(test.CreditsRemaining);

        await service.SetSettingsAsync(
            new ComfyCloudApiKeyRequest { BaseUrl = "" },
            CancellationToken.None);
        await service.ClearApiKeyAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Comfy_GetPrompt_SeaweedFail_AndRecoverNullWorkflow()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertAssetAsync("p.png", "hash-b9-p", hasPrompt: true);
        _seaweedHandler.Enqueue(_ => throw new HttpRequestException("down"));
        var (http, _) = TestHttp.Create();
        var service = CreateComfy(http);
        await Assert.ThrowsAsync<ServerException>(
            () => service.GetPromptAsync(assetId, CancellationToken.None));

        var jobId = await _jobCommands.InsertAsync(
            "cloud-null-wf", null, "succeeded", null, null, CancellationToken.None);
        var (http2, handler2) = TestHttp.Create();
        handler2.Enqueue(HttpStatusCode.OK, """{"format":"api","workflow":null}""");
        await Assert.ThrowsAsync<ServerException>(
            () => CreateComfy(http2).GetJobPromptAsync(jobId, CancellationToken.None));
    }

    [Fact]
    public async Task Comfy_ContinueHandoff_ErrorPaths()
    {
        await SetLocalBaseAsync();
        var wf0 = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b9-h0", Prompt = JE(ApiPrompt) }, CancellationToken.None);
        var wf1 = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b9-h1", Prompt = JE(LoadPrompt) }, CancellationToken.None);

        var (http, _) = TestHttp.Create();
        var service = CreateComfy(http);

        // Preferred output id missing
        var pipe = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "b9-pref-hand",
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
        var job0 = await _jobCommands.InsertAsync(
            "cloud-b9-p0", null, "succeeded", null, null, CancellationToken.None,
            sourceWorkflowId: wf0.Id, pipelineId: pipe.Id, pipelineStageOrder: 0);
        await _jobCommands.UpdateStatusAsync(
            job0, "succeeded", 1, "Ready.", null, null, CancellationToken.None,
            outputsJson: """[{"id":"real","url":"https://x","name":"a.png","contentType":"image/png","type":"image"}]""");

        await Assert.ThrowsAsync<ServerException>(
            () => service.ContinuePipelineRunAsync(
                pipe.Id,
                new PipelineContinueRunRequest
                {
                    AfterJobId = job0,
                    OutputId = "missing-out"
                },
                CancellationToken.None));

        // No outputs on previous job (empty-output recovery hits Cloud, then handoff fails)
        var jobNoOut = await _jobCommands.InsertAsync(
            "cloud-b9-no", null, "succeeded", null, null, CancellationToken.None,
            sourceWorkflowId: wf0.Id, pipelineId: pipe.Id, pipelineStageOrder: 0);
        await _jobCommands.UpdateStatusAsync(
            jobNoOut, "succeeded", 1, "Ready.", null, null, CancellationToken.None);
        var (http2, handler2) = TestHttp.Create();
        handler2.Enqueue(
            HttpStatusCode.OK,
            """{"id":"cloud-b9-no","status":"completed","progress":{"value":1},"outputs":[]}""");
        await Assert.ThrowsAsync<ServerException>(
            () => CreateComfy(http2).ContinuePipelineRunAsync(
                pipe.Id,
                new PipelineContinueRunRequest { AfterJobId = jobNoOut },
                CancellationToken.None));
    }

    [Fact]
    public async Task Comfy_CancelPipeline_CancelFailure_AndUploadStripFail()
    {
        await SetLocalBaseAsync();
        var wf = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b9-can", Prompt = JE(ApiPrompt) }, CancellationToken.None);
        var pipe = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "b9-can-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);
        var jobId = await _jobCommands.InsertAsync(
            "cloud-b9-can", null, "running", null, null, CancellationToken.None,
            pipelineId: pipe.Id, pipelineStageOrder: 0);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(_ => throw new HttpRequestException("cancel-down"));
        await Assert.ThrowsAsync<ServerException>(
            () => CreateComfy(http).CancelPipelineRunAsync(
                pipe.Id, new PipelineCancelRunRequest { JobId = jobId }, CancellationToken.None));

        var assetId = await InsertAssetAsync("strip.png", "hash-b9-strip");
        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3], "image/png");
        // StripAll on tiny non-image may still succeed with fake; force strip path then upload ok
        var (http2, handler2) = TestHttp.Create();
        handler2.Enqueue(
            HttpStatusCode.Created,
            """{"id":"lib","name":"strip.png","hash":"h","tags":["input"],"created_new":true}""");
        var uploaded = await CreateComfy(http2).UploadLibraryAssetAsync(
            assetId,
            new ComfyCloudUploadAssetRequest { FileName = "rename.png", StripMetadata = true },
            CancellationToken.None);
        Assert.Equal("lib", uploaded.ComfyAssetId);
    }

    [Fact]
    public async Task Comfy_GetCredits_ServerExceptionPath()
    {
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudBaseUrl, "https://cloud.comfy.org/", CancellationToken.None);
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudApiKey, "comfyui-abcdefghijklmnopqrstuvwxyz", CancellationToken.None);
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Unauthorized, "nope");
        handler.Enqueue(HttpStatusCode.Unauthorized, "nope");
        var bal = await CreateComfy(http).GetCreditsBalanceAsync(CancellationToken.None);
        Assert.False(bal.Available);
    }

    // ---- WorkflowCommands ----

    [Fact]
    public async Task Workflow_SaveFromAsset_Errors_AndUpdateEdges()
    {
        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.SaveFromAssetAsync(0, null, CancellationToken.None));

        var assetId = await InsertAssetAsync("wf.png", "hash-b9-wf");
        _seaweedHandler.Enqueue(_ => throw new HttpRequestException("down"));
        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.SaveFromAssetAsync(assetId, null, CancellationToken.None));

        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3], "image/png");
        var saved = await _workflows.SaveFromAssetAsync(
            assetId, new WorkflowSaveFromAssetRequest(), CancellationToken.None);
        Assert.True(saved.HasPrompt);

        var created = await _workflows.CreateAsync(
            new WorkflowCreateRequest
            {
                Name = "b9-upd",
                Prompt = JE(ApiPrompt),
                Workflow = JE(UiWorkflow),
                Tags = ["t"]
            },
            CancellationToken.None);

        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.UpdateAsync(
                created.Id,
                new WorkflowUpdateRequest
                {
                    Prompt = JsonDocument.Parse("""{"nodes":[]}""").RootElement.Clone()
                },
                CancellationToken.None));

        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.UpdateAsync(
                created.Id,
                new WorkflowUpdateRequest
                {
                    Prompt = JsonDocument.Parse("null").RootElement.Clone(),
                    Workflow = JsonDocument.Parse("null").RootElement.Clone()
                },
                CancellationToken.None));

        await _workflows.UpdateAsync(
            created.Id,
            new WorkflowUpdateRequest
            {
                Name = "b9-upd-renamed",
                Prompt = JE(ApiPrompt),
                Tags = ["u"]
            },
            CancellationToken.None);

        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.UpdateAsync(999999, new WorkflowUpdateRequest { Name = "x" }, CancellationToken.None));

        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.DeleteBatchAsync([], CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.DeleteBatchAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.DeleteBatchAsync([999999], CancellationToken.None));

        var random = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Prompt = JE(ApiPrompt) }, CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(random.Name));
    }

    [Fact]
    public async Task Workflow_CreateBatch_TooMany_Throws()
    {
        var files = new List<IFormFile>();
        for (var i = 0; i < GeneralConstants.MaxBatchUploadFiles + 1; i++)
        {
            var bytes = Encoding.UTF8.GetBytes(ApiPrompt);
            files.Add(new FormFile(new MemoryStream(bytes), 0, bytes.Length, "Files", $"f{i}.json")
            {
                Headers = new HeaderDictionary(),
                ContentType = "application/json"
            });
        }

        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.CreateBatchAsync(
                new WorkflowBatchAddRequest { Files = files }, CancellationToken.None));
    }

    // ---- ModelCommands ----

    [Fact]
    public async Task Model_UpdateCreateDelete_ValidationEdges()
    {
        await Assert.ThrowsAsync<ServerException>(
            () => _models.CreateAsync(new ModelCreateRequest { Name = "  " }, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _models.UpdateAsync(0, new ModelUpdateRequest { Name = "x" }, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _models.CreateVersionAsync(1, null, CancellationToken.None));

        var model = await _models.CreateAsync(
            new ModelCreateRequest { Name = "b9-model", Description = "d", IsNSFW = true },
            CancellationToken.None);
        await _models.UpdateAsync(
            model.Id,
            new ModelUpdateRequest { Name = "b9-model-2", Description = null, IsNSFW = false },
            CancellationToken.None);

        await Assert.ThrowsAsync<ServerException>(
            () => _models.CreateVersionAsync(
                model.Id,
                new ModelVersionCreateRequest
                {
                    Name = "v1",
                    ModelType = "Other",
                    Filename = "b9.safetensors",
                    ReleaseDate = "not-a-date"
                },
                CancellationToken.None));

        var version = await _models.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "Other",
                Filename = "b9.safetensors",
                CivitAIId = 77,
                ReleaseDate = "2024-06-01T00:00:00Z"
            },
            CancellationToken.None);

        await Assert.ThrowsAsync<ServerException>(
            () => _models.UpdateVersionAsync(
                model.Id, 999999,
                new ModelVersionUpdateRequest
                {
                    Name = "v",
                    ModelType = "Other",
                    Filename = "b9.safetensors"
                },
                CancellationToken.None));

        await Assert.ThrowsAsync<ServerException>(
            () => _models.CreateVersionAsync(
                model.Id,
                new ModelVersionCreateRequest
                {
                    Name = "v2",
                    ModelType = "Other",
                    Filename = "b9-b.safetensors",
                    CivitAIId = 77
                },
                CancellationToken.None));

        await Assert.ThrowsAsync<ServerException>(
            () => _models.DeleteVersionAsync(0, version.Id, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(
            () => _models.UploadVersionImageAsync(model.Id, version.Id, null!, CancellationToken.None));

        await _models.DeleteBatchAsync([], CancellationToken.None); // no-op
        await _models.DeleteVersionAsync(model.Id, version.Id, CancellationToken.None);
    }

    // ---- ExiftoolWrapper ----

    [Fact]
    public async Task Exif_Preview_WithDurationAndFrameRate()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-exif-b9-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "tools"));
        var py = Path.Combine(root, "tools", "fake-exiftool.py");
        var sh = Path.Combine(root, "tools", FakeExiftoolLauncher.FileName);
        await File.WriteAllTextAsync(py, """
            #!/usr/bin/env python3
            import json, sys
            args = sys.argv[1:]
            if "-json" in args and "-execute" in args:
                print(json.dumps([{
                    "SourceFile":"v.mp4","FileType":"MP4","MIMEType":"video/mp4",
                    "ImageWidth":100,"ImageHeight":50,"Megapixels":0.005,
                    "MediaDuration":12.5,"VideoFrameRate":24.0
                }]))
                print("ScribeHasWorkflow=0")
                raise SystemExit(0)
            print("[]")
            """);
        await File.WriteAllTextAsync(sh, FakeExiftoolLauncher.Script);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(sh,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Exiftool:ExecutableRelativePath"] = "tools/" + FakeExiftoolLauncher.FileName
            })
            .Build();
        var env = new FakeEnv { ContentRootPath = root };
        var wrapper = new ExiftoolWrapper(config, env);
        var path = Path.Combine(root, "clip.bin");
        await File.WriteAllBytesAsync(path, [1, 2, 3]);
        try
        {
            var preview = await wrapper.PreviewAssetAsync(path, "clip.mp4", 3, CancellationToken.None);
            Assert.Equal(12.5, preview.Duration);
            Assert.Equal(24.0, preview.FrameRate);
            Assert.Equal("video/mp4", preview.MIMEType);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    // ---- SeaweedFSHostedService ----

    [Fact]
    public async Task Seaweed_CtorOwnsHttp_AndVolumeFailsAfterMaster()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-weed-b9-{Guid.NewGuid():N}");
        var weedDir = Path.Combine(root, "seaweed");
        Directory.CreateDirectory(weedDir);
        File.WriteAllText(Path.Combine(weedDir, "weed"), "fake");
        Process? fake = null;
        try
        {
            // Default ctor path (owns HttpClient) — just construct + stop
            using var readiness0 = new SeaweedReadiness(WeedOpts(root));
            var owned = new SeeweadFSHostedService(
                NullLogger<SeeweadFSHostedService>.Instance,
                WeedOpts(root),
                readiness0,
                new WeedLifetime());
            await owned.StopAsync(CancellationToken.None);

            var (http, handler) = TestHttp.Create();
            handler.Enqueue(_ => throw new InvalidOperationException("down"));
            // After start: master OK (4 probes), volume fails without Polly retry
            for (var i = 0; i < 4; i++)
            {
                handler.Enqueue(HttpStatusCode.OK);
            }

            handler.Enqueue(_ => throw new InvalidOperationException("vol-down"));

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
        }
        finally
        {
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

    [Fact]
    public async Task Seaweed_Startup_FilerFailsAfterVolume()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-weed-b9f-{Guid.NewGuid():N}");
        var weedDir = Path.Combine(root, "seaweed");
        Directory.CreateDirectory(weedDir);
        File.WriteAllText(Path.Combine(weedDir, "weed"), "fake");
        Process? fake = null;
        try
        {
            var (http, handler) = TestHttp.Create();
            handler.Enqueue(_ => throw new InvalidOperationException("down"));
            for (var i = 0; i < 4; i++)
            {
                handler.Enqueue(HttpStatusCode.OK); // master
            }

            handler.Enqueue(HttpStatusCode.OK); // volume
            handler.Enqueue(_ => throw new InvalidOperationException("filer-down"));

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
            Assert.True(lifetime.StoppingRequested);
            await service.StopAsync(CancellationToken.None);
        }
        finally
        {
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

    private sealed class FakeEnv : IWebHostEnvironment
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
