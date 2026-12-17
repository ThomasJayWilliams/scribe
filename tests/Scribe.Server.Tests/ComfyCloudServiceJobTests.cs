using System.Net;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// Job/credits paths for ComfyCloudService — SQLite + QueueHttpHandler, no Exif/weed/network.
/// </summary>
public sealed class ComfyCloudServiceJobTests : IDisposable
{
    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly AppSettingsCommands _settingsCommands;
    private readonly AppSettingsQueries _settingsQueries;
    private readonly ComfyCloudJobCommands _jobCommands;
    private readonly ComfyCloudJobQueries _jobQueries;
    private readonly AssetQueries _assetQueries;
    private readonly WorkflowQueries _workflowQueries;
    private readonly ProjectCommands _projectCommands;
    private readonly PipelineCommands _pipelineCommands;
    private readonly PipelineQueries _pipelineQueries;

    public ComfyCloudServiceJobTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-comfy-jobs-{Guid.NewGuid():N}.db");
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
        var workflowCommands = new WorkflowCommands(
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
            workflowCommands: new Lazy<WorkflowCommands>(() => workflowCommands),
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

    private ComfyCloudService CreateService(HttpClient http, string? defaultBaseUrl = null) =>
        new(
            _settingsCommands,
            _settingsQueries,
            new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance),
            new ComfyCloudOptions
            {
                BaseUrl = defaultBaseUrl ?? "https://cloud.comfy.org/"
            },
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

    [Fact]
    public async Task ListRecentJobsAsync_ReturnsInsertedJobs()
    {
        await SetLocalBaseAsync();
        var (http, _) = TestHttp.Create();
        var service = CreateService(http);

        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-list-svc-1",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: """{"1":{"class_type":"X","inputs":{}}}""",
            cancellationToken: CancellationToken.None);

        var list = await service.ListRecentJobsAsync(10, CancellationToken.None);
        var listed = Assert.Single(list);
        Assert.Equal(jobId, listed.Id);
        Assert.Equal("cloud-list-svc-1", listed.CloudJobId);
        Assert.Equal("succeeded", listed.Status);
    }

    [Fact]
    public async Task ListRecentJobsAsync_CloudEnrichesCreditsFromBillingMap()
    {
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudApiKey,
            "sk-test-abcdefghijklmnopqrstuvwxyz",
            CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "job-enrich-1",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
            cancellationToken: CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"events":[{"type":"api_node_usage","job_id":"job-enrich-1","credits_used":7.5}],"has_more":false}""");
        var service = CreateService(http);

        var list = await service.ListRecentJobsAsync(10, CancellationToken.None);
        var listed = Assert.Single(list);
        Assert.Equal(jobId, listed.Id);
        Assert.Equal(7.5, listed.CreditsUsed);
        Assert.Contains("/api/billing/events", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task MarkJobIngestedAsync_MergesAssetIds()
    {
        await SetLocalBaseAsync();
        var (http, _) = TestHttp.Create();
        var service = CreateService(http);

        var assetA = await InsertMinimalAssetAsync("ingest-a.png", "hash-ingest-a");
        var assetB = await InsertMinimalAssetAsync("ingest-b.png", "hash-ingest-b");
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-ingest-1",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
            cancellationToken: CancellationToken.None);

        var first = await service.MarkJobIngestedAsync(
            jobId,
            new ComfyCloudJobIngestedRequest { AssetIds = [assetA] },
            CancellationToken.None);
        Assert.Equal(assetA, Assert.Single(first.IngestedAssetIds!));

        var second = await service.MarkJobIngestedAsync(
            jobId,
            new ComfyCloudJobIngestedRequest { AssetIds = [assetB, assetA] },
            CancellationToken.None);
        Assert.Equal(2, second.IngestedAssetIds!.Count);
        Assert.Contains(assetA, second.IngestedAssetIds);
        Assert.Contains(assetB, second.IngestedAssetIds);
    }

    [Fact]
    public async Task MarkJobIngestedAsync_EmptyAssetIds_Throws()
    {
        await SetLocalBaseAsync();
        var (http, _) = TestHttp.Create();
        var service = CreateService(http);

        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-ingest-empty",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
            cancellationToken: CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ServerException>(
            () => service.MarkJobIngestedAsync(
                jobId,
                new ComfyCloudJobIngestedRequest { AssetIds = [] },
                CancellationToken.None));
        Assert.Equal(ErrorCode.IdIsInvalid, ex.Code);
    }

    [Fact]
    public async Task GetCreditsBalanceAsync_Local_Unavailable()
    {
        await SetLocalBaseAsync();
        var (http, _) = TestHttp.Create();
        var service = CreateService(http);

        var balance = await service.GetCreditsBalanceAsync(CancellationToken.None);
        Assert.False(balance.Available);
        Assert.Contains("local", balance.Message!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("127.0.0.1", balance.BaseUrl!);
    }

    [Fact]
    public async Task GetCreditsBalanceAsync_Cloud_Ok()
    {
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudApiKey,
            "sk-test-abcdefghijklmnopqrstuvwxyz",
            CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"credits_remaining":42.5,"currency":"USD"}""");
        var service = CreateService(http);

        var balance = await service.GetCreditsBalanceAsync(CancellationToken.None);
        Assert.True(balance.Available);
        Assert.Equal(42.5, balance.CreditsRemaining);
        Assert.Equal("USD", balance.Currency);
        Assert.Contains("/api/billing/balance", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task GetCreditsBalanceAsync_Cloud_MissingKey_Unavailable()
    {
        var (http, _) = TestHttp.Create();
        var service = CreateService(http);

        var balance = await service.GetCreditsBalanceAsync(CancellationToken.None);
        Assert.False(balance.Available);
        Assert.Contains("API key", balance.Message!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CancelJobAsync_PersistsCancelledStatus()
    {
        await SetLocalBaseAsync();
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-cancel-1",
            sourceAssetId: null,
            status: "running",
            ingestMetaJson: null,
            promptJson: null,
            cancellationToken: CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"id":"cloud-cancel-1","status":"cancelled"}""");
        var service = CreateService(http);

        var result = await service.CancelJobAsync(jobId, CancellationToken.None);
        // Wire "cancelled" is normalized to "canceled" for storage.
        Assert.Equal("canceled", result.Status);
        Assert.Contains("/cancel", handler.Requests[0].RequestUri!.AbsolutePath);

        var stored = await _jobQueries.GetByIdAsync(jobId, CancellationToken.None);
        Assert.Equal("canceled", stored.Status);
    }

