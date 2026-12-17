using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

public sealed class ComfyCloudControllerTests : IDisposable
{
    private readonly string _dbPath;
    private readonly ComfyCloudService _service;

    public ComfyCloudControllerTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-comfy-ctrl-{Guid.NewGuid():N}.db");
        var options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(options).Initialize();
        var settingsCommands = new AppSettingsCommands(options);
        var settingsQueries = new AppSettingsQueries(options);
        var jobQueries = new ComfyCloudJobQueries(options);
        var jobCommands = new ComfyCloudJobCommands(options);
        var assetQueries = new AssetQueries(null!, null!, options);
        var workflowQueries = new WorkflowQueries(options);
        var pipelineQueries = new PipelineQueries(options);
        var pipelineCommands = new PipelineCommands(options, pipelineQueries);
        var tagCommands = new TagCommands(options);
        var workflowCommands = new WorkflowCommands(options, tagCommands, null!, null!, null!);
        var projectQueries = new ProjectQueries(options);
        var projectCommands = new ProjectCommands(
            options,
            projectQueries,
            new Lazy<AssetCommands>(() => throw new InvalidOperationException()),
            new Lazy<WorkflowCommands>(() => workflowCommands),
            new Lazy<PipelineCommands>(() => pipelineCommands));
        var (http, _) = TestHttp.Create();
        _service = new ComfyCloudService(
            settingsCommands,
            settingsQueries,
            new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance),
            new ComfyCloudOptions(),
            jobCommands,
            jobQueries,
            assetQueries,
            workflowQueries,
            projectCommands,
            pipelineCommands,
            pipelineQueries,
            null!,
            null!,
            NullLogger<ComfyCloudService>.Instance);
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

    private static T Bind<T>(T controller) where T : ControllerBase
    {
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        return controller;
    }

    [Fact]
    public async Task GetAndSetAndClearSettings()
    {
        var controller = Bind(new ComfyCloudController(_service));
        var get = Assert.IsType<OkObjectResult>(await controller.GetSettingsAsync(CancellationToken.None));
        Assert.IsType<ComfyCloudSettingsStatus>(get.Value);

        var set = Assert.IsType<OkObjectResult>(await controller.SetSettingsAsync(
            new ComfyCloudApiKeyRequest { ApiKey = "abcdefghijklmnop", BaseUrl = "http://127.0.0.1:8180/" },
            CancellationToken.None));
        var status = Assert.IsType<ComfyCloudSettingsStatus>(set.Value);
        Assert.True(status.Configured);

        var clear = await controller.ClearApiKeyAsync(CancellationToken.None);
        Assert.IsType<NoContentResult>(clear);
    }

    [Fact]
    public async Task GetCredits_Local_AvailableFalse()
    {
        await _service.SetSettingsAsync(
            new ComfyCloudApiKeyRequest { BaseUrl = "http://127.0.0.1:8180/" },
            CancellationToken.None);
        var controller = Bind(new ComfyCloudController(_service));
        var result = Assert.IsType<OkObjectResult>(
            await controller.GetCreditsAsync(CancellationToken.None));
        var credits = Assert.IsType<ComfyCloudCreditsBalance>(result.Value);
        Assert.False(credits.Available);
    }

    [Fact]
    public async Task GetPrompt_InvalidId_BadRequest()
    {
        var controller = Bind(new ComfyCloudController(_service));
        var result = Assert.IsType<BadRequestObjectResult>(
            await controller.GetPromptAsync(0, CancellationToken.None));
        Assert.IsType<JsonError>(result.Value);
    }
}
