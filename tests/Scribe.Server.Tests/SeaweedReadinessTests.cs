using System.Net;

namespace Scribe.Server.Tests;

public sealed class SeaweedReadinessTests
{
    private static SeaweedFSOptions Options() => new()
    {
        Host = "localhost",
        FilerPort = 8888,
        WeedExecutableName = "weed",
        WeedWorkingDirName = "seaweed",
        DataDirName = "data",
        AssetsDirName = "assets",
        ProcessRegistryPath = "process-registry.json"
    };

    [Fact]
    public void ResolveProbeHost_MapsLocalhostToIpv4()
    {
        Assert.Equal("127.0.0.1", SeaweedReadiness.ResolveProbeHost("localhost"));
        Assert.Equal("127.0.0.1", SeaweedReadiness.ResolveProbeHost("::1"));
        Assert.Equal("127.0.0.1", SeaweedReadiness.ResolveProbeHost(" "));
        Assert.Equal("filer.local", SeaweedReadiness.ResolveProbeHost("filer.local"));
    }

    [Fact]
    public async Task EnsureFilerReadyAsync_CachesAfterMark()
    {
        var (http, _) = TestHttp.Create();
        using var readiness = new SeaweedReadiness(Options(), http);
        readiness.MarkFilerReady();

        Assert.True(await readiness.EnsureFilerReadyAsync(CancellationToken.None));
        Assert.True(readiness.IsFilerReady);
    }

    [Fact]
    public async Task EnsureFilerReadyAsync_HealthzSuccess_MarksReady()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK);
        using var readiness = new SeaweedReadiness(Options(), http);

        Assert.True(await readiness.EnsureFilerReadyAsync(CancellationToken.None));
        Assert.True(readiness.IsFilerReady);
        Assert.Contains("/healthz", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task EnsureFilerReadyAsync_FallsBackToReadyzThenRoot()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.ServiceUnavailable); // healthz
        handler.Enqueue(HttpStatusCode.ServiceUnavailable); // readyz
        handler.Enqueue(HttpStatusCode.NotFound); // root accepted
        using var readiness = new SeaweedReadiness(Options(), http);

        Assert.True(await readiness.EnsureFilerReadyAsync(CancellationToken.None));
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task EnsureFilerReadyAsync_AllFail_ReturnsFalse()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(_ => throw new HttpRequestException("down"));
        handler.Enqueue(_ => throw new HttpRequestException("down"));
        handler.Enqueue(_ => throw new HttpRequestException("down"));
        using var readiness = new SeaweedReadiness(Options(), http);

        Assert.False(await readiness.EnsureFilerReadyAsync(CancellationToken.None));
        Assert.False(readiness.IsFilerReady);
    }
}
