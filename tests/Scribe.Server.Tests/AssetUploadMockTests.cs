using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Scribe.Server.Tests;

/// <summary>
/// Full InsertAsset / batch ingest with fake ExifTool + mocked Seaweed HTTP + ImageSharp thumbs.
/// </summary>
public sealed class AssetUploadMockTests : IDisposable
{
    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly IDisposable _exifLifetime;
    private readonly ExiftoolWrapper _exif;
    private readonly HttpClient _seaweedHttp;
    private readonly QueueHttpHandler _seaweedHandler;
    private readonly SeaweedFSClient _seaweed;
    private readonly AssetCommands _commands;

    public AssetUploadMockTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-upload-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();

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

        _commands = new AssetCommands(
            _options,
            _exif,
            _seaweed,
            new ThumbnailGenerator(),
            new TagCommands(_options),
            NullLogger<AssetCommands>.Instance);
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

    private static async Task<byte[]> PngBytesAsync()
    {
        await using var ms = new MemoryStream();
        using (var image = new Image<Rgba32>(32, 24))
        {
            await image.SaveAsPngAsync(ms);
        }

        return ms.ToArray();
    }

    private void EnqueueSeaweedForOneUpload()
    {
        // RefreshStorageDirCache: asset dir count + thumb dir count
        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        // Two parallel PUTs
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
    }

    [Fact]
    public async Task InsertAssetAsync_Png_UploadsAndPersists()
    {
        EnqueueSeaweedForOneUpload();
        var bytes = await PngBytesAsync();
        var form = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "shot.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };

        var result = await _commands.InsertAssetAsync(
            new AssetAddRequest
            {
                File = form,
                Comment = "from-test",
                IsNSFW = false,
                Tags = ["upload-tag"],
                IgnoreDuplicates = false
            },
            CancellationToken.None);

        Assert.False(result.SkippedDuplicate);
        Assert.NotNull(result.Asset);
        Assert.True(result.Asset!.Id > 0);
        Assert.Equal("shot.png", result.FileName);
        Assert.Equal("from-test", result.Asset.Comment);
        Assert.Contains(result.Asset.Tags!, t => t.Name == "upload-tag");
    }

    [Fact]
    public async Task InsertAssetFromBytesAsync_Duplicate_Skip()
    {
        EnqueueSeaweedForOneUpload();
        var bytes = await PngBytesAsync();
        var first = await _commands.InsertAssetFromBytesAsync(
            bytes,
            "dup.png",
            "image/png",
            null,
            false,
            ignoreDuplicates: false,
            CancellationToken.None);
        Assert.NotNull(first.Asset);

        var second = await _commands.InsertAssetFromBytesAsync(
            bytes,
            "dup-again.png",
            "image/png",
            null,
            false,
            ignoreDuplicates: true,
            CancellationToken.None);
        Assert.True(second.SkippedDuplicate);
        Assert.Equal(first.Asset!.Id, second.ExistingAssetId);
    }

    [Fact]
    public async Task InsertAssetsBatchAsync_Empty_Throws()
    {
        await Assert.ThrowsAsync<ServerException>(() =>
            _commands.InsertAssetsBatchAsync(
                new AssetBatchAddRequest { Files = [] },
                CancellationToken.None));
    }

    [Fact]
    public async Task InsertAssetsBatchAsync_OnePng_Succeeds()
    {
        EnqueueSeaweedForOneUpload();
        var bytes = await PngBytesAsync();
        var form = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "batch.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };

        var batch = await _commands.InsertAssetsBatchAsync(
            new AssetBatchAddRequest
            {
                Files = [form],
                IgnoreDuplicates = false
            },
            CancellationToken.None);

        Assert.Equal(1, batch.Succeeded);
        Assert.Equal(0, batch.Failed);
        Assert.True(batch.Results![0].Ok);
    }
}
