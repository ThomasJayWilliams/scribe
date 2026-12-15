using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Scribe.Server;

namespace Scribe.Server.Tests;

/// <summary>
/// SQLite-only: ContentHash ON CONFLICT must surface as DuplicateAsset (parallel ingest race),
/// not a generic "No rows inserted" failure.
/// </summary>
public sealed class AssetSaveConflictTests : IDisposable
{
    private readonly string _dbPath;
    private readonly AssetCommands _commands;

    public AssetSaveConflictTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-asset-conflict-{Guid.NewGuid():N}.db");
        var options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(options).Initialize();
        _commands = new AssetCommands(
            options,
            exiftoolWrapper: null!,
            seaweedFSClient: null!,
            thumbnailGenerator: null!,
            tagCommands: new TagCommands(options),
            logger: NullLogger<AssetCommands>.Instance);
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
    public async Task SaveAssetToDatabase_SecondSameHash_ThrowsDuplicateAsset()
    {
        var hash = "conflict-hash-" + Guid.NewGuid().ToString("N");
        var first = StubAsset(hash, "first.png", "assets/first", "thumbs/first");
        var second = StubAsset(hash, "second.png", "assets/second", "thumbs/second");

        var id = await _commands.SaveAssetToDatabaseAsync(first, CancellationToken.None);
        Assert.True(id > 0);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.SaveAssetToDatabaseAsync(second, CancellationToken.None));
        Assert.Equal(ErrorCode.DuplicateAsset, ex.Code);
        Assert.Equal(409, ex.StatusCode);
    }

    private static AssetViewModel StubAsset(string hash, string fileName, string assetKey, string thumbKey)
    {
        return new AssetViewModel
        {
            FileName = fileName,
            FileType = "png",
            MIMEType = "image/png",
            ContentHash = hash,
            IsNSFW = false,
            SizeBytes = 12,
            AssetStorageKey = assetKey,
            ThumbnailStorageKey = thumbKey,
            PixelWidth = 8,
            PixelHeight = 8,
            Megapixels = 0.000064,
            UploadDate = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            HasWorkflow = false,
            HasPrompt = false
        };
    }
}
