using System.Net;
using System.Text;

namespace Scribe.Server.Tests;

public sealed class SeaweedFSClientTests
{
    private static SeaweedFSOptions Options() => new()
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
    };

    [Fact]
    public async Task GetFileCountAsync_ParsesEntriesArray()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """{"Entries":[{},{},{}]}""");
        using var client = new SeaweedFSClient(Options(), http);

        var count = await client.GetFileCountAsync("/assets", CancellationToken.None);
        Assert.Equal(3, count);
    }

    [Fact]
    public async Task GetFileCountAsync_NotFound_ReturnsZero()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.NotFound);
        using var client = new SeaweedFSClient(Options(), http);

        Assert.Equal(0, await client.GetFileCountAsync("/missing", CancellationToken.None));
    }

    [Fact]
    public async Task GetFileCountAsync_NullEntries_ReturnsZero()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """{"Entries":null}""");
        using var client = new SeaweedFSClient(Options(), http);

        Assert.Equal(0, await client.GetFileCountAsync("/assets", CancellationToken.None));
    }

    [Fact]
    public async Task GetFileCountAsync_Unavailable_ThrowsServerException()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.ServiceUnavailable, "down");
        using var client = new SeaweedFSClient(Options(), http);

        var ex = await Assert.ThrowsAsync<ServerException>(
            () => client.GetFileCountAsync("/assets", CancellationToken.None));
        Assert.Equal(ErrorCode.SeaweedFilerUnavailable, ex.Code);
    }

    [Fact]
    public async Task GetFileCountAsync_TransportFailure_ThrowsServerException()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(_ => throw new HttpRequestException("boom"));
        using var client = new SeaweedFSClient(Options(), http);

        var ex = await Assert.ThrowsAsync<ServerException>(
            () => client.GetFileCountAsync("/assets", CancellationToken.None));
        Assert.Equal(ErrorCode.SeaweedFilerUnavailable, ex.Code);
    }

    [Fact]
    public async Task UploadAsync_Created_Succeeds()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.Created);
        using var client = new SeaweedFSClient(Options(), http);

        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("hi"));
        await client.UploadAsync(stream, "/assets/1/a.bin", CancellationToken.None);
        Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Put, handler.Requests[0].Method);
    }

    [Fact]
    public async Task UploadAsync_Rejected_DeletesAndThrows()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.BadRequest, "nope");
        handler.Enqueue(HttpStatusCode.NoContent); // cleanup DeleteAsync
        using var client = new SeaweedFSClient(Options(), http);

        await using var stream = new MemoryStream([1, 2, 3]);
        var ex = await Assert.ThrowsAsync<ServerException>(
            () => client.UploadAsync(stream, "/assets/1/a.bin", CancellationToken.None));
        Assert.Equal(ErrorCode.SeaweedFilerUnavailable, ex.Code);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task DeleteAsync_NoContent_True()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.NoContent);
        using var client = new SeaweedFSClient(Options(), http);

        Assert.True(await client.DeleteAsync("/assets/1/a.bin", CancellationToken.None));
    }

    [Fact]
    public async Task DeleteBatchAsync_Ok_True()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK);
        using var client = new SeaweedFSClient(Options(), http);

        Assert.True(await client.DeleteBatchAsync("/assets/1", CancellationToken.None));
        Assert.Contains("recursive=true", handler.Requests[0].RequestUri!.Query);
    }

    [Fact]
    public async Task ReadAsync_Ok_ReturnsBytes()
    {
        var (http, handler) = TestHttp.Create();
        handler.EnqueueBytes(HttpStatusCode.OK, [9, 8, 7]);
        using var client = new SeaweedFSClient(Options(), http);

        var bytes = await client.ReadAsync("/assets/1/a.bin", CancellationToken.None);
        Assert.Equal([9, 8, 7], bytes);
    }

    [Fact]
    public async Task ReadAsync_Missing_Throws()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.NotFound);
        using var client = new SeaweedFSClient(Options(), http);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.ReadAsync("/missing", CancellationToken.None));
    }

    [Fact]
    public async Task UploadBatchAsync_Success()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK);
        using var client = new SeaweedFSClient(Options(), http);

        await client.UploadBatchAsync(
            new Dictionary<string, byte[]> { ["a.bin"] = [1], ["b.bin"] = [2] },
            "/assets/batch",
            CancellationToken.None);
        Assert.Equal(HttpMethod.Post, handler.Requests[0].Method);
    }

    [Fact]
    public async Task UploadBatchAsync_Failure_AttemptsDeleteBatch()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.InternalServerError, "fail");
        handler.Enqueue(HttpStatusCode.OK); // DeleteBatchAsync cleanup
        using var client = new SeaweedFSClient(Options(), http);

        // Current implementation swallows and only cleans up — no rethrow.
        await client.UploadBatchAsync(
            new Dictionary<string, byte[]> { ["a.bin"] = [1] },
            "/assets/batch",
            CancellationToken.None);
        Assert.Equal(2, handler.Requests.Count);
    }
}
