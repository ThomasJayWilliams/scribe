using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Scribe.Server;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// Controller + SQLite smoke: exercise request mapping and core CRUD without Exif/FFmpeg/Seaweed theater.
/// </summary>
public sealed class ControllerSmokeTests : IDisposable
{
    private const string ApiPrompt = """{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"}}}""";

    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly TagCommands _tagCommands;
    private readonly TagQueries _tagQueries;
    private readonly WorkflowCommands _workflowCommands;
    private readonly WorkflowQueries _workflowQueries;
    private readonly ProjectCommands _projectCommands;
    private readonly ProjectQueries _projectQueries;
    private readonly PipelineCommands _pipelineCommands;
    private readonly PipelineQueries _pipelineQueries;
    private readonly ModelCommands _modelCommands;
    private readonly ModelQueries _modelQueries;
    private readonly AppSettingsCommands _settingsCommands;
    private readonly AppSettingsQueries _settingsQueries;

    public ControllerSmokeTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-ctrl-smoke-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();

        _tagCommands = new TagCommands(_options);
        _tagQueries = new TagQueries(_options);
        _workflowCommands = new WorkflowCommands(
            _options,
            _tagCommands,
            exiftool: null!,
            seaweed: null!,
            assetQueries: null!);
        _workflowQueries = new WorkflowQueries(_options);
        _pipelineQueries = new PipelineQueries(_options);
        _pipelineCommands = new PipelineCommands(_options, _pipelineQueries);
        _projectQueries = new ProjectQueries(_options);
        _projectCommands = new ProjectCommands(
            _options,
            _projectQueries,
            assetCommands: new Lazy<AssetCommands>(() =>
                throw new InvalidOperationException("Asset delete not used.")),
            workflowCommands: new Lazy<WorkflowCommands>(() => _workflowCommands),
            pipelineCommands: new Lazy<PipelineCommands>(() => _pipelineCommands));
        _modelQueries = new ModelQueries(_options);
        _modelCommands = new ModelCommands(
            _options,
            seaweedFSClient: null!,
            thumbnailGenerator: null!,
            queries: _modelQueries,
            tagCommands: _tagCommands,
            logger: NullLogger<ModelCommands>.Instance);
        _settingsCommands = new AppSettingsCommands(_options);
        _settingsQueries = new AppSettingsQueries(_options);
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
            // best-effort cleanup
        }
    }

    [Fact]
    public async Task ReadyController_ReturnsReadyWhenFilerMarked()
    {
        var seaweed = new SeaweedReadiness(UnreachableSeaweedOptions());
        seaweed.MarkFilerReady();
        var gate = new LocalSessionGate(new FakeHostLifetime());
        var controller = Bind(new ReadyController(seaweed, gate));
        controller.ControllerContext.HttpContext.Request.Method = HttpMethods.Get;

        var result = await controller.Get(CancellationToken.None);
        var ok = Assert.IsType<OkObjectResult>(result);
        var json = JsonSerializer.Serialize(ok.Value);
        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement.GetProperty("server").GetBoolean());
        Assert.True(doc.RootElement.GetProperty("filer").GetBoolean());
        Assert.Equal("ready", doc.RootElement.GetProperty("status").GetString());
        Assert.Equal(gate.SessionToken, doc.RootElement.GetProperty("sessionToken").GetString());
    }

    [Fact]
    public async Task ReadyController_Options_IsOk_WithoutProbe()
    {
        var seaweed = new SeaweedReadiness(UnreachableSeaweedOptions());
        var gate = new LocalSessionGate(new FakeHostLifetime());
        var controller = Bind(new ReadyController(seaweed, gate));
        controller.ControllerContext.HttpContext.Request.Method = HttpMethods.Options;

        var result = await controller.Get(CancellationToken.None);
        Assert.IsType<OkResult>(result);
        Assert.False(seaweed.IsFilerReady);
    }

    [Fact]
    public void BootLogsController_ReturnsSnapshotLines()
    {
        StartupLogBuffer.Shared.Info("Scribe.Tests", $"boot-line-{Guid.NewGuid():N}");
        var controller = Bind(new BootLogsController());
        controller.ControllerContext.HttpContext.Request.Method = HttpMethods.Get;

        var result = controller.Get(after: 0);
        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(ok.Value);
    }

    [Fact]
    public async Task TagsController_Create_List_Rename_Delete()
    {
        var controller = Bind(new TagsController(_tagCommands, _tagQueries));

        var created = Assert.IsType<OkObjectResult>(
            await controller.Post("ctrl-tag", CancellationToken.None));
        var tag = Assert.IsType<TagViewModel>(created.Value);
        Assert.Equal("ctrl-tag", tag.Name);

        var empty = await Assert.ThrowsAsync<ServerException>(() =>
            controller.Post("  ", CancellationToken.None));
        Assert.Equal(400, empty.StatusCode);

        var listed = Assert.IsType<OkObjectResult>(
            await controller.Get(search: "ctrl-tag", pageSize: 20, pageNumber: 1, CancellationToken.None));
        var page = Assert.IsType<PagedResponse<TagViewModel>>(listed.Value);
        Assert.Contains(page.Items!, t => t.Id == tag.Id);

        Assert.IsType<OkResult>(
            await controller.Put(tag.Id, "ctrl-tag-renamed", CancellationToken.None));
        Assert.IsType<NoContentResult>(
            await controller.Delete(tag.Id, CancellationToken.None));

        var badId = Assert.IsType<BadRequestObjectResult>(
            await controller.Delete(0, CancellationToken.None));
        Assert.NotNull(badId.Value);
    }

    [Fact]
    public async Task WorkflowsController_Create_List_Get_Delete()
    {
        var controller = Bind(new WorkflowsController(
            _workflowCommands,
            _workflowQueries,
            new Lazy<ComfyCloudService>(() =>
                throw new InvalidOperationException("Comfy not used."))));

        var create = Assert.IsType<OkObjectResult>(
            await controller.CreateAsync(
                new WorkflowCreateRequest
                {
                    Name = "ctrl-wf",
                    Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
                },
                CancellationToken.None));
        var wf = Assert.IsType<WorkflowViewModel>(create.Value);
        Assert.True(wf.Id > 0);

        var list = Assert.IsType<OkObjectResult>(
            await controller.ListAsync("ctrl-wf", null, null, 50, 1, CancellationToken.None));
        var page = Assert.IsType<PagedResponse<WorkflowShortViewModel>>(list.Value);
        Assert.Contains(page.Items!, w => w.Id == wf.Id);

        var get = Assert.IsType<OkObjectResult>(
            await controller.GetByIdAsync(wf.Id, CancellationToken.None));
        Assert.Equal(wf.Id, Assert.IsType<WorkflowViewModel>(get.Value).Id);

        Assert.IsType<NoContentResult>(
            await controller.DeleteAsync(wf.Id, CancellationToken.None));
    }

    [Fact]
    public async Task ProjectsController_Create_List_Finish_Unfreeze_Delete()
    {
        var controller = Bind(new ProjectsController(_projectCommands, _projectQueries));

        var create = Assert.IsType<OkObjectResult>(
            await controller.CreateAsync(
                new ProjectCreateRequest { Name = "ctrl-project" },
                CancellationToken.None));
        var project = Assert.IsType<ProjectViewModel>(create.Value);

        var list = Assert.IsType<OkObjectResult>(
            await controller.ListAsync("ctrl-project", finished: false, 50, 1, CancellationToken.None));
        var page = Assert.IsType<PagedResponse<ProjectShortViewModel>>(list.Value);
        Assert.Contains(page.Items!, p => p.Id == project.Id);

        var finished = Assert.IsType<OkObjectResult>(
            await controller.FinishAsync(project.Id, CancellationToken.None));
        Assert.True(Assert.IsType<ProjectViewModel>(finished.Value).IsFinished);

        var open = Assert.IsType<OkObjectResult>(
            await controller.UnfreezeAsync(project.Id, CancellationToken.None));
        Assert.False(Assert.IsType<ProjectViewModel>(open.Value).IsFinished);

        Assert.IsType<NoContentResult>(
            await controller.DeleteAsync(project.Id, request: null, CancellationToken.None));
    }

    [Fact]
    public async Task ProjectsController_LinkAssetsBatch_Ok()
    {
        var controller = Bind(new ProjectsController(_projectCommands, _projectQueries));
        var create = Assert.IsType<OkObjectResult>(
            await controller.CreateAsync(
                new ProjectCreateRequest { Name = "ctrl-batch-link" },
                CancellationToken.None));
        var project = Assert.IsType<ProjectViewModel>(create.Value);
        var a = await InsertStubAssetAsync("ctrl-batch-a", "a.png");
        var b = await InsertStubAssetAsync("ctrl-batch-b", "b.png");

        Assert.IsType<OkResult>(
            await controller.LinkAssetsBatchAsync(
                project.Id,
                new ProjectLinkAssetsBatchRequest { AssetIds = [a, b, a], Role = "Source" },
                CancellationToken.None));

        var detail = await _projectQueries.GetByIdAsync(project.Id, CancellationToken.None);
        Assert.Equal(2, detail.SourceAssetCount);
    }

    [Fact]
    public async Task WorkflowsController_Update_TagsOnly_Ok()
    {
        var tag = await _tagCommands.InsertTagAsync("wf-batch-tag", CancellationToken.None);
        var controller = Bind(new WorkflowsController(
            _workflowCommands,
            _workflowQueries,
            new Lazy<ComfyCloudService>(() =>
                throw new InvalidOperationException("Comfy not used."))));

        var create = Assert.IsType<OkObjectResult>(
            await controller.CreateAsync(
                new WorkflowCreateRequest
                {
                    Name = "ctrl-wf-tags",
                    Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
                },
                CancellationToken.None));
        var wf = Assert.IsType<WorkflowViewModel>(create.Value);

        Assert.IsType<OkResult>(
            await controller.UpdateAsync(
                wf.Id,
                new WorkflowUpdateRequest
                {
                    Name = "ctrl-wf-tags",
                    Tags = [tag.Name!]
                },
                CancellationToken.None));

        var reloaded = await _workflowQueries.GetByIdAsync(wf.Id, CancellationToken.None);
        Assert.Contains(reloaded.Tags!, t => t.Name == "wf-batch-tag");
    }

    [Fact]
    public async Task PipelinesController_Create_List_Delete()
    {
        var wfA = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest
            {
                Name = "pipe-stage-wf-a",
                Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
            },
            CancellationToken.None);
        var wfB = await _workflowCommands.CreateAsync(
            new WorkflowCreateRequest
            {
                Name = "pipe-stage-wf-b",
                Prompt = JsonDocument.Parse(
                    """{"10":{"class_type":"LoadImage","inputs":{"image":"in.png"}}}""")
                    .RootElement.Clone()
            },
            CancellationToken.None);

        var controller = Bind(new PipelinesController(
            _pipelineCommands,
            _pipelineQueries,
            new Lazy<ComfyCloudService>(() =>
                throw new InvalidOperationException("Comfy not used."))));

        var create = Assert.IsType<OkObjectResult>(
            await controller.CreateAsync(
                new PipelineCreateRequest
                {
                    Name = "ctrl-pipeline",
                    Stages =
                    [
                        new PipelineStageWriteModel { WorkflowId = wfA.Id },
                        new PipelineStageWriteModel
                        {
                            WorkflowId = wfB.Id,
                            HandoffPins =
                            [
                                new PipelineHandoffPin
                                {
                                    From = new PipelineHandoffEndpoint { NodeId = "1", Slot = 0 },
                                    To = new PipelineHandoffEndpoint { NodeId = "10", Slot = 0 }
                                }
                            ]
                        }
                    ]
                },
                CancellationToken.None));
        var pipeline = Assert.IsType<PipelineViewModel>(create.Value);

        var list = Assert.IsType<OkObjectResult>(
            await controller.ListAsync("ctrl-pipeline", null, 50, 1, CancellationToken.None));
        var page = Assert.IsType<PagedResponse<PipelineShortViewModel>>(list.Value);
        Assert.Contains(page.Items!, p => p.Id == pipeline.Id);

        Assert.IsType<NoContentResult>(
            await controller.DeleteAsync(pipeline.Id, CancellationToken.None));
    }

    [Fact]
    public async Task ModelsController_Create_List_ByFilenames()
    {
        var controller = Bind(new ModelsController(
            _modelCommands,
            _modelQueries,
            civitAiImport: null!));

        var create = Assert.IsType<OkObjectResult>(
            await controller.CreateAsync(
                new ModelCreateRequest { Name = "ctrl-model" },
                CancellationToken.None));
        var model = Assert.IsType<ModelViewModel>(create.Value);

        await _modelCommands.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "LORA",
                Filename = "ctrl-model.safetensors"
            },
            CancellationToken.None);

        var list = Assert.IsType<OkObjectResult>(
            await controller.ListAsync("ctrl-model", hideNSFW: false, tagId: null, 50, 1, CancellationToken.None));
        var page = Assert.IsType<PagedResponse<ModelShortViewModel>>(list.Value);
        Assert.Contains(page.Items!, m => m.Id == model.Id);

        var matches = Assert.IsType<OkObjectResult>(
            await controller.FindByFilenamesAsync(
                new ModelFilenamesRequest { Filenames = ["path/ctrl-model.safetensors"] },
                CancellationToken.None));
        var rows = Assert.IsAssignableFrom<IReadOnlyList<ModelFilenameMatchViewModel>>(matches.Value);
        Assert.Contains(rows, r => r.ModelId == model.Id);
    }

    [Fact]
    public async Task ServerSettingsController_Get_Set_NormalizesMode()
    {
        Assert.Equal(TabCloseMode_Keep, ServerSettingsController.NormalizeTabCloseMode(null));
        Assert.Equal(TabCloseMode_Ask, ServerSettingsController.NormalizeTabCloseMode(" ASK "));
        Assert.Equal(TabCloseMode_Shutdown, ServerSettingsController.NormalizeTabCloseMode("shutdown"));
        Assert.Equal(TabCloseMode_Keep, ServerSettingsController.NormalizeTabCloseMode("weird"));

        var controller = Bind(new ServerSettingsController(_settingsQueries, _settingsCommands));
        var before = Assert.IsType<OkObjectResult>(
            await controller.GetAsync(CancellationToken.None));
        Assert.Equal(
            TabCloseMode_Keep,
            Assert.IsType<ServerSettingsStatus>(before.Value).TabCloseMode);

        var after = Assert.IsType<OkObjectResult>(
            await controller.SetAsync(
                new ServerSettingsUpdateRequest { TabCloseMode = "ask" },
                CancellationToken.None));
        Assert.Equal(
            TabCloseMode_Ask,
            Assert.IsType<ServerSettingsStatus>(after.Value).TabCloseMode);
    }

    [Fact]
    public async Task CivitAiSettingsController_Set_Get_Clear_MasksKey()
    {
        var controller = Bind(new CivitAiSettingsController(_settingsCommands, _settingsQueries));

        var empty = Assert.IsType<OkObjectResult>(
            await controller.GetAsync(CancellationToken.None));
        Assert.False(Assert.IsType<CivitAiSettingsStatus>(empty.Value).Configured);

        var set = Assert.IsType<OkObjectResult>(
            await controller.SetAsync(
                new CivitAiApiKeyRequest { ApiKey = "abcdefghijklmnopqrstuvwxyz" },
                CancellationToken.None));
        var status = Assert.IsType<CivitAiSettingsStatus>(set.Value);
        Assert.True(status.Configured);
        Assert.NotNull(status.MaskedKey);
        Assert.DoesNotContain("abcdefghijklmnopqrstuvwxyz", status.MaskedKey, StringComparison.Ordinal);

        Assert.IsType<NoContentResult>(
            await controller.ClearAsync(CancellationToken.None));
        var cleared = Assert.IsType<OkObjectResult>(
            await controller.GetAsync(CancellationToken.None));
        Assert.False(Assert.IsType<CivitAiSettingsStatus>(cleared.Value).Configured);
    }

    [Fact]
    public async Task AssetController_InvalidId_ReturnsBadRequest()
    {
        var controller = Bind(new AssetController(
            queries: null!,
            commands: null!));

        var nodes = Assert.IsType<BadRequestObjectResult>(
            await controller.GetNodesAsync(0, CancellationToken.None));
        Assert.NotNull(nodes.Value);

        var export = Assert.IsType<BadRequestObjectResult>(
            await controller.ExportWorkflowAsync(-1, CancellationToken.None));
        Assert.NotNull(export.Value);
    }

    [Fact]
    public async Task SessionController_Claim_Loopback_AndRejectRemote()
    {
        var lifetime = new FakeHostLifetime();
        var gate = new LocalSessionGate(lifetime);
        var controller = Bind(new SessionController(gate));

        // Loopback claim via query string.
        var http = controller.ControllerContext.HttpContext;
        http.Connection.RemoteIpAddress = System.Net.IPAddress.Loopback;
        http.Request.Method = HttpMethods.Post;
        http.Request.QueryString = new QueryString(
            $"?session={gate.SessionToken}&owner=owner-a");

        var claimed = await controller.Claim();
        Assert.IsType<OkObjectResult>(claimed);

        // Non-loopback is forbidden.
        http.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("8.8.8.8");
        http.Request.QueryString = new QueryString(
            $"?session={gate.SessionToken}&owner=owner-a");
        var remote = await controller.Claim();
        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(remote).StatusCode);
    }

    private async Task<long> InsertStubAssetAsync(string hash, string fileName)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        await using var connection = new SqliteConnection(
            SqliteHelper.BuildConnectionString(_options.DatabasePath));
        await connection.OpenAsync();
        await using var insert = connection.CreateCommand();
        insert.CommandText = """
            INSERT INTO Assets (
                FileName, FileType, MIMEType, ContentHash, IsNSFW, SizeBytes, Comment,
                AssetStorageKey, ThumbnailStorageKey, PixelWidth, PixelHeight,
                Duration, Megapixels, FrameRate, UploadDate, HasWorkflow, HasPrompt
            ) VALUES (
                $fileName, 'png', 'image/png', $hash, 0, 12, NULL,
                $assetKey, $thumbKey, 8, 8,
                NULL, 0.000064, NULL, $upload, 0, 0
            )
            RETURNING Id
            """;
        insert.Parameters.AddWithValue("$fileName", fileName);
        insert.Parameters.AddWithValue("$hash", hash);
        insert.Parameters.AddWithValue("$assetKey", "assets/" + hash);
        insert.Parameters.AddWithValue("$thumbKey", "thumbs/" + hash);
        insert.Parameters.AddWithValue("$upload", now);
        return Convert.ToInt64(await insert.ExecuteScalarAsync());
    }

    private static T Bind<T>(T controller) where T : ControllerBase
    {
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        return controller;
    }

    private static SeaweedFSOptions UnreachableSeaweedOptions() => new()
    {
        Host = "http://127.0.0.1",
        MasterPort = 1,
        VolumePort = 1,
        FilerPort = 1,
        WeedExecutableName = "weed",
        WeedWorkingDirName = "seaweed",
        DataDirName = "data",
        AssetsDirName = "assets",
        ProcessRegistryPath = "registry.json",
        MaxVolumes = 1
    };

    private sealed class FakeHostLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _stopping = new();

        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => _stopping.Token;
        public CancellationToken ApplicationStopped => CancellationToken.None;
        public bool StopCalled { get; private set; }

        public void StopApplication()
        {
            StopCalled = true;
            _stopping.Cancel();
        }
    }
}
