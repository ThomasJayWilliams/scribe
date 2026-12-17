using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Scribe.Server;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// AssetCommands paths that hit SQLite / TagCommands only (or validation before ingest).
/// Insert/thumbnail/Seaweed ingest paths are skipped — no real ffmpeg/weed/exiftool.
/// </summary>
public sealed class AssetCommandsCoverageTests : IDisposable
{
    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly TagCommands _tagCommands;
    private readonly AssetCommands _commands;
    private readonly AssetQueries _queries;

    public AssetCommandsCoverageTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-asset-cmds-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();
        _tagCommands = new TagCommands(_options);
        _commands = new AssetCommands(
            _options,
            exiftoolWrapper: null!,
            seaweedFSClient: null!,
            thumbnailGenerator: null!,
            tagCommands: _tagCommands,
            logger: NullLogger<AssetCommands>.Instance);
        _queries = new AssetQueries(
            exiftoolWrapper: null!,
            seaweedFSClient: null!,
            scribeDBOptions: _options);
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
    public async Task UpdateAsset_CommentNsfwAndTags()
    {
        var id = await _commands.SaveAssetToDatabaseAsync(
            StubAsset("update-hash", "update.png"),
            CancellationToken.None);

        await _commands.UpdateAssetAsync(id, new AssetUpdateRequest
        {
            Comment = "updated comment",
            IsNSFW = true,
            Tags = ["cmd-tag-a", "cmd-tag-b"]
        }, CancellationToken.None);

        var loaded = await _queries.GetAssetByIdAsync(id, CancellationToken.None);
        Assert.Equal("updated comment", loaded.Comment);
        Assert.True(loaded.IsNSFW);
        Assert.Equal(2, loaded.Tags!.Count());
        Assert.Contains(loaded.Tags!, t => t.Name == "cmd-tag-a");
        Assert.Contains(loaded.Tags!, t => t.Name == "cmd-tag-b");

        await _commands.UpdateAssetAsync(id, new AssetUpdateRequest
        {
            Comment = null,
            IsNSFW = false,
            Tags = null
        }, CancellationToken.None);

        var cleared = await _queries.GetAssetByIdAsync(id, CancellationToken.None);
        Assert.Null(cleared.Comment);
        Assert.False(cleared.IsNSFW);
        Assert.Empty(cleared.Tags!);
    }

    [Fact]
    public async Task UpdateAsset_Missing_Throws404()
    {
        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.UpdateAssetAsync(999_111, new AssetUpdateRequest { Comment = "x" }, CancellationToken.None));
        Assert.Equal(ErrorCode.AssetNotFound, ex.Code);
        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task SaveAssetToDatabase_PersistsNodes()
    {
        using var inputsDoc = JsonDocument.Parse("""{"seed":42}""");
        var asset = StubAsset("nodes-save-hash", "nodes-save.png");
        asset.ComfyUINodes =
        [
            new AssetNodeModel
            {
                ComfyUIId = "3",
                Title = "Sampler",
                ClassType = "KSampler",
                Inputs = inputsDoc.RootElement.Clone()
            },
            new AssetNodeModel
            {
                ComfyUIId = "4",
                Title = "Empty",
                ClassType = "EmptyLatentImage",
                Inputs = null
            }
        ];
        asset.HasWorkflow = true;
        asset.HasPrompt = true;

        var id = await _commands.SaveAssetToDatabaseAsync(asset, CancellationToken.None);
        var nodes = await _queries.GetAssetNodesAsync(id, CancellationToken.None);
        Assert.Equal(2, nodes.Count);
        Assert.Contains(nodes, n => n.ClassType == "KSampler" && n.Inputs!.Value.GetProperty("seed").GetInt32() == 42);
        Assert.Contains(nodes, n => n.ClassType == "EmptyLatentImage" && n.Inputs is null);

        var loaded = await _queries.GetAssetByIdAsync(id, CancellationToken.None);
        Assert.True(loaded.HasWorkflow);
        Assert.True(loaded.HasPrompt);
    }

