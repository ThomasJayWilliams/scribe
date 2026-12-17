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
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// Batch 12: pure helpers + leftover error paths toward ~84%.
/// </summary>
public sealed class Batch12CoverageTests : IDisposable
{
    private const string ApiPrompt = """{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"}}}""";
    private const string LoadPrompt = """{"1":{"class_type":"LoadImage","inputs":{"image":"x.png"}}}""";
    private const string UiWorkflow = """{"nodes":[{"id":1,"type":"CheckpointLoaderSimple"}],"links":[]}""";

    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly TagCommands _tags;
    private readonly WorkflowCommands _workflows;
    private readonly IDisposable _exifLifetime;
    private readonly ExiftoolWrapper _exif;
    private readonly HttpClient _seaweedHttp;
    private readonly QueueHttpHandler _seaweedHandler;
    private readonly SeaweedFSClient _seaweed;
    private readonly AssetQueries _assetQueries;

    public Batch12CoverageTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-b12-{Guid.NewGuid():N}.db");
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
        _workflows = new WorkflowCommands(
            _options, _tags,
            new Lazy<ExiftoolWrapper>(() => _exif),
            new Lazy<SeaweedFSClient>(() => _seaweed),
            new Lazy<AssetQueries>(() => _assetQueries));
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

    // ---- PipelineHandoff ----

    [Fact]
    public void PipelineHandoff_SerializeNormalizeValidateResolve()
    {
        Assert.Null(PipelineHandoff.Serialize(null));
        Assert.Null(PipelineHandoff.Serialize([]));
        Assert.Empty(PipelineHandoff.Deserialize(null));
        Assert.Empty(PipelineHandoff.Deserialize("  "));
        Assert.Throws<ServerException>(() => PipelineHandoff.Deserialize("{not-json"));

        Assert.Throws<ServerException>(() => PipelineHandoff.Normalize(
        [
            new PipelineHandoffPin
            {
                From = new() { NodeId = " ", Slot = 0 },
                To = new() { NodeId = "1", Slot = 0 }
            }
        ]));
        Assert.Throws<ServerException>(() => PipelineHandoff.Normalize(
        [
            new PipelineHandoffPin
            {
                From = new() { NodeId = "1", Slot = -1 },
                To = new() { NodeId = "2", Slot = 0 }
            }
        ]));

        var pins = PipelineHandoff.Normalize(
        [
            null!,
            new PipelineHandoffPin
            {
                From = new() { NodeId = " 1 ", Slot = 0 },
                To = new() { NodeId = " 1 ", Slot = 0 }
            }
        ]);
        Assert.Single(pins);
        var json = PipelineHandoff.Serialize(pins);
        Assert.Contains("nodeId", json);
        Assert.Single(PipelineHandoff.Deserialize(json));

        var prev = JE(ApiPrompt);
        var curr = JE(LoadPrompt);
        PipelineHandoff.ValidateAgainstPrompts([], prev, curr, 1); // no-op
        PipelineHandoff.ValidateAgainstPrompts(pins, prev, curr, 1);

        Assert.Throws<ServerException>(() =>
            PipelineHandoff.ValidateAgainstPrompts(pins, JE("[]"), curr, 2));
        Assert.Throws<ServerException>(() =>
            PipelineHandoff.ValidateAgainstPrompts(
                pins, JE("""{"9":{"class_type":"X","inputs":{}}}"""), curr, 2));
        Assert.Throws<ServerException>(() =>
            PipelineHandoff.ValidateAgainstPrompts(
                pins, prev, JE("""{"9":{"class_type":"X","inputs":{}}}"""), 2));

        // incompatible receiver (no LoadImage / no image-like input)
        var badRecv = JE("""{"2":{"class_type":"SomethingElse","inputs":{"seed":1}}}""");
        Assert.Throws<ServerException>(() =>
            PipelineHandoff.ValidateAgainstPrompts(
            [
                new PipelineHandoffPin
                {
                    From = new() { NodeId = "1", Slot = 0 },
                    To = new() { NodeId = "2", Slot = 0 }
                }
            ],
            prev,
            badRecv,
            3));

        var loadNode = JE("""{"class_type":"LoadImage","inputs":{"image":"a.png","other":"x"}}""");
        Assert.Equal("image", PipelineHandoff.ResolveInputName(loadNode, 0));
        Assert.Equal("other", PipelineHandoff.ResolveInputName(loadNode, 1));
        Assert.Throws<ServerException>(() =>
            PipelineHandoff.ResolveInputName(JE("""{"class_type":"X"}"""), 0));
        Assert.Throws<ServerException>(() =>
            PipelineHandoff.ResolveInputName(JE("""{"class_type":"X","inputs":{}}"""), 0));

        Assert.True(PipelineHandoff.IsCompatibleReceiver(
            JE("""{"class_type":"core/ASSET","inputs":{"x":1}}"""), 0));
        Assert.True(PipelineHandoff.IsCompatibleReceiver(
            JE("""{"class_type":"CustomLoadImageThing","inputs":{"x":1}}"""), 0));
        Assert.True(PipelineHandoff.IsCompatibleReceiver(
            JE("""{"class_type":"Other","inputs":{"file":"a"}}"""), 0));
        Assert.False(PipelineHandoff.IsCompatibleReceiver(JE("null"), 0));
        Assert.False(PipelineHandoff.IsCompatibleReceiver(
            JE("""{"class_type":"Other"}"""), 0));
        Assert.False(PipelineHandoff.IsCompatibleReceiver(
            JE("""{"class_type":"Other","inputs":{}}"""), 0));
        Assert.False(PipelineHandoff.IsCompatibleReceiver(
            JE("""{"class_type":"Other","inputs":{"seed":1}}"""), 0));
    }

