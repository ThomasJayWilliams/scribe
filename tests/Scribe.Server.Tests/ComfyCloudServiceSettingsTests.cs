using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>Settings/status paths for ComfyCloudService — no real Cloud/Exif/weed.</summary>
public sealed class ComfyCloudServiceSettingsTests : IDisposable
{
    private readonly string _dbPath;
    private readonly AppSettingsCommands _settingsCommands;
    private readonly AppSettingsQueries _settingsQueries;
    private readonly ComfyCloudJobCommands _jobCommands;
    private readonly ComfyCloudJobQueries _jobQueries;
    private readonly AssetQueries _assetQueries;
    private readonly WorkflowQueries _workflowQueries;
    private readonly ProjectCommands _projectCommands;
    private readonly PipelineCommands _pipelineCommands;
    private readonly PipelineQueries _pipelineQueries;

    public ComfyCloudServiceSettingsTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-comfy-svc-{Guid.NewGuid():N}.db");
        var options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(options).Initialize();
        _settingsCommands = new AppSettingsCommands(options);
        _settingsQueries = new AppSettingsQueries(options);
        _jobCommands = new ComfyCloudJobCommands(options);
        _jobQueries = new ComfyCloudJobQueries(options);
        _assetQueries = new AssetQueries(exiftoolWrapper: null!, seaweedFSClient: null!, options);
        _workflowQueries = new WorkflowQueries(options);
        _pipelineQueries = new PipelineQueries(options);
        _pipelineCommands = new PipelineCommands(options, _pipelineQueries);
        var tagCommands = new TagCommands(options);
        var workflowCommands = new WorkflowCommands(
            options,
            tagCommands,
            exiftool: null!,
            seaweed: null!,
            assetQueries: null!);
        var projectQueries = new ProjectQueries(options);
        _projectCommands = new ProjectCommands(
            options,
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

    [Fact]
    public async Task GetSettingsStatus_Unconfigured_Cloud()
    {
        var (http, _) = TestHttp.Create();
        var service = CreateService(http);
        var status = await service.GetSettingsStatusAsync(CancellationToken.None);
        Assert.False(status.Configured);
        Assert.Null(status.MaskedKey);
        Assert.StartsWith("https://cloud.comfy.org", status.BaseUrl);
    }

    [Fact]
    public async Task SetSettings_StoresKeyAndBaseUrl()
    {
        var (http, _) = TestHttp.Create();
        var service = CreateService(http);

        var status = await service.SetSettingsAsync(
            new ComfyCloudApiKeyRequest
            {
                ApiKey = "sk-test-abcdefghijklmnopqrstuvwxyz",
                BaseUrl = "http://127.0.0.1:8180/"
            },
            CancellationToken.None);

        Assert.True(status.Configured);
        Assert.NotNull(status.MaskedKey);
        Assert.NotEqual("sk-test-abcdefghijklmnopqrstuvwxyz", status.MaskedKey);
        Assert.Contains("127.0.0.1", status.BaseUrl);

        var stored = await _settingsQueries.GetAsync(AppSetting_ComfyCloudApiKey, CancellationToken.None);
        Assert.Equal("sk-test-abcdefghijklmnopqrstuvwxyz", stored);
    }

    [Fact]
    public async Task SetSettings_ClearBaseUrl_DeletesCustom()
    {
        var (http, _) = TestHttp.Create();
        var service = CreateService(http);
        await service.SetSettingsAsync(
            new ComfyCloudApiKeyRequest { BaseUrl = "http://127.0.0.1:8180/" },
            CancellationToken.None);
        await service.SetSettingsAsync(
            new ComfyCloudApiKeyRequest { BaseUrl = "   " },
            CancellationToken.None);

        var custom = await _settingsQueries.GetAsync(AppSetting_ComfyCloudBaseUrl, CancellationToken.None);
        Assert.True(string.IsNullOrEmpty(custom));
    }

    [Fact]
    public async Task TestConnection_UsesStoredLocalBase()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(System.Net.HttpStatusCode.OK, "{}");
        var service = CreateService(http);
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudBaseUrl,
            "http://127.0.0.1:8180/",
            CancellationToken.None);

        await service.TestConnectionAsync(CancellationToken.None);
        Assert.Contains("/api/v2/health", handler.Requests[0].RequestUri!.AbsolutePath);
    }
}
