using System.Net;
using Microsoft.Extensions.Logging.Abstractions;

namespace Scribe.Server.Tests;

public sealed class CivitAiClientTests
{
    [Fact]
    public async Task GetModelAsync_ParsesModelAndVersions()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """
            {
              "id": 42,
              "name": "Demo",
              "modelVersions": [
                { "id": 7, "name": "v1", "files": [] },
                { "id": 8, "name": "v2", "files": [] }
              ]
            }
            """);
        var client = new CivitAiClient(http, NullLogger<CivitAiClient>.Instance);

        var fetch = await client.GetModelAsync(42, CivitAiClient.PublicApiBase, "key", CancellationToken.None);
        Assert.Equal(42, fetch.Model.Id);
        Assert.Equal("Demo", fetch.Model.Name);
        Assert.Equal(2, fetch.VersionPayloads.Count);
        Assert.True(fetch.VersionPayloads.ContainsKey(7));
    }

    [Fact]
    public async Task GetModelAsync_NotFound_Throws()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.NotFound);
        var client = new CivitAiClient(http, NullLogger<CivitAiClient>.Instance);

        var ex = await Assert.ThrowsAsync<ServerException>(
            () => client.GetModelAsync(1, CivitAiClient.PublicApiBase, null, CancellationToken.None));
        Assert.Equal(ErrorCode.CivitAiModelNotFound, ex.Code);
    }

    [Fact]
    public async Task GetModelAsync_HttpError_Throws()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.BadGateway, "nope");
        var client = new CivitAiClient(http, NullLogger<CivitAiClient>.Instance);

        var ex = await Assert.ThrowsAsync<ServerException>(
            () => client.GetModelAsync(1, CivitAiClient.RedApiBase, "k", CancellationToken.None));
        Assert.Equal(ErrorCode.CivitAiFetchFailed, ex.Code);
    }

    [Fact]
    public async Task GetModelVersionAsync_Ok()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """{"id":9,"name":"ver"}""");
        var client = new CivitAiClient(http, NullLogger<CivitAiClient>.Instance);

        var version = await client.GetModelVersionAsync(9, CivitAiClient.PublicApiBase, null, CancellationToken.None);
        Assert.Equal(9, version.Id);
        Assert.Equal("ver", version.Name);
    }

    [Fact]
    public async Task GetModelVersionAsync_NotFound()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.NotFound);
        var client = new CivitAiClient(http, NullLogger<CivitAiClient>.Instance);

        var ex = await Assert.ThrowsAsync<ServerException>(
            () => client.GetModelVersionAsync(9, CivitAiClient.PublicApiBase, null, CancellationToken.None));
        Assert.Equal(ErrorCode.CivitAiModelNotFound, ex.Code);
    }

    [Fact]
    public async Task TryDownloadImageAsync_InvalidUrl_ReturnsNull()
    {
        var (http, _) = TestHttp.Create();
        var client = new CivitAiClient(http, NullLogger<CivitAiClient>.Instance);
        Assert.Null(await client.TryDownloadImageAsync("not-a-url", null, CancellationToken.None));
        Assert.Null(await client.TryDownloadImageAsync("ftp://x/y", null, CancellationToken.None));
    }

    [Fact]
    public async Task TryDownloadImageAsync_Ok_ReturnsStream()
    {
        var (http, handler) = TestHttp.Create();
        handler.EnqueueBytes(HttpStatusCode.OK, [1, 2, 3, 4], "image/png");
        var client = new CivitAiClient(http, NullLogger<CivitAiClient>.Instance);

        await using var stream = await client.TryDownloadImageAsync(
            "https://cdn.example/a.png",
            null,
            CancellationToken.None);
        Assert.NotNull(stream);
        Assert.Equal(4, stream!.Length);
    }

    [Fact]
    public async Task TryDownloadImageAsync_HttpFailure_ReturnsNull()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Forbidden);
        var client = new CivitAiClient(http, NullLogger<CivitAiClient>.Instance);

        Assert.Null(await client.TryDownloadImageAsync(
            "https://cdn.example/a.png",
            null,
            CancellationToken.None));
    }
}
