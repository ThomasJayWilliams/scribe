using System.Net;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// Start/prompt/output/pipeline paths for ComfyCloudService — SQLite + QueueHttpHandler.
/// </summary>
public sealed class ComfyCloudServiceRunTests : IDisposable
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

    public ComfyCloudServiceRunTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-comfy-run-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();
        _settingsCommands = new AppSettingsCommands(_options);
        _settingsQueries = new AppSettingsQueries(_options);
        _jobCommands = new ComfyCloudJobCommands(_options);
        _jobQueries = new ComfyCloudJobQueries(_options);
        _assetQueries = new AssetQueries(exiftoolWrapper: null!, seaweedFSClient: null!, _options);
        _workflowQueries = new WorkflowQueries(_options);
        _pipelineQueries = new PipelineQueries(_options);
        _pipelineCommands = new PipelineCommands(_options, _pipelineQueries);
        var tagCommands = new TagCommands(_options);
        _workflowCommands = new WorkflowCommands(
            _options,
            tagCommands,
            exiftool: null!,
            seaweed: null!,
            assetQueries: null!);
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
            exiftool: null!,
            seaweed: null!,
            NullLogger<ComfyCloudService>.Instance);

    private async Task SetLocalBaseAsync()
    {
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudBaseUrl,
            "http://127.0.0.1:8180/",
            CancellationToken.None);
    }

    private static JsonElement ApiPrompt()
    {
        using var doc = JsonDocument.Parse("""{"1":{"class_type":"CheckpointLoaderSimple","inputs":{}}}""");
        return doc.RootElement.Clone();
    }

    [Fact]
    public async Task StartRunFromWorkflowAsync_SubmitsAndPersists()
    {
        await SetLocalBaseAsync();
        var workflow = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest
            {
                Name = "run-wf",
                Prompt = ApiPrompt()
            },
            CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Created, """{"id":"cloud-wf-1","status":"pending"}""");
        var service = CreateService(http);

        var job = await service.StartRunFromWorkflowAsync(
            workflow.Id,
            request: null,
            CancellationToken.None);

        Assert.Equal("cloud-wf-1", job.CloudJobId);
        Assert.Equal(workflow.Id, job.SourceWorkflowId);
        Assert.Null(job.SourceAssetId);
        Assert.Contains("/api/v2/jobs", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task StartRunAsync_WithEditedWorkflow_Submits()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertMinimalAssetAsync("src.png", "hash-run-src");

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Created, """{"id":"cloud-asset-1","status":"queued"}""");
        var service = CreateService(http);

        var job = await service.StartRunAsync(
            assetId,
            new ComfyCloudStartJobRequest { Workflow = ApiPrompt() },
            CancellationToken.None);

        Assert.Equal("cloud-asset-1", job.CloudJobId);
        Assert.Equal(assetId, job.SourceAssetId);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task GetJobPromptAsync_UsesStoredPrompt()
    {
        await SetLocalBaseAsync();
        var prompt = """{"1":{"class_type":"X","inputs":{}}}""";
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-prompt-1",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: prompt,
            CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        var service = CreateService(http);

        var vm = await service.GetJobPromptAsync(jobId, CancellationToken.None);
        Assert.Equal(JsonValueKind.Object, vm.Prompt.ValueKind);
        Assert.True(vm.Prompt.TryGetProperty("1", out _));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetJobPromptAsync_RecoversFromCloudWhenMissing()
    {
        await SetLocalBaseAsync();
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-prompt-recover",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
            CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"format":"api","workflow":{"9":{"class_type":"SaveImage","inputs":{}}}}""");
        var service = CreateService(http);

        var vm = await service.GetJobPromptAsync(jobId, CancellationToken.None);
        Assert.True(vm.Prompt.TryGetProperty("9", out _));
        Assert.Contains("/workflow", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task FindJobForAssetAsync_ReturnsLatest()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertMinimalAssetAsync("find.png", "hash-find");
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-find-1",
            sourceAssetId: assetId,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
            CancellationToken.None);

        var (http, _) = TestHttp.Create();
        var service = CreateService(http);

        var found = await service.FindJobForAssetAsync(assetId, CancellationToken.None);
        Assert.NotNull(found);
        Assert.Equal(jobId, found!.Id);
        Assert.Null(await service.FindJobForAssetAsync(0, CancellationToken.None));
    }

    [Fact]
    public async Task TestConnectionAsync_Cloud_IncludesCredits()
    {
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudApiKey,
            "sk-test-abcdefghijklmnopqrstuvwxyz",
            CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, "{}"); // /api/user
        handler.Enqueue(HttpStatusCode.OK, """{"credits_remaining":11}""");
        var service = CreateService(http);

        var result = await service.TestConnectionAsync(CancellationToken.None);
        Assert.True(result.Ok);
        Assert.Equal(11, result.CreditsRemaining);
        Assert.Contains("credits", result.Message!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TestConnectionAsync_MapsServerException()
    {
        await SetLocalBaseAsync();
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Unauthorized, "nope");
        var service = CreateService(http);

        var result = await service.TestConnectionAsync(CancellationToken.None);
        Assert.False(result.Ok);
        Assert.False(string.IsNullOrWhiteSpace(result.Message));
    }

    [Fact]
    public async Task GetCreditsBalanceAsync_Cloud_ServerException_Unavailable()
    {
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudApiKey,
            "sk-test-abcdefghijklmnopqrstuvwxyz",
            CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        // balance probe fails → falls through to usage/timeseries.
        handler.Enqueue(HttpStatusCode.NotFound, "missing");
        handler.Enqueue(HttpStatusCode.Forbidden, "denied");
        var service = CreateService(http);

        var balance = await service.GetCreditsBalanceAsync(CancellationToken.None);
        Assert.False(balance.Available);
        Assert.False(string.IsNullOrWhiteSpace(balance.Message));
    }

    [Fact]
    public async Task RefreshJobAsync_Succeeded_PersistsOutputs()
    {
        await SetLocalBaseAsync();
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-out-1",
            sourceAssetId: null,
            status: "running",
            ingestMetaJson: null,
            promptJson: null,
            CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"id":"cloud-out-1","status":"succeeded","progress":{"value":1},"outputs":[{"id":"out-1","url":"https://x/a.png","name":"a.png","type":"image","content_type":"image/png"}]}""");
        // credits lookup may fire for cloud — local base skips it.
        var service = CreateService(http);

        var result = await service.RefreshJobAsync(jobId, CancellationToken.None);
        Assert.Equal("succeeded", result.Status);
        Assert.NotNull(result.Outputs);
        Assert.NotEmpty(result.Outputs!);
    }

    [Fact]
    public async Task GetOutputContentAsync_DownloadsBytes()
    {
        await SetLocalBaseAsync();
        var outputsJson = """[{"id":"out-dl","url":"https://signed/x","name":"out.png","contentType":"image/png","type":"image"}]""";
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-dl-1",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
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
        handler.EnqueueBytes(HttpStatusCode.OK, [10, 20, 30], "image/png");
        var service = CreateService(http);

        var (bytes, contentType, fileName) = await service.GetOutputContentAsync(
            jobId,
            "out-dl",
            CancellationToken.None);

        Assert.Equal([10, 20, 30], bytes);
        Assert.Equal("image/png", contentType);
        Assert.Equal("out.png", fileName);
        Assert.Contains("/content", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task GetOutputContentAsync_EmptyOutputId_Throws()
    {
        await SetLocalBaseAsync();
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-dl-empty",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
            CancellationToken.None);

        var (http, _) = TestHttp.Create();
        var service = CreateService(http);
        await Assert.ThrowsAsync<ServerException>(
            () => service.GetOutputContentAsync(jobId, "  ", CancellationToken.None));
    }

    [Fact]
    public async Task StartPipelineRunAsync_NoStages_Throws()
    {
        await SetLocalBaseAsync();
        var pipelineId = await InsertEmptyPipelineAsync("empty-pipe");

        var (http, _) = TestHttp.Create();
        var service = CreateService(http);

        var ex = await Assert.ThrowsAsync<ServerException>(
            () => service.StartPipelineRunAsync(pipelineId, null, CancellationToken.None));
        Assert.Equal(ErrorCode.PipelineStagesInvalid, ex.Code);
    }

    [Fact]
    public async Task CancelPipelineRunAsync_CancelsActiveStage()
    {
        await SetLocalBaseAsync();
        var workflow = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest
            {
                Name = "cancel-wf",
                Prompt = ApiPrompt()
            },
            CancellationToken.None);
        var pipeline = await _pipelineCommands.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "cancel-pipe",
                Stages =
                [
                    new PipelineStageWriteModel { WorkflowId = workflow.Id }
                ]
            },
            CancellationToken.None);
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-pipe-cancel",
            sourceAssetId: null,
            status: "running",
            ingestMetaJson: null,
            promptJson: null,
            CancellationToken.None,
            pipelineId: pipeline.Id,
            pipelineStageOrder: 0);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """{"id":"cloud-pipe-cancel","status":"cancelled"}""");
        var service = CreateService(http);

        var run = await service.CancelPipelineRunAsync(
            pipeline.Id,
            new PipelineCancelRunRequest { JobId = jobId },
            CancellationToken.None);

        Assert.Contains("cancel", run.Status, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("canceled", run.CurrentJob!.Status);
        Assert.Contains("/cancel", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ContinuePipelineRunAsync_MissingAfterJobId_Throws()
    {
        await SetLocalBaseAsync();
        var workflow = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest
            {
                Name = "cont-wf0",
                Prompt = ApiPrompt()
            },
            CancellationToken.None);
        var pipeline = await _pipelineCommands.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "cont-pipe",
                Stages =
                [
                    new PipelineStageWriteModel { WorkflowId = workflow.Id }
                ]
            },
            CancellationToken.None);

        var (http, _) = TestHttp.Create();
        var service = CreateService(http);

        await Assert.ThrowsAsync<ServerException>(
            () => service.ContinuePipelineRunAsync(
                pipeline.Id,
                new PipelineContinueRunRequest { AfterJobId = 0 },
                CancellationToken.None));
    }

    [Fact]
    public async Task GetWorkflowPromptAsync_ReturnsStored()
    {
        await SetLocalBaseAsync();
        var workflow = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest
            {
                Name = "prompt-wf",
                Prompt = ApiPrompt()
            },
            CancellationToken.None);

        var (http, _) = TestHttp.Create();
        var service = CreateService(http);
        var vm = await service.GetWorkflowPromptAsync(workflow.Id, CancellationToken.None);
        Assert.Equal(workflow.Id, vm.WorkflowId);
        Assert.Equal(JsonValueKind.Object, vm.Prompt.ValueKind);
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

    private async Task<long> InsertEmptyPipelineAsync(string name)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        await using var connection = new SqliteConnection(
            SqliteHelper.BuildConnectionString(_dbPath));
        await connection.OpenAsync();
        await using var insert = connection.CreateCommand();
        insert.CommandText = $"""
            INSERT INTO {TPipelines} (
                {TPipelines_Name},
                {TPipelines_Description},
                {TPipelines_CreatedAt},
                {TPipelines_UpdatedAt}
            ) VALUES ($name, NULL, $now, $now)
            RETURNING {TPipelines_Id}
            """;
        insert.Parameters.AddWithValue("$name", name);
        insert.Parameters.AddWithValue("$now", now);
        var id = await insert.ExecuteScalarAsync();
        return Convert.ToInt64(id);
    }
}
