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

    [Fact]
    public async Task UploadLibraryAssetAsync_WithInputTag_ReturnsUploaded()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"lib-1","name":"a.png","hash":"abc","tags":["input"],"created_new":true,"mime_type":"image/png"}""");
        var client = Create(http);

        var dto = await client.UploadLibraryAssetAsync(
            "http://127.0.0.1:8180/",
            "k",
            [1, 2, 3],
            "image/png",
            "a.png",
            CancellationToken.None);

        Assert.Equal("lib-1", dto.Id);
        Assert.Equal("abc", dto.ResolvedHash);
        Assert.Contains("input", dto.Tags!);
        Assert.Equal(HttpMethod.Post, handler.Requests[0].Method);
        Assert.Contains("/api/assets", handler.Requests[0].RequestUri!.AbsolutePath);
        Assert.DoesNotContain("from-hash", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task UploadLibraryAssetAsync_Empty_Throws()
    {
        var (http, _) = TestHttp.Create();
        var client = Create(http);
        await Assert.ThrowsAsync<ServerException>(
            () => client.UploadLibraryAssetAsync(
                "http://127.0.0.1:8180/",
                null,
                [],
                "image/png",
                "a.png",
                CancellationToken.None));
    }

    [Fact]
    public async Task GetLibraryAssetAsync_Ok()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"id":"lib-1","name":"a.png","asset_hash":"deadbeef","tags":["input"]}""");
        var client = Create(http);

        var dto = await client.GetLibraryAssetAsync(
            "http://127.0.0.1:8180/",
            "k",
            "lib-1",
            CancellationToken.None);

        Assert.NotNull(dto);
        Assert.Equal("lib-1", dto!.Id);
        Assert.Equal("deadbeef", dto.ResolvedHash);
        Assert.Contains("/api/assets/lib-1", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task GetLibraryAssetAsync_EmptyId_ReturnsNull()
    {
        var (http, _) = TestHttp.Create();
        var client = Create(http);
        Assert.Null(await client.GetLibraryAssetAsync(
            "http://127.0.0.1:8180/",
            "k",
            "  ",
            CancellationToken.None));
    }

    [Fact]
    public async Task GetLibraryAssetAsync_NotFound_ReturnsNull()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.NotFound, "missing");
        var client = Create(http);

        Assert.Null(await client.GetLibraryAssetAsync(
            "http://127.0.0.1:8180/",
            "k",
            "missing-id",
            CancellationToken.None));
    }

    [Fact]
    public async Task CreateLibraryAssetFromHashAsync_Ok()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"lib-from-hash","name":"imported.png","hash":"abc123","tags":["input"],"mime_type":"image/png"}""");
        var client = Create(http);

        var dto = await client.CreateLibraryAssetFromHashAsync(
            "https://cloud.comfy.org/",
            "key",
            "abc123",
            "imported.png",
            "image/png",
            CancellationToken.None);

        Assert.Equal("lib-from-hash", dto.Id);
        Assert.Contains("input", dto.Tags!);
        Assert.Equal(HttpMethod.Post, handler.Requests[0].Method);
        Assert.Contains("/api/assets/from-hash", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task TryGetJobCreditsUsedAsync_FromEvents()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"events":[{"type":"api_node_usage","job_id":"job-xyz","credits_used":3.5}],"has_more":false}""");
        var client = Create(http);

        var credits = await client.TryGetJobCreditsUsedAsync(
            "https://cloud.comfy.org/",
            "key",
            "job-xyz",
            CancellationToken.None);

        Assert.Equal(3.5, credits);
        Assert.Contains("/api/billing/events", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task TryGetJobCreditsUsedAsync_LocalOrMissing_ReturnsNull()
    {
        var (http, _) = TestHttp.Create();
        var client = Create(http);

        Assert.Null(await client.TryGetJobCreditsUsedAsync(
            "http://127.0.0.1:8180/",
            "key",
            "job-1",
            CancellationToken.None));
        Assert.Null(await client.TryGetJobCreditsUsedAsync(
            "https://cloud.comfy.org/",
            null,
            "job-1",
            CancellationToken.None));
        Assert.Null(await client.TryGetJobCreditsUsedAsync(
            "https://cloud.comfy.org/",
            "key",
            "",
            CancellationToken.None));
    }

    [Fact]
    public async Task TryGetJobCreditsUsedAsync_HttpFailure_ReturnsNull()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.InternalServerError, "boom");
        var client = Create(http);

        Assert.Null(await client.TryGetJobCreditsUsedAsync(
            "https://cloud.comfy.org/",
            "key",
            "job-xyz",
            CancellationToken.None));
    }

    [Fact]
    public async Task TryGetJobCreditsMapAsync_FromEvents()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"events":[{"type":"api_node_usage","job_id":"job-a","credits_used":1.25},{"type":"api_node_usage","job_id":"job-b","credits_used":2},{"type":"cloud_workflow_executed","job_id":"job-gpu","params":{"gpu_seconds":12}}],"has_more":false}""");
        var client = Create(http);

        var map = await client.TryGetJobCreditsMapAsync(
            "https://cloud.comfy.org/",
            "key",
            CancellationToken.None);

        Assert.Equal(2, map.Count);
        Assert.Equal(1.25, map["job-a"]);
        Assert.Equal(2, map["job-b"]);
        Assert.False(map.ContainsKey("job-gpu"));
        Assert.Contains("page=1", handler.Requests[0].RequestUri!.Query);
    }

    [Fact]
    public async Task TryGetJobCreditsMapAsync_Local_ReturnsEmpty()
    {
        var (http, _) = TestHttp.Create();
        var client = Create(http);

        var map = await client.TryGetJobCreditsMapAsync(
            "http://127.0.0.1:8180/",
            "key",
            CancellationToken.None);
        Assert.Empty(map);
    }

    [Fact]
    public async Task UploadLibraryAssetAsync_DedupeWithoutInput_UsesFromHash()
    {
        var (http, handler) = TestHttp.Create();
        // Multipart upload: dedupe hit without input tag.
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"id":"lib-old","name":"a.png","hash":"abc123","tags":["output"],"created_new":false,"mime_type":"image/png"}""");
        // from-hash with create-time input tag.
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"lib-imported","name":"a.png","hash":"abc123","tags":["input"],"created_new":true,"mime_type":"image/png"}""");

        var client = Create(http);
        var dto = await client.UploadLibraryAssetAsync(
            "https://cloud.comfy.org/",
            "key",
            [1, 2, 3],
            "image/png",
            "a.png",
            CancellationToken.None);

        Assert.Equal("lib-imported", dto.Id);
        Assert.Contains("input", dto.Tags!);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Contains("/api/assets", handler.Requests[0].RequestUri!.AbsolutePath);
        Assert.Contains("/api/assets/from-hash", handler.Requests[1].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task UploadAssetAsync_MissingId_Throws()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Created, """{"hash":"abc"}""");
        var client = Create(http);

        await Assert.ThrowsAsync<ServerException>(
            () => client.UploadAssetAsync(
                "http://127.0.0.1:8180/",
                "k",
                [1],
                "image/png",
                "a.png",
                CancellationToken.None));
    }

    [Fact]
    public async Task SubmitJobAsync_HttpFailure_Throws()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.BadGateway, "down");
        var client = Create(http);
        using var workflow = JsonDocument.Parse("""{"1":{"class_type":"X","inputs":{}}}""");

        await Assert.ThrowsAsync<ServerException>(
            () => client.SubmitJobAsync(
                "http://127.0.0.1:8180/",
                null,
                workflow.RootElement,
                null,
                CancellationToken.None));
    }

    [Fact]
    public async Task CreateLibraryAssetFromHashAsync_HttpFailure_Throws()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Conflict, "exists");
        var client = Create(http);
        await Assert.ThrowsAsync<ServerException>(
            () => client.CreateLibraryAssetFromHashAsync(
                "https://cloud.comfy.org/",
                "key",
                "abc123",
                "a.png",
                "image/png",
                CancellationToken.None));
    }

    [Fact]
    public async Task UploadLibraryAssetAsync_FromHashWithoutInput_DeletesAndReuploads()
    {
        var (http, handler) = TestHttp.Create();
        // Multipart: dedupe without input
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"id":"lib-old","name":"a.png","hash":"abc123","tags":["output"],"created_new":false,"mime_type":"image/png"}""");
        // from-hash also without input
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"lib-hash","name":"a.png","hash":"abc123","tags":["output"],"created_new":false,"mime_type":"image/png"}""");
        // delete old + from-hash ids
        handler.Enqueue(HttpStatusCode.NoContent);
        handler.Enqueue(HttpStatusCode.NoContent);
        // re-upload with input
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"lib-new","name":"a.png","hash":"abc123","tags":["input"],"created_new":true,"mime_type":"image/png"}""");

        var client = Create(http);
        var dto = await client.UploadLibraryAssetAsync(
            "https://cloud.comfy.org/",
            "key",
            [1, 2, 3],
            "image/png",
            "a.png",
            CancellationToken.None);

        Assert.Equal("lib-new", dto.Id);
        Assert.Contains("input", dto.Tags!);
        Assert.True(handler.Requests.Count >= 4);
        Assert.Contains(handler.Requests, r => r.Method == HttpMethod.Delete);
    }

    [Fact]
    public async Task UploadLibraryAssetAsync_NoHash_FetchesDetailThenFromHash()
    {
        var (http, handler) = TestHttp.Create();
        // Multipart without hash/tags
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"id":"lib-bare","name":"a.png","tags":[],"created_new":false,"mime_type":"image/png"}""");
        // GET detail → hash, still no input
        handler.Enqueue(
            HttpStatusCode.OK,
            """{"id":"lib-bare","name":"a.png","asset_hash":"deadbeef","tags":["output"]}""");
        // from-hash with input
        handler.Enqueue(
            HttpStatusCode.Created,
            """{"id":"lib-ok","name":"a.png","hash":"deadbeef","tags":["input"],"created_new":true}""");

        var client = Create(http);
        var dto = await client.UploadLibraryAssetAsync(
            "http://127.0.0.1:8180/",
            "k",
            [1, 2, 3],
            "image/png",
            "a.png",
            CancellationToken.None);

        Assert.Equal("lib-ok", dto.Id);
        Assert.Contains("/api/assets/lib-bare", handler.Requests[1].RequestUri!.AbsolutePath);
    }
}