    [Fact]
    public async Task CancelJobAsync_Terminal_NoHttp()
    {
        await SetLocalBaseAsync();
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-cancel-done",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: null,
            cancellationToken: CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        var service = CreateService(http);

        var result = await service.CancelJobAsync(jobId, CancellationToken.None);
        Assert.Equal("succeeded", result.Status);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task RefreshJobAsync_PersistsRemoteStatus()
    {
        await SetLocalBaseAsync();
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-refresh-1",
            sourceAssetId: null,
            status: "pending",
            ingestMetaJson: null,
            promptJson: null,
            cancellationToken: CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"id":"cloud-refresh-1","status":"running","progress":{"value":0.4,"message":"Denoising"}}""");
        var service = CreateService(http);

        var result = await service.RefreshJobAsync(jobId, CancellationToken.None);
        Assert.Equal("running", result.Status);
        Assert.Equal(0.4, result.Progress);
        Assert.Contains("/api/v2/jobs/cloud-refresh-1", handler.Requests[0].RequestUri!.AbsolutePath);

        var stored = await _jobQueries.GetByIdAsync(jobId, CancellationToken.None);
        Assert.Equal("running", stored.Status);
    }

    [Fact]
    public async Task RefreshJobAsync_TerminalFailed_NoHttp()
    {
        await SetLocalBaseAsync();
        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-refresh-failed",
            sourceAssetId: null,
            status: "failed",
            ingestMetaJson: null,
            promptJson: null,
            cancellationToken: CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        var service = CreateService(http);

        var result = await service.RefreshJobAsync(jobId, CancellationToken.None);
        Assert.Equal("failed", result.Status);
        Assert.Empty(handler.Requests);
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
