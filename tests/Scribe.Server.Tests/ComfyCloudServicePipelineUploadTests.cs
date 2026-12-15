using System.Net;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// Pipeline continue/handoff + UploadLibraryAsset with mocked Seaweed/Exif/Comfy HTTP.
/// </summary>
public sealed class ComfyCloudServicePipelineUploadTests : IDisposable
{
    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly AppSettingsCommands _settingsCommands;
    private readonly AppSettingsQueries _settingsQueries;
    private readonly ComfyCloudJobCommands _jobCommands;
    private readonly ComfyCloudJobQueries _jobQueries;
    private readonly AssetQueries _assetQueries;
    private readonly WorkflowQueries _workflowQueries;
    private readonly WorkflowCommands _workflowCommands;
    private readonly ProjectCommands _projectCommands;
    private readonly PipelineCommands _pipelineCommands;
    private readonly PipelineQueries _pipelineQueries;
    private readonly IDisposable _exifLifetime;
    private readonly ExiftoolWrapper _exif;
    private readonly HttpClient _seaweedHttp;
    private readonly QueueHttpHandler _seaweedHandler;
    private readonly SeaweedFSClient _seaweed;

    public ComfyCloudServicePipelineUploadTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-comfy-pipe-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();
        _settingsCommands = new AppSettingsCommands(_options);
        _settingsQueries = new AppSettingsQueries(_options);
        _jobCommands = new ComfyCloudJobCommands(_options);
        _jobQueries = new ComfyCloudJobQueries(_options);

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
        _workflowQueries = new WorkflowQueries(_options);
        _pipelineQueries = new PipelineQueries(_options);
        _pipelineCommands = new PipelineCommands(_options, _pipelineQueries);
        var tagCommands = new TagCommands(_options);
        _workflowCommands = new WorkflowCommands(
            _options,
            tagCommands,
            new Lazy<ExiftoolWrapper>(() => _exif),
            new Lazy<SeaweedFSClient>(() => _seaweed),
            new Lazy<AssetQueries>(() => _assetQueries));
        var projectQueries = new ProjectQueries(_options);
        _projectCommands = new ProjectCommands(
            _options,
            projectQueries,
            assetCommands: new Lazy<AssetCommands>(() => throw new InvalidOperationException()),
            workflowCommands: new Lazy<WorkflowCommands>(() => _workflowCommands),
            pipelineCommands: new Lazy<PipelineCommands>(() => _pipelineCommands));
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

    private ComfyCloudService CreateService(HttpClient http) =>
        new(
            _settingsCommands,
            _settingsQueries,
            new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance),
            new ComfyCloudOptions { BaseUrl = "https://cloud.comfy.org/" },
            _jobCommands,
            _jobQueries,
            _assetQueries,
            _workflowQueries,
            _projectCommands,
            _pipelineCommands,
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

    private static JsonElement SavePrompt()
    {
        using var doc = JsonDocument.Parse(
            """{"9":{"class_type":"SaveImage","inputs":{"filename_prefix":"ComfyUI","images":["8",0]}}}""");
        return doc.RootElement.Clone();
    }

    private static JsonElement LoadPrompt()
    {
        using var doc = JsonDocument.Parse(
            """{"1":{"class_type":"LoadImage","inputs":{"image":"input.png"}}}""");
        return doc.RootElement.Clone();
    }