    [Fact]
    public async Task InsertAssetsBatch_Empty_And_TooMany_ValidateBeforeIngest()
    {
        var empty = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.InsertAssetsBatchAsync(
                new AssetBatchAddRequest { Files = [] },
                CancellationToken.None));
        Assert.Equal(ErrorCode.BatchUploadEmpty, empty.Code);
        Assert.Equal(400, empty.StatusCode);

        var nullFiles = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.InsertAssetsBatchAsync(
                new AssetBatchAddRequest { Files = null! },
                CancellationToken.None));
        Assert.Equal(ErrorCode.BatchUploadEmpty, nullFiles.Code);

        var tooMany = new AssetBatchAddRequest();
        for (var i = 0; i < GeneralConstants.MaxBatchUploadFiles + 1; i++)
        {
            tooMany.Files.Add(new StubFormFile($"f-{i}.png", 10));
        }

        var capped = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.InsertAssetsBatchAsync(tooMany, CancellationToken.None));
        Assert.Equal(ErrorCode.BatchUploadTooManyFiles, capped.Code);
        Assert.Equal(400, capped.StatusCode);
    }

    [Fact]
    public async Task InsertAssetFromBytes_Empty_ThrowsBeforeTools()
    {
        var empty = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.InsertAssetFromBytesAsync(
                [],
                "out.png",
                "image/png",
                comment: null,
                isNsfw: false,
                ignoreDuplicates: true,
                CancellationToken.None));
        Assert.Equal(ErrorCode.FailedToExtractMetadata, empty.Code);

        var nullBytes = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.InsertAssetFromBytesAsync(
                null!,
                "out.png",
                "image/png",
                comment: null,
                isNsfw: false,
                ignoreDuplicates: true,
                CancellationToken.None));
        Assert.Equal(ErrorCode.FailedToExtractMetadata, nullBytes.Code);
    }

    [Fact]
    public async Task DeleteBatch_EmptyIds_Throws400()
    {
        var empty = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.DeleteBatchAssetAsync([], CancellationToken.None));
        Assert.Equal(ErrorCode.IdIsInvalid, empty.Code);
        Assert.Equal(400, empty.StatusCode);

        var nullIds = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.DeleteBatchAssetAsync(null!, CancellationToken.None));
        Assert.Equal(ErrorCode.IdIsInvalid, nullIds.Code);
    }

    [Fact]
    public async Task DeleteAsset_Missing_Throws404_BeforeSeaweed()
    {
        var missing = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.DeleteAssetAsync(123_456, CancellationToken.None));
        Assert.Equal(ErrorCode.AssetNotFound, missing.Code);
        Assert.Equal(404, missing.StatusCode);

        var batchMissing = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.DeleteBatchAssetAsync([123_457], CancellationToken.None));
        Assert.Equal(ErrorCode.AssetNotFound, batchMissing.Code);
    }

    [Fact]
    public async Task DeleteAsset_And_Batch_Succeed_WithMockedFilerDeletes()
    {
        var (http, handler) = CreateOkDeleteHttp();
        using var seaweed = new SeaweedFSClient(StubSeaweedOptions(), http);
        var commands = new AssetCommands(
            _options,
            exiftoolWrapper: null!,
            seaweedFSClient: seaweed,
            thumbnailGenerator: null!,
            tagCommands: _tagCommands,
            logger: NullLogger<AssetCommands>.Instance);

        var one = await commands.SaveAssetToDatabaseAsync(
            StubAsset("del-one", "del-one.png", "assets/del-one", "thumbs/del-one"),
            CancellationToken.None);
        var two = await commands.SaveAssetToDatabaseAsync(
            StubAsset("del-two", "del-two.png", "assets/del-two", "thumbs/del-two"),
            CancellationToken.None);
        var three = await commands.SaveAssetToDatabaseAsync(
            StubAsset("del-three", "del-three.png", "assets/del-three", "thumbs/del-three"),
            CancellationToken.None);

        // Single delete → asset + thumbnail
        handler.Enqueue(HttpStatusCode.NoContent);
        handler.Enqueue(HttpStatusCode.NoContent);
        await commands.DeleteAssetAsync(one, CancellationToken.None);
        var gone = await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetAssetByIdAsync(one, CancellationToken.None));
        Assert.Equal(ErrorCode.AssetNotFound, gone.Code);

        // Batch delete → 2 assets × 2 keys
        handler.Enqueue(HttpStatusCode.OK);
        handler.Enqueue(HttpStatusCode.OK);
        handler.Enqueue(HttpStatusCode.OK);
        handler.Enqueue(HttpStatusCode.OK);
        await commands.DeleteBatchAssetAsync([two, three], CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetAssetByIdAsync(two, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetAssetByIdAsync(three, CancellationToken.None));

        Assert.Equal(6, handler.Requests.Count);
    }

    [Fact]
    public void Constants_ExposeStorageLayout()
    {
        Assert.Equal("assets", AssetCommands.AssetDirName);
        Assert.Equal("thumbnails", AssetCommands.ThumbnailDirName);
        Assert.Equal(100, AssetCommands.MaxFilesPerDir);
        Assert.Equal(2, AssetCommands.BatchIngestParallelism);
    }

    private static AssetViewModel StubAsset(
        string hash,
        string fileName,
        string? assetKey = null,
        string? thumbKey = null)
    {
        return new AssetViewModel
        {
            FileName = fileName,
            FileType = "png",
            MIMEType = "image/png",
            ContentHash = hash,
            IsNSFW = false,
            SizeBytes = 12,
            AssetStorageKey = assetKey ?? ("assets/" + hash),
            ThumbnailStorageKey = thumbKey ?? ("thumbs/" + hash),
            PixelWidth = 8,
            PixelHeight = 8,
            Megapixels = 0.000064,
            UploadDate = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            HasWorkflow = false,
            HasPrompt = false
        };
    }

    private static SeaweedFSOptions StubSeaweedOptions() => new()
    {
        Host = "127.0.0.1",
        FilerPort = 8888,
        MasterPort = 9333,
        VolumePort = 8080,
        WeedExecutableName = "weed",
        WeedWorkingDirName = "seaweed",
        DataDirName = "data",
        AssetsDirName = "assets",
        ProcessRegistryPath = "process-registry.json",
        MaxVolumes = 1
    };

    private static (HttpClient Client, DeleteQueueHandler Handler) CreateOkDeleteHttp()
    {
        var handler = new DeleteQueueHandler();
        return (new HttpClient(handler), handler);
    }

    /// <summary>Minimal queued HTTP responses for mocked filer DELETEs (no real weed).</summary>
    private sealed class DeleteQueueHandler : HttpMessageHandler
    {
        private readonly Queue<HttpStatusCode> _statusCodes = new();
        public List<HttpRequestMessage> Requests { get; } = [];

        public void Enqueue(HttpStatusCode status) => _statusCodes.Enqueue(status);

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (_statusCodes.Count == 0)
            {
                throw new InvalidOperationException(
                    $"No queued HTTP response for {request.Method} {request.RequestUri}");
            }

            return Task.FromResult(new HttpResponseMessage(_statusCodes.Dequeue()));
        }
    }

    private sealed class StubFormFile : IFormFile
    {
        private readonly byte[] _content;

        public StubFormFile(string fileName, int length)
        {
            FileName = fileName;
            _content = new byte[Math.Max(length, 0)];
            Length = _content.LongLength;
            ContentType = "application/octet-stream";
            Name = "Files";
            Headers = new HeaderDictionary();
        }

        public string ContentType { get; }
        public string ContentDisposition => $"form-data; name=\"{Name}\"; filename=\"{FileName}\"";
        public IHeaderDictionary Headers { get; }
        public long Length { get; }
        public string Name { get; }
        public string FileName { get; }

        public Stream OpenReadStream() => new MemoryStream(_content, writable: false);
        public void CopyTo(Stream target) => target.Write(_content, 0, _content.Length);
        public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default)
            => target.WriteAsync(_content, cancellationToken).AsTask();
    }
}
