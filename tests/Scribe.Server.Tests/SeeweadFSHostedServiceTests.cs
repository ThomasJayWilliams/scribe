using System.Net;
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
