using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace Scribe.Server.Tests;

public sealed class AssetQueriesCoverageTests : IDisposable
{
    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly AssetCommands _commands;
    private readonly AssetQueries _queries;
    private readonly TagCommands _tags;

    public AssetQueriesCoverageTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-aq-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();
        _tags = new TagCommands(_options);
        _commands = new AssetCommands(
            _options,
            exiftoolWrapper: null!,
            seaweedFSClient: null!,
            thumbnailGenerator: null!,
            tagCommands: _tags,
            logger: NullLogger<AssetCommands>.Instance);
        _queries = new AssetQueries(null!, null!, _options);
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
            // best-effort
        }
    }

    [Fact]
    public async Task GetAssetById_AndShortList_AndNodes()
    {
        var asset = new AssetViewModel
        {
            FileName = "shot.png",
            FileType = "png",
            MIMEType = "image/png",
            ContentHash = "hash-" + Guid.NewGuid().ToString("N"),
            IsNSFW = false,
            SizeBytes = 10,
            AssetStorageKey = "assets/1/a",
            ThumbnailStorageKey = "assets/1/t",
            PixelWidth = 8,
            PixelHeight = 8,
            Megapixels = 0.000064,
            UploadDate = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            HasWorkflow = true,
            HasPrompt = true,
            ComfyUINodes =
            [
                new AssetNodeModel
                {
                    ComfyUIId = "1",
                    ClassType = "CheckpointLoaderSimple",
                    Title = "Load",
                    Inputs = System.Text.Json.JsonDocument.Parse("""{"ckpt_name":"a.safetensors"}""").RootElement.Clone()
                }
            ]
        };

        var id = await _commands.SaveAssetToDatabaseAsync(asset, CancellationToken.None);
        var tag = await _tags.InsertTagAsync("alpha-asset", CancellationToken.None);
        await _tags.UpdateAssetTagsAsync(id, [tag.Id], CancellationToken.None);

        var got = await _queries.GetAssetByIdAsync(id, CancellationToken.None);
        Assert.Equal("shot.png", got.FileName);
        Assert.True(got.HasPrompt);
        Assert.Contains(got.Tags!, t => t.Id == tag.Id);

        var nodes = await _queries.GetAssetNodesAsync(id, CancellationToken.None);
        Assert.NotEmpty(nodes);

        var cloud = await _queries.GetCloudFieldsAsync(id, CancellationToken.None);
        Assert.Equal("shot.png", cloud.FileName);
        Assert.Equal("assets/1/a", cloud.StorageKey);

        var page = await _queries.GetShortAssetsAsync(
            new AssetShortGetRequest
            {
                PageNumber = 1,
                PageSize = 20,
                Search = "shot"
            },
            CancellationToken.None);
        Assert.True(page.TotalCount >= 1);
        Assert.Contains(page.Items!, x => x.Id == id);
    }

    [Fact]
    public async Task GetAssetById_Missing_Throws()
    {
        await Assert.ThrowsAsync<ServerException>(
            () => _queries.GetAssetByIdAsync(999999, CancellationToken.None));
    }
}
