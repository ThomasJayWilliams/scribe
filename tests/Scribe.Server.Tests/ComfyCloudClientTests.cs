using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;

namespace Scribe.Server.Tests;

public sealed class ComfyCloudClientTests
{
    private static ComfyCloudClient Create(HttpClient http) =>
        new(http, new ComfyCloudOptions(), NullLogger<ComfyCloudClient>.Instance);

    [Fact]
    public async Task TestConnectionAsync_Cloud_RequiresApiKey()
    {
        var (http, _) = TestHttp.Create();
        var client = Create(http);
        var ex = await Assert.ThrowsAsync<ServerException>(
            () => client.TestConnectionAsync("https://cloud.comfy.org/", null, CancellationToken.None));
        Assert.Equal(ErrorCode.ComfyCloudApiKeyMissing, ex.Code);
    }

    [Fact]
    public async Task TestConnectionAsync_Cloud_Ok()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, "{}");
        var client = Create(http);
        await client.TestConnectionAsync("https://cloud.comfy.org/", "key", CancellationToken.None);
        Assert.Contains("/api/user", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task TestConnectionAsync_LocalHealth_Ok()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, "{}");
        var client = Create(http);
        await client.TestConnectionAsync("http://127.0.0.1:8180/", null, CancellationToken.None);
        Assert.Contains("/api/v2/health", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task TestConnectionAsync_LocalHealth_FailsMapped()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Unauthorized, "nope");
        var client = Create(http);
        await Assert.ThrowsAsync<ServerException>(
            () => client.TestConnectionAsync("http://127.0.0.1:8180/", "k", CancellationToken.None));
    }

    [Fact]
    public async Task SubmitGetCancelJob_RoundTrip()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Created, """{"id":"job-1","status":"pending"}""");
        handler.Enqueue(HttpStatusCode.OK, """{"id":"job-1","status":"running"}""");
        handler.Enqueue(HttpStatusCode.OK, """{"id":"job-1","status":"cancelled"}""");
        var client = Create(http);
        using var workflow = JsonDocument.Parse("""{"1":{"class_type":"X","inputs":{}}}""");

        var created = await client.SubmitJobAsync(
            "http://127.0.0.1:8180/",
            "key",
            workflow.RootElement,
            "idem-1",
            CancellationToken.None);
        Assert.Equal("job-1", created.Id);

        var got = await client.GetJobAsync("http://127.0.0.1:8180/", "key", "job-1", CancellationToken.None);
        Assert.Equal("running", got.Status);

        var cancelled = await client.CancelJobAsync(
            "http://127.0.0.1:8180/",
            "key",
            "job-1",
            CancellationToken.None);
        Assert.Equal("cancelled", cancelled.Status);
    }

    [Fact]
    public async Task SubmitJobAsync_EmptyId_Throws()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Created, """{"id":"","status":"pending"}""");
        var client = Create(http);
        using var workflow = JsonDocument.Parse("{}");

        await Assert.ThrowsAsync<ServerException>(
            () => client.SubmitJobAsync(
                "http://127.0.0.1:8180/",
                null,
                workflow.RootElement,
                null,
                CancellationToken.None));
    }

    [Fact]
    public async Task GetJobWorkflowAsync_Ok()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """{"format":"api","workflow":{"1":{}}}""");
        var client = Create(http);

        var payload = await client.GetJobWorkflowAsync(
            "http://127.0.0.1:8180/",
            "k",
            "job-1",
            CancellationToken.None);
        Assert.Equal("api", payload.Format);
    }

    [Fact]
    public async Task UploadAssetAsync_Empty_Throws()
    {
        var (http, _) = TestHttp.Create();
        var client = Create(http);
        await Assert.ThrowsAsync<ServerException>(
            () => client.UploadAssetAsync(
                "http://127.0.0.1:8180/",
                null,
                [],
                "image/png",
                "a.png",
                CancellationToken.None));
    }

    [Fact]
    public async Task UploadAssetAsync_Created()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Created, """{"id":"asset-1","hash":"abc"}""");
        var client = Create(http);

        var dto = await client.UploadAssetAsync(
            "http://127.0.0.1:8180/",
            "k",
            [1, 2, 3],
            "image/png",
            "a.png",
            CancellationToken.None);
        Assert.Equal("asset-1", dto.Id);
        Assert.Equal(HttpMethod.Post, handler.Requests[0].Method);
    }

    [Fact]
    public async Task GetCreditsBalanceAsync_CloudOk()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """{"credits_remaining":12.5,"currency":"USD"}""");
        var client = Create(http);

        var balance = await client.GetCreditsBalanceAsync(
            "https://cloud.comfy.org/",
            "key",
            CancellationToken.None);
        Assert.NotNull(balance);
        Assert.Equal(12.5, balance!.CreditsRemaining);
    }

    [Fact]
    public async Task GetCreditsBalanceAsync_Local_ReturnsNull()
    {
        var (http, _) = TestHttp.Create();
        var client = Create(http);
        Assert.Null(await client.GetCreditsBalanceAsync(
            "http://127.0.0.1:8180/",
            "key",
            CancellationToken.None));
    }

    [Fact]
    public async Task DownloadAssetContentAsync_Ok()
    {
        var (http, handler) = TestHttp.Create();
        handler.EnqueueBytes(HttpStatusCode.OK, [5, 6, 7], "image/png");
        var client = Create(http);

        var (bytes, contentType) = await client.DownloadAssetContentAsync(
            "http://127.0.0.1:8180/",
            "k",
            "asset-1",
            preferredUrl: null,
            CancellationToken.None);
        Assert.Equal([5, 6, 7], bytes);
        Assert.Equal("image/png", contentType);
        Assert.Contains("/api/v2/assets/asset-1/content", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task DownloadAssetContentAsync_UnauthorizedFallsBackToPreferredUrl()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Unauthorized);
        handler.EnqueueBytes(HttpStatusCode.OK, [9], "image/jpeg");
        var client = Create(http);

        var (bytes, _) = await client.DownloadAssetContentAsync(
            "http://127.0.0.1:8180/",
            "k",
            "asset-1",
            preferredUrl: "https://signed.example/a.jpg",
            CancellationToken.None);
        Assert.Equal([9], bytes);
        Assert.Equal(2, handler.Requests.Count);
    }
}
