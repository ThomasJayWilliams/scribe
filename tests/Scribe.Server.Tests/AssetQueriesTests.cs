using System.Text.Json;
using Microsoft.Data.Sqlite;
using Scribe.Server;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

/// <summary>
/// AssetQueries coverage via temp SQLite — no real ExifTool / Seaweed / FFmpeg.
/// Paths that need filer/exif are limited to pre-I/O 404s or mocked HTTP.
/// </summary>
public sealed class AssetQueriesTests : IDisposable
{
    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly AssetQueries _queries;
    private readonly TagCommands _tagCommands;

    public AssetQueriesTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-asset-queries-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();
        _tagCommands = new TagCommands(_options);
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
    public async Task GetAssetById_ReturnsNodesAndTags()
    {
        var assetId = await InsertStubAssetAsync(
            "get-by-id-hash",
            "photo.png",
            comment: "hello comment",
            isNsfw: true,
            hasPrompt: true,
            hasWorkflow: true);
        await InsertNodeAsync(assetId, "1", "Load Checkpoint", "CheckpointLoaderSimple",
            """{"ckpt_name":"a.safetensors"}""");
        var tag = await _tagCommands.InsertTagAsync("gallery-tag", CancellationToken.None);
        await _tagCommands.UpdateAssetTagsAsync(assetId, [tag.Id], CancellationToken.None);

        var asset = await _queries.GetAssetByIdAsync(assetId, CancellationToken.None);

        Assert.Equal(assetId, asset.Id);
        Assert.Equal("photo.png", asset.FileName);
        Assert.Equal("hello comment", asset.Comment);
        Assert.True(asset.IsNSFW);
        Assert.True(asset.HasPrompt);
        Assert.True(asset.HasWorkflow);
        Assert.Single(asset.ComfyUINodes!);
        Assert.Equal("CheckpointLoaderSimple", asset.ComfyUINodes!.First().ClassType);
        Assert.Equal("a.safetensors", asset.ComfyUINodes!.First().Inputs!.Value.GetProperty("ckpt_name").GetString());
        Assert.Contains(asset.Tags!, t => t.Id == tag.Id && t.Name == "gallery-tag");
    }

