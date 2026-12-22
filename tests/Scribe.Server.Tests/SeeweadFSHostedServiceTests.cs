using System.Diagnostics;
using System.Net;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Scribe.Server.Tests;

public sealed class SeeweadFSHostedServiceTests
{
    private static SeaweedFSOptions Options(string root) => new()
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

    private static void EnqueueOk(QueueHttpHandler handler, int count)
    {
        for (var i = 0; i < count; i++)
        {
            handler.Enqueue(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Startup_WhenAlreadyHealthy_MarksFilerReady()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-weed-svc-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var (svcHttp, svcHandler) = TestHttp.Create();
            // IsMasterRunning(noRetry): healthz, readyz, cluster/status, cluster/healthz
            for (var i = 0; i < 4; i++)
            {
                svcHandler.Enqueue(HttpStatusCode.OK);
            }

            // IsVolumeRunning healthz + IsFilerRunning healthz/readyz
            svcHandler.Enqueue(HttpStatusCode.OK);
            svcHandler.Enqueue(HttpStatusCode.OK);
            svcHandler.Enqueue(HttpStatusCode.OK);

            using var readiness = new SeaweedReadiness(Options(root));
            var service = new SeeweadFSHostedService(
                NullLogger<SeeweadFSHostedService>.Instance,
                Options(root),
                readiness,
                new FakeLifetime(),
                svcHttp);

            await service.RunStartupCoreForTestsAsync(CancellationToken.None);
            Assert.True(readiness.IsFilerReady);
            await service.StopAsync(CancellationToken.None);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public async Task Startup_MissingWeedExe_WhenMasterDown_StopsHostWithoutReady()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-weed-miss-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var (http, handler) = TestHttp.Create();
            handler.Enqueue(_ => throw new HttpRequestException("down"));

            using var readiness = new SeaweedReadiness(Options(root));
            var lifetime = new FakeLifetime();
            var service = new SeeweadFSHostedService(
                NullLogger<SeeweadFSHostedService>.Instance,
                Options(root),
                readiness,
                lifetime,
                http);

            // Exceptions are caught inside StartSeaweedCoreAsync; host stop is requested.
            await service.RunStartupCoreForTestsAsync(CancellationToken.None);
            Assert.False(readiness.IsFilerReady);
            Assert.True(lifetime.StoppingRequested);
            await service.StopAsync(CancellationToken.None);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public async Task StartAsync_ReturnsImmediately()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-weed-start-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var (http, handler) = TestHttp.Create();
            handler.Enqueue(_ => throw new HttpRequestException("down"));
            using var readiness = new SeaweedReadiness(Options(root));
            var service = new SeeweadFSHostedService(
                NullLogger<SeeweadFSHostedService>.Instance,
                Options(root),
                readiness,
                new FakeLifetime(),
                http);

            await service.StartAsync(CancellationToken.None);
            await Task.Delay(50);
            await service.StopAsync(CancellationToken.None);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public async Task Startup_ProcessStart_HealthyPath_MarksReadyAndWritesRegistry()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-weed-proc-{Guid.NewGuid():N}");
        var weedDir = Path.Combine(root, "seaweed");
        Directory.CreateDirectory(weedDir);
        File.WriteAllText(Path.Combine(weedDir, "weed"), "fake-weed");
        var settingsBytes = Encoding.UTF8.GetBytes("""{"test":true}""");
        File.WriteAllBytes(Path.Combine(root, "appsettings.json"), settingsBytes);

        var (http, handler) = TestHttp.Create();
        // Initial master probe (noRetry) — down so we start a process.
        handler.Enqueue(_ => throw new HttpRequestException("down"));
        // After start: master (4), volume (1), filer (2)
        EnqueueOk(handler, 4 + 1 + 2);
        // E2E: mkdir, upload, read, delete file, delete dir
        handler.Enqueue(HttpStatusCode.Created);
        handler.Enqueue(HttpStatusCode.Created);
        handler.EnqueueBytes(HttpStatusCode.OK, settingsBytes, "application/json");
        handler.Enqueue(HttpStatusCode.NoContent);
        handler.Enqueue(HttpStatusCode.NoContent);

        string[]? startedArgs = null;
        Process? fakeWeed = null;
        var prevCwd = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(root);
            using var readiness = new SeaweedReadiness(Options(root));
            var lifetime = new FakeLifetime();
            var service = new SeeweadFSHostedService(
                NullLogger<SeeweadFSHostedService>.Instance,
                Options(root),
                readiness,
                lifetime,
                http,
                processStarter: args =>
                {
                    startedArgs = args;
                    fakeWeed = Process.Start(new ProcessStartInfo
                    {
                        FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sleep",
                        Arguments = OperatingSystem.IsWindows() ? "/c ping -n 30 127.0.0.1 >nul" : "30",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    })!;
                    return fakeWeed;
                });

            await service.RunStartupCoreForTestsAsync(CancellationToken.None);

            Assert.False(lifetime.StoppingRequested,
                $"Host stopped early; requests={handler.Requests.Count}, starterCalled={startedArgs is not null}");
            Assert.NotNull(startedArgs);
            Assert.Equal(
                SeaweedRaftLoopbackMigration.BuildWeedStartArguments(Path.Combine(root, "seaweed", "data")),
                startedArgs);
            Assert.Contains("-ip=127.0.0.1", startedArgs!);
            Assert.Contains("-master.peers=none", startedArgs!);
            Assert.True(readiness.IsFilerReady);
            var registry = Path.Combine(root, "seaweed", "process-registry.json");
            Assert.True(File.Exists(registry), $"missing registry at {registry}");
            Assert.Contains("seaweedId", File.ReadAllText(registry));

            await service.StopAsync(CancellationToken.None);
        }
        finally
        {
            try { Directory.SetCurrentDirectory(prevCwd); } catch { /* ignore */ }
            try
            {
                if (fakeWeed is { HasExited: false })
                {
                    fakeWeed.Kill(entireProcessTree: true);
                }

                fakeWeed?.Dispose();
            }
            catch { /* ignore */ }

            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public async Task Startup_ProcessStart_ResetsLanRaftMembershipBeforeLaunch()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-weed-raft-{Guid.NewGuid():N}");
        var weedDir = Path.Combine(root, "seaweed");
        var dataDir = Path.Combine(weedDir, "data");
        var metaDir = Path.Combine(dataDir, "m9333");
        Directory.CreateDirectory(weedDir);
        Directory.CreateDirectory(metaDir);
        File.WriteAllText(Path.Combine(weedDir, "weed"), "fake-weed");
        File.WriteAllText(Path.Combine(metaDir, "logs.dat"), "voter 192.168.0.100:9333");
        File.WriteAllText(Path.Combine(metaDir, "stable.dat"), "vote");
        File.WriteAllText(Path.Combine(metaDir, "max_volume_id"), "8");
        File.WriteAllBytes(Path.Combine(dataDir, "1.dat"), [1, 2, 3]);
        Directory.CreateDirectory(Path.Combine(dataDir, "filerldb2"));
        File.WriteAllText(Path.Combine(dataDir, "filerldb2", "CURRENT"), "filer");
        var settingsBytes = Encoding.UTF8.GetBytes("""{"test":true}""");
        File.WriteAllBytes(Path.Combine(root, "appsettings.json"), settingsBytes);

        var (http, handler) = TestHttp.Create();
        handler.Enqueue(_ => throw new HttpRequestException("down"));
        EnqueueOk(handler, 4 + 1 + 2);
        handler.Enqueue(HttpStatusCode.Created);
        handler.Enqueue(HttpStatusCode.Created);
        handler.EnqueueBytes(HttpStatusCode.OK, settingsBytes, "application/json");
        handler.Enqueue(HttpStatusCode.NoContent);
        handler.Enqueue(HttpStatusCode.NoContent);

        string[]? startedArgs = null;
        Process? fakeWeed = null;
        var prevCwd = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(root);
            using var readiness = new SeaweedReadiness(Options(root));
            var lifetime = new FakeLifetime();
            var service = new SeeweadFSHostedService(
                NullLogger<SeeweadFSHostedService>.Instance,
                Options(root),
                readiness,
                lifetime,
                http,
                processStarter: args =>
                {
                    startedArgs = args;
                    fakeWeed = Process.Start(new ProcessStartInfo
                    {
                        FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sleep",
                        Arguments = OperatingSystem.IsWindows() ? "/c ping -n 30 127.0.0.1 >nul" : "30",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    })!;
                    return fakeWeed;
                });

            await service.RunStartupCoreForTestsAsync(CancellationToken.None);

            Assert.False(lifetime.StoppingRequested);
            Assert.NotNull(startedArgs);
            Assert.Contains("-ip=127.0.0.1", startedArgs!);
            Assert.False(File.Exists(Path.Combine(metaDir, "logs.dat")));
            Assert.False(File.Exists(Path.Combine(metaDir, "stable.dat")));
            Assert.Equal("8", File.ReadAllText(Path.Combine(metaDir, "max_volume_id")));
            Assert.True(File.Exists(Path.Combine(dataDir, "1.dat")));
            Assert.True(File.Exists(Path.Combine(dataDir, "filerldb2", "CURRENT")));
            Assert.True(readiness.IsFilerReady);

            await service.StopAsync(CancellationToken.None);
        }
        finally
        {
            try { Directory.SetCurrentDirectory(prevCwd); } catch { /* ignore */ }
            try
            {
                if (fakeWeed is { HasExited: false })
                {
                    fakeWeed.Kill(entireProcessTree: true);
                }

                fakeWeed?.Dispose();
            }
            catch { /* ignore */ }

            try { Directory.Delete(root, recursive: true); } catch { /* ignore */ }
        }
    }

    private sealed class FakeLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _started = new();
        private readonly CancellationTokenSource _stopping = new();
        private readonly CancellationTokenSource _stopped = new();

        public CancellationToken ApplicationStarted => _started.Token;
        public CancellationToken ApplicationStopping => _stopping.Token;
        public CancellationToken ApplicationStopped => _stopped.Token;
        public bool StoppingRequested { get; private set; }

        public void StopApplication()
        {
            StoppingRequested = true;
            _stopping.Cancel();
        }
    }
}
