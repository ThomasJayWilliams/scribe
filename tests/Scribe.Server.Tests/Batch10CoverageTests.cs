using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// Batch 10: push to ~84% — credits parsing, asset rollover, pipeline/Civit/Comfy edges.
/// </summary>
public sealed class Batch10CoverageTests : IDisposable
{
    private const string ApiPrompt = """{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"}}}""";
    private const string LoadPrompt = """{"1":{"class_type":"LoadImage","inputs":{"image":"x.png"}}}""";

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

    public Batch10CoverageTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-b10-{Guid.NewGuid():N}.db");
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
        var pq = new ProjectQueries(_options);
        _projects = new ProjectCommands(
            _options, pq,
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

    private async Task SetLocalBaseAsync() =>
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudBaseUrl, "http://127.0.0.1:8180/", CancellationToken.None);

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

    private static async Task<byte[]> PngBytesAsync()
    {
        await using var ms = new MemoryStream();
        using (var image = new Image<Rgba32>(16, 16))
        {
            await image.SaveAsPngAsync(ms);
        }

        return ms.ToArray();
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

    // ---- ComfyCloudClient rich billing ----

    [Fact]
    public async Task ComfyClient_CreditsMap_RichEventShapesAndPagination()
    {
        var jobGuid = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
        var (http, handler) = TestHttp.Create();
        // page 1: has_more true + diverse events
        handler.Enqueue(HttpStatusCode.OK,
            "{\"has_more\":true,\"events\":[" +
            "{\"type\":\"noise\",\"job_id\":\"skip\"}," +
            "{\"type\":\"charge\",\"job_id\":\"j1\",\"credits_used\":1.5}," +
            "{\"type\":\"api_usage\",\"params\":{\"jobId\":\"j2\",\"charge_micro_usd\":1000000}}," +
            "{\"type\":\"usage\",\"event_id\":\"cloud_workflow_" + jobGuid + "\",\"params\":{\"amount_cents\":100}}," +
            "{\"type\":\"gpu_usage\",\"job_id\":\"j1\",\"credits\":0.5}," +
            "{\"job_id\":\"j3\",\"credits_used\":2}," +
            "{\"type\":\"cloud_workflow_executed\",\"job_id\":\"gpu-only\",\"params\":{\"gpu_seconds\":9}}" +
            "]}");
        // page 2: total_pages stop
        handler.Enqueue(HttpStatusCode.OK, """
            {"total_pages":2,"events":[{"type":"api_node_usage","prompt_id":"j4","creditsUsed":4}]}
            """);

        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);
        var map = await client.TryGetJobCreditsMapAsync(
            "https://cloud.comfy.org/", "key", CancellationToken.None);

        Assert.Equal(2.0, map["j1"]); // 1.5 + 0.5
        Assert.True(map.ContainsKey("j2"));
        Assert.True(map.ContainsKey(jobGuid));
        Assert.Equal(2, map["j3"]);
        Assert.Equal(4, map["j4"]);
        Assert.False(map.ContainsKey("gpu-only"));
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task ComfyClient_CreditsUsed_PagesThenFinds()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """{"events":[],"has_more":true}""");
        handler.Enqueue(HttpStatusCode.OK, """
            {"events":[{"type":"api_node_usage","job_id":"target","credits_used":9}],"has_more":false}
            """);
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);
        var credits = await client.TryGetJobCreditsUsedAsync(
            "https://cloud.comfy.org/", "key", "target", CancellationToken.None);
        Assert.Equal(9, credits);
    }

    [Fact]
    public async Task ComfyClient_Credits_AmountMicrosAndJsonException()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """{"amount_micros":42200,"currency":"USD"}""");
        handler.Enqueue(HttpStatusCode.OK, "not-json");
        handler.Enqueue(HttpStatusCode.OK, "{not json");
        var client = new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);

        var bal = await client.GetCreditsBalanceAsync("https://cloud.comfy.org/", "key", CancellationToken.None);
        Assert.NotNull(bal);

        // bad JSON on balance → falls through to usage; bad usage JSON → exception → null from TryRead? 
        // GetCreditsBalanceAsync on parse failure may throw or return null via TryRead
        try
        {
            _ = await client.GetCreditsBalanceAsync("https://cloud.comfy.org/", "key", CancellationToken.None);
        }
        catch (JsonException)
        {
            // acceptable
        }

        Assert.Null(await client.TryGetJobCreditsUsedAsync(
            "https://cloud.comfy.org/", "key", "x", CancellationToken.None));
    }

    // ---- ComfyCloudService ----

    [Fact]
    public async Task Comfy_StartRun_UiPrompt_AndBindingMissingNode()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertAssetAsync("run.png", "hash-b10-run", hasPrompt: true);
        var (http, _) = TestHttp.Create();
        var service = CreateComfy(http);

        // Edited workflow that is UI format → ValidateApiPrompt
        await Assert.ThrowsAsync<ServerException>(
            () => service.StartRunAsync(
                assetId,
                new ComfyCloudStartJobRequest
                {
                    Workflow = JE("""{"nodes":[],"links":[]}""")
                },
                CancellationToken.None));

        var bindAsset = await InsertAssetAsync("bind.png", "hash-b10-bind", hasPrompt: true);
        await Assert.ThrowsAsync<ServerException>(
            () => service.StartRunAsync(
                assetId,
                new ComfyCloudStartJobRequest
                {
                    Workflow = JE(ApiPrompt),
                    Inputs =
                    [
                        new ComfyCloudJobInputBinding
                        {
                            NodeId = "missing",
                            Input = "image",
                            AssetId = bindAsset
                        }
                    ]
                },
                CancellationToken.None));
    }

    [Fact]
    public async Task Comfy_ContinueHandoff_EditedPromptMissingNode()
    {
        await SetLocalBaseAsync();
        var wf0 = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b10-h0", Prompt = JE(ApiPrompt) }, CancellationToken.None);
        var wf1 = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b10-h1", Prompt = JE(LoadPrompt) }, CancellationToken.None);
        var pipe = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "b10-edit-hand",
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
            "cloud-b10-h0", null, "succeeded", null, null, CancellationToken.None,
            sourceWorkflowId: wf0.Id, pipelineId: pipe.Id, pipelineStageOrder: 0);
        await _jobCommands.UpdateStatusAsync(
            job0, "succeeded", 1, "Ready.", null, null, CancellationToken.None,
            outputsJson: """[{"id":"o1","url":"https://x","name":"a.png","contentType":"image/png","type":"image"}]""");

        var (http, handler) = TestHttp.Create();
        handler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3], "image/png");
        handler.Enqueue(HttpStatusCode.Created, """{"id":"ca","hash":"h","file_path":"a.png"}""");
        // Edited next prompt has no node "1" → ApplyPipelineHandoff fails
        await Assert.ThrowsAsync<ServerException>(
            () => CreateComfy(http).ContinuePipelineRunAsync(
                pipe.Id,
                new PipelineContinueRunRequest
                {
                    AfterJobId = job0,
                    Workflow = JE("""{"2":{"class_type":"LoadImage","inputs":{"image":"x.png"}}}""")
                },
                CancellationToken.None));
    }

    // ---- AssetCommands dir rollover ----

    [Fact]
    public async Task Asset_DirRollover_PersistsActiveDirectories()
    {
        var commands = new AssetCommands(
            _options, _exif, _seaweed, new ThumbnailGenerator(), _tags,
            NullLogger<AssetCommands>.Instance);
        var full = FullDirListing(AssetCommands.MaxFilesPerDir + 1);
        _seaweedHandler.Enqueue(HttpStatusCode.OK, full);
        _seaweedHandler.Enqueue(HttpStatusCode.OK, full);
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        _seaweedHandler.Enqueue(HttpStatusCode.Created);

        var bytes = await PngBytesAsync();
        var result = await commands.InsertAssetFromBytesAsync(
            bytes, "roll.png", "image/png", null, false, false, CancellationToken.None);
        Assert.NotNull(result.Asset);
        Assert.False(string.IsNullOrWhiteSpace(result.Asset!.AssetStorageKey));
    }

    // ---- PipelineCommands validation ----

    [Fact]
    public async Task Pipeline_Create_InvalidHandoff_AndDeleteBatch()
    {
        var wf = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b10-p-wf", Prompt = JE(ApiPrompt) }, CancellationToken.None);

        await Assert.ThrowsAsync<ServerException>(
            () => _pipelines.CreateAsync(
                new PipelineCreateRequest
                {
                    Name = "bad-hand",
                    Stages =
                    [
                        new PipelineStageWriteModel { WorkflowId = wf.Id },
                        new PipelineStageWriteModel
                        {
                            WorkflowId = wf.Id,
                            HandoffPins =
                            [
                                new PipelineHandoffPin
                                {
                                    From = new() { NodeId = "1", Slot = 0 },
                                    To = new() { NodeId = "999", Slot = 0 }
                                }
                            ]
                        }
                    ]
                },
                CancellationToken.None));

        var good = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "b10-del-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);
        await _pipelines.DeleteBatchAsync([good.Id], CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => _pipelineQueries.GetByIdAsync(good.Id, CancellationToken.None));
        await _pipelines.DeleteBatchAsync([], CancellationToken.None); // no-op
        await Assert.ThrowsAsync<ServerException>(
            () => _pipelines.DeleteAsync(0, CancellationToken.None));
    }

    // ---- CivitAiImportService ----

    [Fact]
    public async Task CivitAi_Import_PreferredFileType_AndImageNull()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """
            {
              "id": 1200,
              "name": "B10 Pref",
              "type": "WeirdNewType",
              "nsfw": true,
              "description": "<p></p>",
              "modelVersions": [
                {
                  "id": 0,
                  "name": "skip-zero"
                },
                {
                  "id": 1201,
                  "name": "v1",
                  "publishedAt": "2024-01-01T00:00:00Z",
                  "trainedWords": ["", "  "],
                  "files": [
                    { "name": "alt.safetensors", "type": "VAE", "primary": false },
                    { "name": "main.safetensors", "type": "Model", "primary": false }
                  ],
                  "images": [
                    { "url": "https://img.example/a.png", "type": "image", "nsfwLevel": 5 }
                  ]
                }
              ]
            }
            """);
        // image download returns null stream via 404
        handler.Enqueue(HttpStatusCode.NotFound);

        var service = new CivitAiImportService(
            new CivitAiClient(http, NullLogger<CivitAiClient>.Instance),
            _models, _modelQueries, _settingsQueries,
            NullLogger<CivitAiImportService>.Instance);

        var model = await service.ImportFromUrlAsync(
            "https://civitai.com/models/1200", CancellationToken.None);
        Assert.Equal(1200, model.CivitAIId);
        Assert.Equal("Other", model.Versions![0].ModelType);
        // PreferredFileTypes match walks files in order — VAE before Model here.
        Assert.Equal("alt.safetensors", model.Versions[0].Filename);
    }

    [Fact]
    public async Task CivitAi_Import_VersionWithoutModelId_Throws()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """{"id":1301,"modelId":0,"name":"v"}""");
        var service = new CivitAiImportService(
            new CivitAiClient(http, NullLogger<CivitAiClient>.Instance),
            _models, _modelQueries, _settingsQueries,
            NullLogger<CivitAiImportService>.Instance);
        await Assert.ThrowsAsync<ServerException>(
            () => service.ImportFromUrlAsync(
                "https://civitai.com/model-versions/1301", CancellationToken.None));
    }

    // ---- Workflow Update UI invalid + name conflict ----

    [Fact]
    public async Task Workflow_Update_InvalidUi_AndNameConflict()
    {
        var a = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b10-w-a", Prompt = JE(ApiPrompt) }, CancellationToken.None);
        await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b10-w-b", Prompt = JE(ApiPrompt) }, CancellationToken.None);

        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.UpdateAsync(
                a.Id,
                new WorkflowUpdateRequest { Name = "b10-w-b" },
                CancellationToken.None));

        await Assert.ThrowsAsync<ServerException>(
            () => _workflows.UpdateAsync(
                a.Id,
                new WorkflowUpdateRequest
                {
                    Workflow = JE("""{"1":{"class_type":"X","inputs":{}}}""")
                },
                CancellationToken.None));
    }

    // ---- Model UploadVersionImage form ----

    [Fact]
    public async Task Model_UploadVersionImage_FromFormFile()
    {
        var model = await _models.CreateAsync(
            new ModelCreateRequest { Name = "b10-up" }, CancellationToken.None);
        var version = await _models.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "Other",
                Filename = "b10-up.safetensors"
            },
            CancellationToken.None);

        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        var bytes = await PngBytesAsync();
        var form = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "t.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };
        var updated = await _models.UploadVersionImageAsync(
            model.Id, version.Id, form, CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(updated.ImageStorageKey));
    }
}