    // ---- WorkflowJson leftover errors ----

    [Fact]
    public void WorkflowJson_ErrorBranches()
    {
        Assert.Throws<ServerException>(() => WorkflowJson.ParseIntake("[]"));
        Assert.Throws<ServerException>(() => WorkflowJson.ParseIntake("{not json"));
        Assert.Throws<ServerException>(() =>
            WorkflowJson.ParseIntake("""{"Prompt":{"1":{"no_class":true}}}"""));
        Assert.Throws<ServerException>(() =>
            WorkflowJson.ParseIntake("""{"Prompt":{"1":{"class_type":"X","inputs":{}}},"Workflow":{"nodes":1,"links":[]}}"""));
        Assert.Throws<ServerException>(() =>
            WorkflowJson.ParseIntake("""{"Prompt":null,"Workflow":null}"""));
        Assert.Throws<ServerException>(() =>
            WorkflowJson.ParseIntake("""{"Prompt":"not-json"}"""));
        Assert.Throws<ServerException>(() =>
            WorkflowJson.ParseIntake("""{"Prompt":42}"""));
        Assert.Throws<ServerException>(() =>
            WorkflowJson.ParseIntake("""{"Prompt":""}"""));

        Assert.False(WorkflowJson.IsUiWorkflow(JE("[]")));
        Assert.False(WorkflowJson.IsApiPrompt(JE("[]")));
        Assert.False(WorkflowJson.IsApiPrompt(JE("""{"1":{"class_type":1}}""")));
        Assert.False(WorkflowJson.IsApiPrompt(JE("""{"1":{"inputs":{}}}""")));

        // string-wrapped empty → null part + other null → envelope empty
        Assert.Throws<ServerException>(() =>
            WorkflowJson.ParseIntake("""{"Workflow":"   "}"""));
    }

    // ---- ScribeUserData migrate ----