    [Fact]
    public async Task GetAssetById_Missing_Throws404()
    {
        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetAssetByIdAsync(999_999, CancellationToken.None));
        Assert.Equal(ErrorCode.AssetNotFound, ex.Code);
        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task GetAssetNodes_ReturnsNodesOnly_AndMissingThrows()
    {
        var assetId = await InsertStubAssetAsync("nodes-hash", "nodes.png");
        await InsertNodeAsync(assetId, "9", "KSampler", "KSampler", null);

        var nodes = await _queries.GetAssetNodesAsync(assetId, CancellationToken.None);
        Assert.Single(nodes);
        Assert.Equal("9", nodes[0].ComfyUIId);
        Assert.Equal("KSampler", nodes[0].ClassType);
        Assert.Null(nodes[0].Inputs);

        var missing = await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetAssetNodesAsync(42_424, CancellationToken.None));
        Assert.Equal(ErrorCode.AssetNotFound, missing.Code);
    }

    [Fact]
    public async Task GetCloudFields_DefaultsAndMissingStorageKey()
    {
        var okId = await InsertStubAssetAsync("cloud-ok", "cloud.png", hasPrompt: true);
        var (fileName, storageKey, mime, hasPrompt) =
            await _queries.GetCloudFieldsAsync(okId, CancellationToken.None);
        Assert.Equal("cloud.png", fileName);
        Assert.Equal("assets/cloud-ok", storageKey);
        Assert.Equal("image/png", mime);
        Assert.True(hasPrompt);

        var blankKeyId = await InsertStubAssetAsync(
            "cloud-blank-key",
            "  ",
            assetKey: "   ",
            mimeType: "  ");
        var blankKey = await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetCloudFieldsAsync(blankKeyId, CancellationToken.None));
        Assert.Equal(ErrorCode.AssetNotFound, blankKey.Code);

        var missing = await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetCloudFieldsAsync(7_777, CancellationToken.None));
        Assert.Equal(ErrorCode.AssetNotFound, missing.Code);
    }

    [Fact]
    public async Task GetShortAssets_Lists_Paginate_AndFilters()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var older = now - 60_000;
        var imageId = await InsertStubAssetAsync(
            "list-image",
            "list-image.png",
            isNsfw: false,
            uploadDate: older);
        var nsfwId = await InsertStubAssetAsync(
            "list-nsfw",
            "list-nsfw.png",
            isNsfw: true,
            uploadDate: now - 30_000);
        var videoId = await InsertStubAssetAsync(
            "list-video",
            "list-video.mp4",
            fileType: "mp4",
            mimeType: "video/mp4",
            duration: 12.5,
            frameRate: 24,
            uploadDate: now);

        var tag = await _tagCommands.InsertTagAsync("filter-tag", CancellationToken.None);
        await _tagCommands.UpdateAssetTagsAsync(imageId, [tag.Id], CancellationToken.None);

        var all = await _queries.GetShortAssetsAsync(
            new AssetShortGetRequest { PageNumber = 1, PageSize = 50 },
            CancellationToken.None);
        Assert.True(all.TotalCount >= 3);
        Assert.Contains(all.Items!, a => a.Id == imageId && a.IsVideo == false);
        Assert.Contains(all.Items!, a => a.Id == videoId && a.IsVideo);

        var page = await _queries.GetShortAssetsAsync(
            new AssetShortGetRequest { PageNumber = 1, PageSize = 1 },
            CancellationToken.None);
        Assert.Single(page.Items!);
        Assert.Equal(videoId, page.Items!.First().Id);
        Assert.True(page.TotalCount >= 3);

        var hideNsfw = await _queries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter { HideNSFW = true }
        }, CancellationToken.None);
        Assert.DoesNotContain(hideNsfw.Items!, a => a.Id == nsfwId);
        Assert.Contains(hideNsfw.Items!, a => a.Id == imageId);

        var imagesOnly = await _queries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter { MediaKind = MediaKind.Image }
        }, CancellationToken.None);
        Assert.Contains(imagesOnly.Items!, a => a.Id == imageId);
        Assert.DoesNotContain(imagesOnly.Items!, a => a.Id == videoId);

        var videosOnly = await _queries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter { MediaKind = MediaKind.Video }
        }, CancellationToken.None);
        Assert.Contains(videosOnly.Items!, a => a.Id == videoId);
        Assert.DoesNotContain(videosOnly.Items!, a => a.Id == imageId);

        var byTag = await _queries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter { TagId = tag.Id }
        }, CancellationToken.None);
        Assert.Contains(byTag.Items!, a => a.Id == imageId);
        Assert.DoesNotContain(byTag.Items!, a => a.Id == videoId);

        var byDate = await _queries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter { From = now - 1_000, To = now + 1_000 }
        }, CancellationToken.None);
        Assert.Contains(byDate.Items!, a => a.Id == videoId);
        Assert.DoesNotContain(byDate.Items!, a => a.Id == imageId);

        // Empty / Unknown MediaKind filter must not collapse the list.
        var unknownKind = await _queries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter { MediaKind = MediaKind.Unknown }
        }, CancellationToken.None);
        Assert.True(unknownKind.TotalCount >= 3);
    }

    [Fact]
    public async Task GetShortAssets_Search_MatchesFileName_Tag_AndNode()
    {
        var byName = await InsertStubAssetAsync("search-name-hash", "unique-filename-alpha.png");
        var byTagAsset = await InsertStubAssetAsync("search-tag-hash", "other.png");
        var tag = await _tagCommands.InsertTagAsync("unique-tag-beta", CancellationToken.None);
        await _tagCommands.UpdateAssetTagsAsync(byTagAsset, [tag.Id], CancellationToken.None);

        var byNode = await InsertStubAssetAsync("search-node-hash", "plain.png");
        await InsertNodeAsync(byNode, "2", "UniqueNodeTitle", "UniqueClassType",
            """{"prompt":"unique-node-gamma"}""");

        var nameHits = await _queries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            Search = "unique-filename-alpha",
            PageNumber = 1,
            PageSize = 50
        }, CancellationToken.None);
        Assert.Contains(nameHits.Items!, a => a.Id == byName);

        var tagHits = await _queries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            Search = "unique-tag-beta",
            PageNumber = 1,
            PageSize = 50
        }, CancellationToken.None);
        Assert.Contains(tagHits.Items!, a => a.Id == byTagAsset);

        var nodeHits = await _queries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            Search = "UniqueClassType",
            PageNumber = 1,
            PageSize = 50
        }, CancellationToken.None);
        Assert.Contains(nodeHits.Items!, a => a.Id == byNode);
    }

    [Fact]
    public async Task GetShortAssets_ProjectFilter_WithAndWithoutRole()
    {
        var projectId = await InsertProjectAsync("asset-filter-proj");
        var linked = await InsertStubAssetAsync("proj-linked", "linked.png");
        var unlinked = await InsertStubAssetAsync("proj-unlinked", "unlinked.png");
        await LinkProjectAssetAsync(projectId, linked, "Source");

        var anyRole = await _queries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter { ProjectId = projectId }
        }, CancellationToken.None);
        Assert.Contains(anyRole.Items!, a => a.Id == linked);
        Assert.DoesNotContain(anyRole.Items!, a => a.Id == unlinked);

        var sourceOnly = await _queries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter { ProjectId = projectId, ProjectAssetRole = "source" }
        }, CancellationToken.None);
        Assert.Contains(sourceOnly.Items!, a => a.Id == linked);

        var outputOnly = await _queries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter { ProjectId = projectId, ProjectAssetRole = "Output" }
        }, CancellationToken.None);
        Assert.DoesNotContain(outputOnly.Items!, a => a.Id == linked);
    }

    [Fact]
    public async Task ExportWorkflow_And_Publish_MissingAsset_ThrowBeforeTools()
    {
        var export = await Assert.ThrowsAsync<ServerException>(() =>
            _queries.ExportWorkflowAsync(404_001, CancellationToken.None));
        Assert.Equal(ErrorCode.AssetNotFound, export.Code);

        var publish = await Assert.ThrowsAsync<ServerException>(() =>
            _queries.PublishAssetAsync(404_002, CancellationToken.None));
        Assert.Equal(ErrorCode.AssetNotFound, publish.Code);
    }

    private async Task<long> InsertStubAssetAsync(
        string hash,
        string fileName,
        string? comment = null,
        bool isNsfw = false,
        bool hasPrompt = false,
        bool hasWorkflow = false,
        string fileType = "png",
        string mimeType = "image/png",
        double? duration = null,
        double? frameRate = null,
        long? uploadDate = null,
        string? assetKey = null)
    {
        var now = uploadDate ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        await using var connection = new SqliteConnection(
            SqliteHelper.BuildConnectionString(_options.DatabasePath));
        await connection.OpenAsync();
        await using var insert = connection.CreateCommand();
        insert.CommandText = $"""
            INSERT INTO {TAssets} (
                {TAssets_FileName}, {TAssets_FileType}, {TAssets_MIMEType}, {TAssets_ContentHash},
                {TAssets_IsNSFW}, {TAssets_SizeBytes}, {TAssets_Comment},
                {TAssets_AssetStorageKey}, {TAssets_ThumbnailStorageKey},
                {TAssets_PixelWidth}, {TAssets_PixelHeight},
                {TAssets_Duration}, {TAssets_Megapixels}, {TAssets_FrameRate},
                {TAssets_UploadDate}, {TAssets_HasWorkflow}, {TAssets_HasPrompt}
            ) VALUES (
                $fileName, $fileType, $mimeType, $hash,
                $nsfw, 12, $comment,
                $assetKey, $thumbKey,
                8, 8,
                $duration, 0.000064, $frameRate,
                $upload, $hasWorkflow, $hasPrompt
            )
            RETURNING {TAssets_Id}
            """;
        insert.Parameters.AddWithValue("$fileName", fileName);
        insert.Parameters.AddWithValue("$fileType", fileType);
        insert.Parameters.AddWithValue("$mimeType", mimeType);
        insert.Parameters.AddWithValue("$hash", hash);
        insert.Parameters.AddWithValue("$nsfw", isNsfw ? 1 : 0);
        insert.Parameters.AddWithValue("$comment", (object?)comment ?? DBNull.Value);
        insert.Parameters.AddWithValue("$assetKey", assetKey ?? ("assets/" + hash));
        insert.Parameters.AddWithValue("$thumbKey", "thumbs/" + hash);
        insert.Parameters.AddWithValue("$duration", (object?)duration ?? DBNull.Value);
        insert.Parameters.AddWithValue("$frameRate", (object?)frameRate ?? DBNull.Value);
        insert.Parameters.AddWithValue("$upload", now);
        insert.Parameters.AddWithValue("$hasWorkflow", hasWorkflow ? 1 : 0);
        insert.Parameters.AddWithValue("$hasPrompt", hasPrompt ? 1 : 0);
        return Convert.ToInt64(await insert.ExecuteScalarAsync());
    }

    private async Task InsertNodeAsync(
        long assetId,
        string comfyId,
        string title,
        string classType,
        string? inputsJson)
    {
        await using var connection = new SqliteConnection(
            SqliteHelper.BuildConnectionString(_options.DatabasePath));
        await connection.OpenAsync();
        await using var insert = connection.CreateCommand();
        insert.CommandText = $"""
            INSERT INTO {TAssetNodes} (
                {TAssetNodes_AssetId}, {TAssetNodes_ComfyUIId}, {TAssetNodes_Title},
                {TAssetNodes_ClassType}, {TAssetNodes_Inputs}
            ) VALUES ($assetId, $comfyId, $title, $classType, $inputs)
            """;
        insert.Parameters.AddWithValue("$assetId", assetId);
        insert.Parameters.AddWithValue("$comfyId", comfyId);
        insert.Parameters.AddWithValue("$title", title);
        insert.Parameters.AddWithValue("$classType", classType);
        insert.Parameters.AddWithValue("$inputs", (object?)inputsJson ?? DBNull.Value);
        await insert.ExecuteNonQueryAsync();
    }

    private async Task<long> InsertProjectAsync(string name)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        await using var connection = new SqliteConnection(
            SqliteHelper.BuildConnectionString(_options.DatabasePath));
        await connection.OpenAsync();
        await using var insert = connection.CreateCommand();
        insert.CommandText = $"""
            INSERT INTO {TProjects} ({TProjects_Name}, {TProjects_IsFinished}, {TProjects_CreatedAt}, {TProjects_UpdatedAt})
            VALUES ($name, 0, $now, $now)
            RETURNING {TProjects_Id}
            """;
        insert.Parameters.AddWithValue("$name", name);
        insert.Parameters.AddWithValue("$now", now);
        return Convert.ToInt64(await insert.ExecuteScalarAsync());
    }

    private async Task LinkProjectAssetAsync(long projectId, long assetId, string role)
    {
        await using var connection = new SqliteConnection(
            SqliteHelper.BuildConnectionString(_options.DatabasePath));
        await connection.OpenAsync();
        await using var insert = connection.CreateCommand();
        insert.CommandText = $"""
            INSERT INTO {TProjectAssets} (
                {TProjectAssets_ProjectId}, {TProjectAssets_AssetId}, {TProjectAssets_Role}
            ) VALUES ($projectId, $assetId, $role)
            """;
        insert.Parameters.AddWithValue("$projectId", projectId);
        insert.Parameters.AddWithValue("$assetId", assetId);
        insert.Parameters.AddWithValue("$role", ProjectNames.NormalizeRole(role));
        await insert.ExecuteNonQueryAsync();
    }
}
