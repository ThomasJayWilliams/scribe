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
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// Batch 11: close the gap to ~84% — Comfy bindings, Seaweed e2e, logger, Exif edges.
/// </summary>
public sealed class Batch11CoverageTests : IDisposable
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

    public Batch11CoverageTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-b11-{Guid.NewGuid():N}.db");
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
        using (var image = new Image<Rgba32>(8, 8))
        {
            await image.SaveAsPngAsync(ms);
        }

        return ms.ToArray();
    }

    [Fact]
    public async Task Comfy_StartRun_BindingNodeWithoutInputs_Throws()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertAssetAsync("b.png", "hash-b11-b");
        var (http, _) = TestHttp.Create();
        var service = CreateComfy(http);
        await Assert.ThrowsAsync<ServerException>(
            () => service.StartRunAsync(
                assetId,
                new ComfyCloudStartJobRequest
                {
                    Workflow = JE("""{"1":{"class_type":"LoadImage"}}"""),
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
                CancellationToken.None));
    }

    [Fact]
    public async Task Comfy_StartRunFromWorkflow_WithTagsAndProject()
    {
        await SetLocalBaseAsync();
        var wf = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b11-run-wf", Prompt = JE(LoadPrompt) },
            CancellationToken.None);
        var project = await _projects.CreateAsync(
            new ProjectCreateRequest { Name = "b11-run-proj" }, CancellationToken.None);
        await _projects.LinkWorkflowAsync(
            project.Id,
            new ProjectLinkWorkflowRequest { WorkflowId = wf.Id },
            CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Created, """{"id":"cloud-b11-wf","status":"queued"}""");
        var service = CreateComfy(http);
        var job = await service.StartRunFromWorkflowAsync(
            wf.Id,
            new ComfyCloudStartJobRequest
            {
                Tags = ["a", "b", "a"],
                Comment = " hi ",
                IsNsfw = true,
                ProjectId = project.Id
            },
            CancellationToken.None);
        Assert.Equal("cloud-b11-wf", job.CloudJobId);
        var jobs = await _jobQueries.ListRecentAsync(10, CancellationToken.None, project.Id);
        Assert.Contains(jobs, j => j.Id == job.Id);
    }

    [Fact]
    public async Task Comfy_StartPipeline_AndGetCreditsEmptyBalance()
    {
        await SetLocalBaseAsync();
        var wf = await _workflows.CreateAsync(
            new WorkflowCreateRequest { Name = "b11-pipe-wf", Prompt = JE(ApiPrompt) },
            CancellationToken.None);
        var pipe = await _pipelines.CreateAsync(
            new PipelineCreateRequest
            {
                Name = "b11-pipe",
                Stages = [new PipelineStageWriteModel { WorkflowId = wf.Id }]
            },
            CancellationToken.None);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Created, """{"id":"cloud-b11-p0","status":"pending"}""");
        var run = await CreateComfy(http).StartPipelineRunAsync(
            pipe.Id,
            new PipelineStartRunRequest { PauseAfterEachStage = true },
            CancellationToken.None);
        Assert.NotNull(run.CurrentJob);

        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudBaseUrl, "https://cloud.comfy.org/", CancellationToken.None);
        await _settingsCommands.SetAsync(
            AppSetting_ComfyCloudApiKey, "comfyui-abcdefghijklmnopqrstuvwxyz", CancellationToken.None);
        var (http2, handler2) = TestHttp.Create();
        // empty object → null parse → usage summary without balance → ServerException → Available=false
        handler2.Enqueue(HttpStatusCode.OK, "{}");
        handler2.Enqueue(HttpStatusCode.OK, """{"summary":{}}""");
        var bal = await CreateComfy(http2).GetCreditsBalanceAsync(CancellationToken.None);
        Assert.False(bal.Available);
    }

    [Fact]
    public async Task Comfy_GetPrompt_ExifReadFails()
    {
        await SetLocalBaseAsync();
        var assetId = await InsertAssetAsync("fail.png", "hash-b11-fail", hasPrompt: true);
        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3], "image/png");

        var root = Path.Combine(Path.GetTempPath(), $"scribe-exif-fail-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "tools"));
        var py = Path.Combine(root, "tools", "fake-exiftool.py");
        var sh = Path.Combine(root, "tools", FakeExiftoolLauncher.FileName);
        await File.WriteAllTextAsync(py, "#!/usr/bin/env python3\nimport sys\nsys.exit(1)\n");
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
        var badExif = new ExiftoolWrapper(config, new FakeEnv { ContentRootPath = root });
        var (http, _) = TestHttp.Create();
        var service = new ComfyCloudService(
            _settingsCommands, _settingsQueries,
            new ComfyCloudClient(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance),
            new ComfyCloudOptions { BaseUrl = "https://cloud.comfy.org/" },
            _jobCommands, _jobQueries, _assetQueries, _workflowQueries,
            _projects, _pipelines, _pipelineQueries, badExif, _seaweed,
            NullLogger<ComfyCloudService>.Instance);

        try
        {
            await Assert.ThrowsAsync<ServerException>(
                () => service.GetPromptAsync(assetId, CancellationToken.None));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public async Task Seaweed_E2E_UploadFails()
    {
        await RunSeaweedE2EAsync(
            afterHealth: handler =>
            {
                handler.Enqueue(HttpStatusCode.Created); // mkdir
                handler.Enqueue(_ => throw new InvalidOperationException("upload-fail"));
            },
            expectStopping: true);
    }

    [Fact]
    public async Task Seaweed_E2E_ReadMismatch()
    {
        await RunSeaweedE2EAsync(
            afterHealth: handler =>
            {
                handler.Enqueue(HttpStatusCode.Created); // mkdir
                handler.Enqueue(HttpStatusCode.Created); // upload
                handler.EnqueueBytes(HttpStatusCode.OK, "zzz"u8.ToArray()); // mismatch vs abc
            },
            expectStopping: true);
    }

    [Fact]
    public async Task Seaweed_E2E_DeleteFails_AndFullSuccess()
    {
        // delete file fails
        await RunSeaweedE2EAsync(
            afterHealth: handler =>
            {
                handler.Enqueue(HttpStatusCode.Created);
                handler.Enqueue(HttpStatusCode.Created);
                handler.EnqueueBytes(HttpStatusCode.OK, "abc"u8.ToArray());
                handler.Enqueue(_ => throw new InvalidOperationException("delete-fail"));
            },
            expectStopping: true);

        // full success → registry written, host not stopped
        await RunSeaweedE2EAsync(
            afterHealth: handler =>
            {
                handler.Enqueue(HttpStatusCode.Created);
                handler.Enqueue(HttpStatusCode.Created);
                handler.EnqueueBytes(HttpStatusCode.OK, "abc"u8.ToArray());
                handler.Enqueue(HttpStatusCode.NoContent); // delete file
                handler.Enqueue(HttpStatusCode.NoContent); // delete dir
            },
            expectStopping: false);
    }

    [Fact]
    public void SimpleFileLogger_RotatesWhenLarge()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"scribe-log-b11-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "scribe.log");
        try
        {
            File.WriteAllBytes(path, new byte[6 * 1024 * 1024]);
            File.WriteAllBytes(path + ".1", "old1"u8.ToArray());
            File.WriteAllBytes(path + ".2", "old2"u8.ToArray());
            using var provider = new SimpleFileLoggerProvider(path);
            var logger = provider.CreateLogger("rotate");
            logger.Log(LogLevel.Debug, "skip"); // below Information
            logger.LogWarning("rotate-me");
            logger.LogError(new InvalidOperationException("boom"), "err");
            using (logger.BeginScope("scope"))
            {
                logger.LogInformation("scoped");
            }

            Assert.True(File.Exists(path));
            Assert.True(File.Exists(path + ".1"));
            Assert.Contains("rotate-me", File.ReadAllText(path));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public async Task Exif_ReadPrompt_GroupQualifiedTag()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-exif-grp-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "tools"));
        var py = Path.Combine(root, "tools", "fake-exiftool.py");
        var sh = Path.Combine(root, "tools", FakeExiftoolLauncher.FileName);
        await File.WriteAllTextAsync(py, """
            #!/usr/bin/env python3
            import json, sys
            args = sys.argv[1:]
            if "-" in args and "-json" in args:
                print(json.dumps([{"SourceFile":"-","PNG:Prompt":"{\"1\":{\"class_type\":\"X\",\"inputs\":{}}}","PNG:Workflow":"{\"nodes\":[],\"links\":[]}"}]))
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
        var wrapper = new ExiftoolWrapper(config, new FakeEnv { ContentRootPath = root });
        try
        {
            var prompt = await wrapper.ReadPromptAsync([1, 2, 3], CancellationToken.None);
            Assert.Contains("class_type", prompt!);
            var wf = await wrapper.ReadWorkflowAsync([1, 2, 3], CancellationToken.None);
            Assert.Contains("nodes", wf!);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public async Task Workflow_SaveFromAsset_RandomName()
    {
        var assetId = await InsertAssetAsync("s.png", "hash-b11-s");
        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3], "image/png");
        var saved = await _workflows.SaveFromAssetAsync(assetId, null, CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(saved.Name));
        Assert.True(saved.HasPrompt);
    }

    [Fact]
    public async Task Model_UploadImage_AndReplaceOldKeys()
    {
        var model = await _models.CreateAsync(
            new ModelCreateRequest { Name = "b11-img-model" }, CancellationToken.None);
        var version = await _models.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "Other",
                Filename = "b11.safetensors"
            },
            CancellationToken.None);

        var png = await PngBytesAsync();
        // Upload: 2 dir listings + 2 uploads (cached after first)
        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        _seaweedHandler.Enqueue(HttpStatusCode.Created);

        var form = new FormFile(new MemoryStream(png), 0, png.Length, "file", "v.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };
        var uploaded = await _models.UploadVersionImageAsync(
            model.Id, version.Id, form, CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(uploaded.ImageStorageKey));

        // Replace: cache hit → 2 uploads + 2 deletes of old keys
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);
        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);

        var form2 = new FormFile(new MemoryStream(png), 0, png.Length, "file", "v2.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };
        await _models.UploadVersionThumbnailAsync(model.Id, version.Id, form2, CancellationToken.None);

        await Assert.ThrowsAsync<ServerException>(
            () => _models.UploadVersionImageAsync(
                model.Id, version.Id,
                new FormFile(new MemoryStream([1, 2, 3]), 0, 3, "file", "x.bin")
                {
                    Headers = new HeaderDictionary(),
                    ContentType = "application/octet-stream"
                },
                CancellationToken.None));

        await Assert.ThrowsAsync<ServerException>(
            () => _models.SetVersionImageFromStreamAsync(
                model.Id, version.Id, new MemoryStream([1, 2, 3]), CancellationToken.None));
    }

    private async Task RunSeaweedE2EAsync(
        Action<QueueHttpHandler> afterHealth,
        bool expectStopping)
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-weed-b11-{Guid.NewGuid():N}");
        var weedDir = Path.Combine(root, "seaweed");
        Directory.CreateDirectory(weedDir);
        File.WriteAllText(Path.Combine(weedDir, "weed"), "fake");
        File.WriteAllBytes(Path.Combine(root, "appsettings.json"), "abc"u8.ToArray());
        var prev = Directory.GetCurrentDirectory();
        Process? fake = null;
        try
        {
            Directory.SetCurrentDirectory(root);
            var (http, handler) = TestHttp.Create();
            handler.Enqueue(_ => throw new InvalidOperationException("down"));
            for (var i = 0; i < 7; i++)
            {
                handler.Enqueue(HttpStatusCode.OK);
            }

            afterHealth(handler);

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
            Assert.Equal(expectStopping, lifetime.StoppingRequested);
            if (!expectStopping)
            {
                Assert.True(readiness.IsFilerReady);
                Assert.True(File.Exists(Path.Combine(weedDir, "process-registry.json")));
            }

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

    private sealed class FakeEnv : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Scribe.Server.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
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