    [Fact]
    public void ScribeUserData_MigrateFileAndDirectory()
    {
        var local = Path.Combine(Path.GetTempPath(), $"scribe-ud-{Guid.NewGuid():N}");
        var content = Path.Combine(Path.GetTempPath(), $"scribe-ud-c-{Guid.NewGuid():N}");
        var prev = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        try
        {
            Environment.SetEnvironmentVariable("LOCALAPPDATA", local);
            Directory.CreateDirectory(Path.Combine(content, "seaweed", "data", "vol"));
            File.WriteAllText(Path.Combine(content, "seaweed", "data", "vol", "f.bin"), "d");
            File.WriteAllText(Path.Combine(content, DataConstants.DBName), "db");
            File.WriteAllText(Path.Combine(content, "seaweed", "process-registry.json"), "{}");

            var paths = ScribeUserData.EnsureLayoutAndMigrate(content, NullLogger.Instance);
            Assert.True(File.Exists(paths.DatabasePath));
            Assert.True(Directory.Exists(paths.SeaweedDataDirectory));
            Assert.True(File.Exists(paths.SeaweedProcessRegistryPath));
            Assert.Equal(ScribeUserData.ResolveRoot(), paths.Root);
            Assert.Contains(ScribeUserData.FolderName, ScribeUserData.ResolveDatabasePath());

            // second call: destination exists → no-op migrate
            _ = ScribeUserData.EnsureLayoutAndMigrate(content, NullLogger.Instance);

            // empty destination dir replace path
            var local2 = Path.Combine(Path.GetTempPath(), $"scribe-ud2-{Guid.NewGuid():N}");
            Environment.SetEnvironmentVariable("LOCALAPPDATA", local2);
            var content2 = Path.Combine(Path.GetTempPath(), $"scribe-ud-c2-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path.Combine(content2, "seaweed", "data", "x"));
            File.WriteAllText(Path.Combine(content2, "seaweed", "data", "x", "a"), "1");
            // pre-create empty dest
            Directory.CreateDirectory(Path.Combine(local2, ScribeUserData.FolderName, "seaweed", "data"));
            var paths2 = ScribeUserData.EnsureLayoutAndMigrate(content2, NullLogger.Instance);
            Assert.True(Directory.EnumerateFileSystemEntries(paths2.SeaweedDataDirectory).Any());
        }
        finally
        {
            Environment.SetEnvironmentVariable("LOCALAPPDATA", prev);
            try { Directory.Delete(local, recursive: true); } catch { /* ignore */ }
            try { Directory.Delete(content, recursive: true); } catch { /* ignore */ }
        }
    }

    // ---- Workflow SaveFromAsset error branches via custom exif ----

    [Fact]
    public async Task Workflow_SaveFromAsset_ExifAndPromptErrors()
    {
        var assetId = await InsertAssetAsync("e.png", "hash-b12-e");

        // exif exit 1 → InvalidOperationException → ServerException
        var root = Path.Combine(Path.GetTempPath(), $"scribe-exif-b12-{Guid.NewGuid():N}");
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
        var workflows = new WorkflowCommands(
            _options, _tags,
            new Lazy<ExiftoolWrapper>(() => badExif),
            new Lazy<SeaweedFSClient>(() => _seaweed),
            new Lazy<AssetQueries>(() => _assetQueries));

        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3], "image/png");
        try
        {
            await Assert.ThrowsAsync<ServerException>(
                () => workflows.SaveFromAssetAsync(assetId, null, CancellationToken.None));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }

        // empty prompt from good exif that returns no Prompt
        var root2 = Path.Combine(Path.GetTempPath(), $"scribe-exif-b12b-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root2, "tools"));
        await File.WriteAllTextAsync(Path.Combine(root2, "tools", "fake-exiftool.py"), """
            #!/usr/bin/env python3
            import json, sys
            print(json.dumps([{"SourceFile":"-"}]))
            """);
        await File.WriteAllTextAsync(Path.Combine(root2, "tools", FakeExiftoolLauncher.FileName),
            FakeExiftoolLauncher.Script);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Path.Combine(root2, "tools", FakeExiftoolLauncher.FileName),
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }

        var emptyExif = new ExiftoolWrapper(
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Exiftool:ExecutableRelativePath"] = "tools/" + FakeExiftoolLauncher.FileName
            }).Build(),
            new FakeEnv { ContentRootPath = root2 });
        var wf2 = new WorkflowCommands(
            _options, _tags,
            new Lazy<ExiftoolWrapper>(() => emptyExif),
            new Lazy<SeaweedFSClient>(() => _seaweed),
            new Lazy<AssetQueries>(() => _assetQueries));
        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3], "image/png");
        try
        {
            await Assert.ThrowsAsync<ServerException>(
                () => wf2.SaveFromAssetAsync(assetId, null, CancellationToken.None));
        }
        finally
        {
            try { Directory.Delete(root2, recursive: true); } catch { /* ignore */ }
        }

        // UI-format prompt rejected
        var root3 = Path.Combine(Path.GetTempPath(), $"scribe-exif-b12c-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root3, "tools"));
        await File.WriteAllTextAsync(Path.Combine(root3, "tools", "fake-exiftool.py"), """
            #!/usr/bin/env python3
            import json, sys
            args=sys.argv[1:]
            tag='Prompt' if any(a.endswith('Prompt') for a in args) else 'Workflow'
            if tag=='Prompt':
                print(json.dumps([{"SourceFile":"-","Prompt":"{\"nodes\":[],\"links\":[]}"}]))
            else:
                print(json.dumps([{"SourceFile":"-","Workflow":"{\"nodes\":[],\"links\":[]}"}]))
            """);
        await File.WriteAllTextAsync(Path.Combine(root3, "tools", FakeExiftoolLauncher.FileName),
            FakeExiftoolLauncher.Script);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Path.Combine(root3, "tools", FakeExiftoolLauncher.FileName),
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }

        var uiExif = new ExiftoolWrapper(
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Exiftool:ExecutableRelativePath"] = "tools/" + FakeExiftoolLauncher.FileName
            }).Build(),
            new FakeEnv { ContentRootPath = root3 });
        var wf3 = new WorkflowCommands(
            _options, _tags,
            new Lazy<ExiftoolWrapper>(() => uiExif),
            new Lazy<SeaweedFSClient>(() => _seaweed),
            new Lazy<AssetQueries>(() => _assetQueries));
        _seaweedHandler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3], "image/png");
        try
        {
            await Assert.ThrowsAsync<ServerException>(
                () => wf3.SaveFromAssetAsync(assetId, null, CancellationToken.None));
        }
        finally
        {
            try { Directory.Delete(root3, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public async Task Exif_WriteComfyTags_EmptyAndNoop_AndFail()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _exif.WriteComfyTagsAsync([], "image/png", "{}", null, CancellationToken.None));
        var noop = await _exif.WriteComfyTagsAsync([1, 2, 3], "image/png", null, null, CancellationToken.None);
        Assert.Equal([1, 2, 3], noop);

        var root = Path.Combine(Path.GetTempPath(), $"scribe-exif-w-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "tools"));
        await File.WriteAllTextAsync(Path.Combine(root, "tools", "fake-exiftool.py"),
            "#!/usr/bin/env python3\nimport sys\nsys.exit(2)\n");
        await File.WriteAllTextAsync(Path.Combine(root, "tools", FakeExiftoolLauncher.FileName),
            FakeExiftoolLauncher.Script);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Path.Combine(root, "tools", FakeExiftoolLauncher.FileName),
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }

        var bad = new ExiftoolWrapper(
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Exiftool:ExecutableRelativePath"] = "tools/" + FakeExiftoolLauncher.FileName
            }).Build(),
            new FakeEnv { ContentRootPath = root });
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => bad.WriteComfyTagsAsync([1, 2, 3], "image/png", "{}", null, CancellationToken.None));
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => bad.StripAllAsync([1, 2, 3], "image/png", CancellationToken.None));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public async Task Seaweed_E2E_StatusCodeFails()
    {
        // mkdir returns OK instead of Created → e2e fail without throw
        await RunWeedStatusFailAsync(handler =>
        {
            handler.Enqueue(HttpStatusCode.OK); // mkdir not Created
        });

        await RunWeedStatusFailAsync(handler =>
        {
            handler.Enqueue(HttpStatusCode.Created);
            handler.Enqueue(HttpStatusCode.OK); // upload not Created
        });

        await RunWeedStatusFailAsync(handler =>
        {
            handler.Enqueue(HttpStatusCode.Created);
            handler.Enqueue(HttpStatusCode.Created);
            handler.Enqueue(HttpStatusCode.NoContent); // read not OK
        });

        await RunWeedStatusFailAsync(handler =>
        {
            handler.Enqueue(HttpStatusCode.Created);
            handler.Enqueue(HttpStatusCode.Created);
            handler.EnqueueBytes(HttpStatusCode.OK, "ab"u8.ToArray()); // length mismatch vs abc
        });

        await RunWeedStatusFailAsync(handler =>
        {
            handler.Enqueue(HttpStatusCode.Created);
            handler.Enqueue(HttpStatusCode.Created);
            handler.EnqueueBytes(HttpStatusCode.OK, "abc"u8.ToArray());
            handler.Enqueue(HttpStatusCode.OK); // delete not NoContent
        });

        await RunWeedStatusFailAsync(handler =>
        {
            handler.Enqueue(HttpStatusCode.Created);
            handler.Enqueue(HttpStatusCode.Created);
            handler.EnqueueBytes(HttpStatusCode.OK, "abc"u8.ToArray());
            handler.Enqueue(HttpStatusCode.NoContent);
            handler.Enqueue(HttpStatusCode.OK); // dir delete not NoContent
        });
    }

    private static async Task RunWeedStatusFailAsync(Action<QueueHttpHandler> afterHealth)
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-weed-b12-{Guid.NewGuid():N}");
        var weedDir = Path.Combine(root, "seaweed");
        Directory.CreateDirectory(weedDir);
        File.WriteAllText(Path.Combine(weedDir, "weed"), "fake");
        File.WriteAllBytes(Path.Combine(root, "appsettings.json"), "abc"u8.ToArray());
        var prev = Directory.GetCurrentDirectory();
        System.Diagnostics.Process? fake = null;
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

            using var readiness = new SeaweedReadiness(new SeaweedFSOptions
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
            });
            var lifetime = new WeedLifetime();
            var service = new SeeweadFSHostedService(
                NullLogger<SeeweadFSHostedService>.Instance,
                new SeaweedFSOptions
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
                },
                readiness,
                lifetime,
                http,
                processStarter: _ =>
                {
                    fake = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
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