    [Fact]
    public async Task ContinuePipelineRunAsync_LastStage_ReturnsCompletedRun()
    {
        await SetLocalBaseAsync();
        var wf = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest { Name = "solo-stage", Prompt = SavePrompt() },
            CancellationToken.None);
        var pipeline = await _pipelineCommands.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "one-stage",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);

        var outputsJson = """[{"id":"out-1","url":"https://x/a.png","name":"a.png","contentType":"image/png","type":"image"}]""";
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-last",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
            CancellationToken.None,
            sourceWorkflowId: wf.Id,
            pipelineId: pipeline.Id,
            pipelineStageOrder: 0);
        await _jobCommands.UpdateStatusAsync(
            jobId,
            "succeeded",
            1,
            "Ready.",
            null,
            null,
            CancellationToken.None,
            outputsJson);

        var (http, handler) = TestHttp.Create();
        var service = CreateService(http);

        var run = await service.ContinuePipelineRunAsync(
            pipeline.Id,
            new PipelineContinueRunRequest { AfterJobId = jobId },
            CancellationToken.None);

        Assert.Equal(pipeline.Id, run.PipelineId);
        Assert.Equal(0, run.CurrentStageOrder);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task ContinuePipelineRunAsync_Idempotent_WhenNextStageExists()
    {
        await SetLocalBaseAsync();
        var wf0 = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest { Name = "stage-zero", Prompt = SavePrompt() },
            CancellationToken.None);
        var wf1 = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest { Name = "stage-one", Prompt = LoadPrompt() },
            CancellationToken.None);
        var pipeline = await _pipelineCommands.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "two-stage",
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
                                From = new PipelineHandoffEndpoint { NodeId = "9", Slot = 0 },
                                To = new PipelineHandoffEndpoint { NodeId = "1", Slot = 0 }
                            }
                        ]
                    }
                ]
            },
            CancellationToken.None);

        var outputsJson = """[{"id":"out-1","url":"https://x/a.png","name":"a.png","contentType":"image/png","type":"image"}]""";
        var job0 = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-s0",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
            CancellationToken.None,
            sourceWorkflowId: wf0.Id,
            pipelineId: pipeline.Id,
            pipelineStageOrder: 0);
        await _jobCommands.UpdateStatusAsync(
            job0, "succeeded", 1, "Ready.", null, null, CancellationToken.None, outputsJson);

        var job1 = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-s1-existing",
            sourceAssetId: null,
            status: "running",
            ingestMetaJson: null,
            promptJson: null,
            CancellationToken.None,
            sourceWorkflowId: wf1.Id,
            pipelineId: pipeline.Id,
            pipelineStageOrder: 1);

        var (http, handler) = TestHttp.Create();
        // Refresh of existing next stage (running → still running)
        handler.Enqueue(HttpStatusCode.OK, """{"id":"cloud-s1-existing","status":"running","progress":{"value":0.2}}""");
        var service = CreateService(http);

        var run = await service.ContinuePipelineRunAsync(
            pipeline.Id,
            new PipelineContinueRunRequest { AfterJobId = job0 },
            CancellationToken.None);

        Assert.Equal(job1, run.CurrentJob!.Id);
        Assert.Equal(1, run.CurrentStageOrder);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task ContinuePipelineRunAsync_WithHandoff_StartsNextStage()
    {
        await SetLocalBaseAsync();
        var wf0 = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest { Name = "hand-from", Prompt = SavePrompt() },
            CancellationToken.None);
        var wf1 = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest { Name = "hand-to", Prompt = LoadPrompt() },
            CancellationToken.None);
        var pipeline = await _pipelineCommands.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "hand-pipe",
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
                                From = new PipelineHandoffEndpoint { NodeId = "9", Slot = 0 },
                                To = new PipelineHandoffEndpoint { NodeId = "1", Slot = 0 }
                            }
                        ]
                    }
                ]
            },
            CancellationToken.None);

        var outputsJson = """[{"id":"out-hand","url":"https://signed/out.png","name":"out.png","contentType":"image/png","type":"image"}]""";
        var job0 = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-hand-0",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
            CancellationToken.None,
            sourceWorkflowId: wf0.Id,
            pipelineId: pipeline.Id,
            pipelineStageOrder: 0);
        await _jobCommands.UpdateStatusAsync(
            job0, "succeeded", 1, "Ready.", null, null, CancellationToken.None, outputsJson);

        var (http, handler) = TestHttp.Create();
        // GetOutputContent download
        handler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3, 4], "image/png");
        // UploadAsset for handoff
        handler.Enqueue(HttpStatusCode.Created, """{"id":"comfy-asset-1","hash":"hh","file_path":"out.png"}""");
        // Submit next stage job
        handler.Enqueue(HttpStatusCode.Created, """{"id":"cloud-hand-1","status":"pending"}""");
        var service = CreateService(http);

        var run = await service.ContinuePipelineRunAsync(
            pipeline.Id,
            new PipelineContinueRunRequest { AfterJobId = job0 },
            CancellationToken.None);

        Assert.Equal("cloud-hand-1", run.CurrentJob!.CloudJobId);
        Assert.Equal(1, run.CurrentStageOrder);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task ContinuePipelineRunAsync_PreviousNotSucceeded_Throws()
    {
        await SetLocalBaseAsync();
        var wf = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest { Name = "run-fail", Prompt = SavePrompt() },
            CancellationToken.None);
        var pipeline = await _pipelineCommands.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "fail-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-running",
            sourceAssetId: null,
            status: "running",
            ingestMetaJson: null,
            promptJson: null,
            CancellationToken.None,
            pipelineId: pipeline.Id,
            pipelineStageOrder: 0);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """{"id":"cloud-running","status":"running"}""");
        var service = CreateService(http);

        var ex = await Assert.ThrowsAsync<ServerException>(
            () => service.ContinuePipelineRunAsync(
                pipeline.Id,
                new PipelineContinueRunRequest { AfterJobId = jobId },
                CancellationToken.None));
        Assert.Equal(ErrorCode.PipelineRunNotActive, ex.Code);
    }

    [Fact]
    public async Task StartPipelineRunAsync_Stage0_SubmitsJob()
    {
        await SetLocalBaseAsync();
        var wf0 = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest { Name = "pipe-start0", Prompt = SavePrompt() },
            CancellationToken.None);
        var wf1 = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest { Name = "pipe-start1", Prompt = LoadPrompt() },
            CancellationToken.None);
        var pipeline = await _pipelineCommands.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "start-pipe",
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
                                From = new PipelineHandoffEndpoint { NodeId = "9", Slot = 0 },
                                To = new PipelineHandoffEndpoint { NodeId = "1", Slot = 0 }
                            }
                        ]
                    }
                ]
            },
            CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Created, """{"id":"cloud-pipe-0","status":"pending"}""");
        var service = CreateService(http);

        var run = await service.StartPipelineRunAsync(
            pipeline.Id,
            new PipelineStartRunRequest { PauseAfterEachStage = true },
            CancellationToken.None);

        Assert.Equal("cloud-pipe-0", run.CurrentJob!.CloudJobId);
        Assert.Equal(0, run.CurrentStageOrder);
        Assert.True(run.CurrentJob.PipelinePauseAfterEachStage);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task StartRunAsync_WithInputBinding_UploadsAssetThenSubmits()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertMinimalAssetAsync("bind.png", "hash-bind");
        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, [7, 7, 7], "image/png");

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Created, """{"id":"comfy-bind","hash":"bb","file_path":"bind.png"}""");
        handler.Enqueue(HttpStatusCode.Created, """{"id":"cloud-bind-job","status":"queued"}""");
        var service = CreateService(http);

        var job = await service.StartRunAsync(
            assetId,
            new ComfyCloudStartJobRequest
            {
                Workflow = LoadPrompt(),
                Inputs =
                [
                    new ComfyCloudJobInputBinding
                    {
                        NodeId = "1",
                        Input = "image",
                        AssetId = assetId
                    }
                ]
            },
            CancellationToken.None);

        Assert.Equal("cloud-bind-job", job.CloudJobId);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Contains("/api/v2/assets", handler.Requests[0].RequestUri!.AbsolutePath);
        Assert.Contains("/api/v2/jobs", handler.Requests[1].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task UploadLibraryAssetAsync_ReadsSeaweedAndUploads()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertMinimalAssetAsync("lib.png", "hash-lib-up");
        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, [9, 9, 9], "image/png");

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"lib-up-1","name":"lib.png","hash":"abc","tags":["input"],"created_new":true,"mime_type":"image/png"}""");
        var service = CreateService(http);

        var result = await service.UploadLibraryAssetAsync(
            assetId,
            new ComfyCloudUploadAssetRequest { StripMetadata = false },
            CancellationToken.None);

        Assert.Equal("lib-up-1", result.ComfyAssetId);
        Assert.Equal(assetId, result.AssetId);
        Assert.Contains("input", result.Tags!);
        Assert.Contains("/api/assets", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task UploadLibraryAssetAsync_DotFilename_Throws()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertMinimalAssetAsync("ok.png", "hash-dot");
        var (http, _) = TestHttp.Create();
        var service = CreateService(http);

        await Assert.ThrowsAsync<ServerException>(
            () => service.UploadLibraryAssetAsync(
                assetId,
                new ComfyCloudUploadAssetRequest { FileName = ".hidden.png", StripMetadata = false },
                CancellationToken.None));
    }

    [Fact]
    public async Task GetPipelineProgressAsync_ReturnsRun()
    {
        await SetLocalBaseAsync();
        var wf = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest { Name = "prog-wf", Prompt = SavePrompt() },
            CancellationToken.None);
        var pipeline = await _pipelineCommands.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "prog-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);
        var outputsJson = """[{"id":"o1","url":"https://x/a.png","name":"a.png","contentType":"image/png","type":"image"}]""";
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-prog",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
            CancellationToken.None,
            pipelineId: pipeline.Id,
            pipelineStageOrder: 0);
        await _jobCommands.UpdateStatusAsync(
            jobId, "succeeded", 1, "Ready.", null, null, CancellationToken.None, outputsJson);

        var (http, _) = TestHttp.Create();
        var service = CreateService(http);
        var run = await service.GetPipelineProgressAsync(pipeline.Id, jobId, CancellationToken.None);
        Assert.Equal(pipeline.Id, run.PipelineId);
        Assert.Equal(jobId, run.CurrentJob!.Id);
    }

    private async Task<long> InsertMinimalAssetAsync(string fileName, string hash)
    {
        await using var connection = new SqliteConnection(
            SqliteHelper.BuildConnectionString(_dbPath));
        await connection.OpenAsync();
        await using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys=ON;";
            await pragma.ExecuteNonQueryAsync();
        }

        await using var insert = connection.CreateCommand();
        insert.CommandText = $"""
            INSERT INTO {TAssets} (
                {TAssets_FileName},
                {TAssets_FileType},
                {TAssets_MIMEType},
                {TAssets_ContentHash},
                {TAssets_IsNSFW},
                {TAssets_SizeBytes},
                {TAssets_AssetStorageKey},
                {TAssets_ThumbnailStorageKey},
                {TAssets_PixelWidth},
                {TAssets_PixelHeight},
                {TAssets_UploadDate},
                {TAssets_HasWorkflow},
                {TAssets_HasPrompt}
            ) VALUES (
                $fileName, 'image', 'image/png', $hash, 0, 10,
                'assets/' || $hash, 'thumbs/' || $hash,
                1, 1, $upload, 0, 0
            )
            RETURNING {TAssets_Id}
            """;
        insert.Parameters.AddWithValue("$fileName", fileName);
        insert.Parameters.AddWithValue("$hash", hash);
        insert.Parameters.AddWithValue("$upload", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        var id = await insert.ExecuteScalarAsync();
        return Convert.ToInt64(id);
    }
}
