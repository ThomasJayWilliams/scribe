using System.Security.Cryptography;
using System.Text;
using ComfyUI.Scribe.Server.Media;
using ComfyUI.Scribe.Server.Storage;
using Microsoft.Data.Sqlite;

namespace ComfyUI.Scribe.Server.Data;

public sealed record FileCardRecord(
    long Id,
    long Size,
    bool Nsfw,
    string Type,
    string Comment);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, long Total);

public sealed record TabTotals(long Records, long Nsfw, long Videos, long Images, long Bytes);

public sealed record StoredFile(string ContentType, byte[] Content, string FileName = "");

public sealed record StoredFileLocation(string ContentType, string FileName, string? VolumeFid, byte[]? Content);

public sealed class VideoReferenceException : InvalidOperationException
{
    public VideoReferenceException(string message) : base(message)
    {
    }
}

public sealed class DuplicateAssetException : InvalidOperationException
{
    public DuplicateAssetException(long fileId, bool reference)
        : base(reference
            ? "A reference image is already in the library."
            : "This file is already in the library.")
    {
        FileId = fileId;
        IsReference = reference;
    }

    public long FileId { get; }

    public bool IsReference { get; }
}

public sealed record PendingVideoReference(
    VideoReferenceRole Role,
    long? ImageId,
    string FileName,
    string ContentType,
    byte[]? Content);

public sealed record VideoReferenceRow(long ImageId, string FileName, VideoReferenceRole Role, bool Nsfw);

public sealed record ReferencedByRow(long AssetId, string FileName, string Type, VideoReferenceRole Role);

public enum LoraWriteStatus
{
    Saved,
    NotFound,
    DuplicateName,
    DuplicateModel,
    DuplicateVersion,
    NotManual,
    RepeatedVersion,
    RepeatedFilename
}

public sealed record VersionChip(long Id, string Name, bool Nsfw, bool Matched);

public sealed record RecipeVersionWrite(
    string DisplayName,
    string Filename,
    string Prompt,
    string Comment,
    string BaseModel,
    string DownloadUrl,
    string VersionName,
    long CivitaiVersionId,
    bool Nsfw,
    byte[]? Thumbnail,
    string? ThumbnailContentType,
    IReadOnlyList<ModelResolution> Resolutions);

public sealed record RecipeBatchResult(LoraWriteStatus Status, IReadOnlyList<long> Ids);

public readonly record struct LoraWriteResult(LoraWriteStatus Status, long Id);

public sealed record ModelResolution(int Width, int Height);

public sealed record ModelRecord(
    long Id,
    string DisplayName,
    string Filename,
    string BaseModel,
    string DownloadUrl,
    string Comment,
    IReadOnlyList<ModelResolution> Resolutions,
    string? ThumbnailContentType,
    byte[]? Thumbnail,
    bool Nsfw,
    long? CivitaiModelId,
    long? CivitaiVersionId,
    string VersionName,
    long GroupId,
    bool EntityNsfw,
    IReadOnlyList<VersionChip> Versions);

public sealed record LoraRecord(
    long Id,
    string DisplayName,
    string Filename,
    string Prompt,
    string Comment,
    string BaseModel,
    string DownloadUrl,
    bool Nsfw,
    string? ThumbnailContentType,
    byte[]? Thumbnail,
    long? CivitaiModelId,
    long? CivitaiVersionId,
    string VersionName,
    long GroupId,
    bool EntityNsfw,
    IReadOnlyList<VersionChip> Versions);

public sealed partial class ScribeDatabase
{
    public const int PageSize = 50;

    private readonly string _databasePath;
    private readonly string _connectionString;
    private SeaweedStore? _store;
    private string? _vacuumMarkerPath;
    private ILogger? _log;

    public ScribeDatabase(string databasePath)
    {
        _databasePath = databasePath;
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        };
        _connectionString = builder.ConnectionString;
    }

    /// <summary>
    /// Total size of asset bytes stored on the Seaweed volume, as decimal gigabytes with one decimal.
    /// </summary>
    public string AssetVolumeSizeLabel => FormatDecimalGigabytes(AssetVolumeBytes());

    /// <summary>
    /// Size of the .db file only, as decimal gigabytes with one decimal (300 MB is 0.3 GB).
    /// </summary>
    public string DatabaseSizeLabel
    {
        get
        {
            var info = new FileInfo(_databasePath);
            var bytes = info.Exists ? info.Length : 0L;
            return FormatDecimalGigabytes(bytes);
        }
    }

    private static string FormatDecimalGigabytes(long bytes)
    {
        var gigabytes = bytes / 1_000_000_000d;
        return gigabytes.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB";
    }

    private long AssetVolumeBytes()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COALESCE(SUM(COALESCE(SizeBytes, 0)), 0)
            FROM Files
            WHERE VolumeFid IS NOT NULL AND VolumeFid != ''
            """;
        var value = command.ExecuteScalar();
        return value switch
        {
            long size => size,
            int size => size,
            null or DBNull => 0L,
            _ => Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture)
        };
    }

    public void UseSeaweed(SeaweedStore store, string vacuumMarkerPath, ILogger logger)
    {
        _store = store;
        _vacuumMarkerPath = vacuumMarkerPath;
        _log = logger;
    }

    public void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using (var files = connection.CreateCommand())
        {
            files.CommandText = """
                CREATE TABLE IF NOT EXISTS Files (
                    Id INTEGER PRIMARY KEY,
                    FileName TEXT NOT NULL,
                    ContentType TEXT NOT NULL,
                    Content BLOB NOT NULL
                );
                """;
            files.ExecuteNonQuery();
        }

        using (var loras = connection.CreateCommand())
        {
            loras.CommandText = """
                CREATE TABLE IF NOT EXISTS Loras (
                    Id INTEGER PRIMARY KEY,
                    DisplayName TEXT NOT NULL,
                    Filename TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    Thumbnail BLOB NULL,
                    ThumbnailContentType TEXT NULL,
                    Prompt TEXT NOT NULL,
                    BaseModel TEXT NOT NULL,
                    DownloadUrl TEXT NOT NULL DEFAULT '',
                    Nsfw INTEGER NOT NULL DEFAULT 0,
                    CivitAIModelId INTEGER NULL,
                    CivitAIVersionId INTEGER NULL,
                    CivitAIVersionName TEXT NULL,
                    VersionGroupId INTEGER NULL
                );
                """;
            loras.ExecuteNonQuery();
        }

        using (var models = connection.CreateCommand())
        {
            models.CommandText = """
                CREATE TABLE IF NOT EXISTS Models (
                    Id INTEGER PRIMARY KEY,
                    DisplayName TEXT NOT NULL,
                    Filename TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    BaseModel TEXT NOT NULL DEFAULT '',
                    DownloadUrl TEXT NOT NULL DEFAULT '',
                    Thumbnail BLOB NULL,
                    ThumbnailContentType TEXT NULL,
                    Nsfw INTEGER NOT NULL DEFAULT 0,
                    CivitAIModelId INTEGER NULL,
                    CivitAIVersionId INTEGER NULL,
                    CivitAIVersionName TEXT NULL,
                    VersionGroupId INTEGER NULL
                );
                """;
            models.ExecuteNonQuery();
        }

        using (var resolutions = connection.CreateCommand())
        {
            resolutions.CommandText = """
                CREATE TABLE IF NOT EXISTS ModelResolutions (
                    Id INTEGER PRIMARY KEY,
                    ModelId INTEGER NOT NULL REFERENCES Models(Id) ON DELETE CASCADE,
                    Width INTEGER NOT NULL,
                    Height INTEGER NOT NULL,
                    SortOrder INTEGER NOT NULL
                );
                """;
            resolutions.ExecuteNonQuery();
        }

        using (var references = connection.CreateCommand())
        {
            references.CommandText = """
                CREATE TABLE IF NOT EXISTS VideoReferences (
                    Id INTEGER PRIMARY KEY,
                    VideoId INTEGER NOT NULL REFERENCES Files(Id) ON DELETE CASCADE,
                    ImageId INTEGER NOT NULL REFERENCES Files(Id) ON DELETE CASCADE,
                    Role INTEGER NOT NULL,
                    SortOrder INTEGER NOT NULL
                );
                """;
            references.ExecuteNonQuery();
        }

        using (var referenceIndex = connection.CreateCommand())
        {
            referenceIndex.CommandText = "CREATE INDEX IF NOT EXISTS IX_VideoReferences_VideoId ON VideoReferences(VideoId)";
            referenceIndex.ExecuteNonQuery();
        }

        using (var referencedByIndex = connection.CreateCommand())
        {
            referencedByIndex.CommandText = "CREATE INDEX IF NOT EXISTS IX_VideoReferences_ImageId ON VideoReferences(ImageId)";
            referencedByIndex.ExecuteNonQuery();
        }

        AddColumnIfMissing(connection, "Files", "SizeBytes", "ALTER TABLE Files ADD COLUMN SizeBytes INTEGER NULL");
        AddColumnIfMissing(connection, "Files", "Nsfw", "ALTER TABLE Files ADD COLUMN Nsfw INTEGER NOT NULL DEFAULT 0");
        AddColumnIfMissing(connection, "Loras", "Nsfw", "ALTER TABLE Loras ADD COLUMN Nsfw INTEGER NOT NULL DEFAULT 0");
        AddColumnIfMissing(connection, "Models", "Thumbnail", "ALTER TABLE Models ADD COLUMN Thumbnail BLOB NULL");
        AddColumnIfMissing(connection, "Models", "ThumbnailContentType", "ALTER TABLE Models ADD COLUMN ThumbnailContentType TEXT NULL");
        AddColumnIfMissing(connection, "Loras", "DownloadUrl", "ALTER TABLE Loras ADD COLUMN DownloadUrl TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, "Models", "DownloadUrl", "ALTER TABLE Models ADD COLUMN DownloadUrl TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, "Files", "Comment", "ALTER TABLE Files ADD COLUMN Comment TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, "Files", "ContentHash", "ALTER TABLE Files ADD COLUMN ContentHash TEXT NULL");
        AddColumnIfMissing(connection, "Files", "VolumeFid", "ALTER TABLE Files ADD COLUMN VolumeFid TEXT NULL");
        AddColumnIfMissing(connection, "Loras", "Comment", "ALTER TABLE Loras ADD COLUMN Comment TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, "Models", "Comment", "ALTER TABLE Models ADD COLUMN Comment TEXT NOT NULL DEFAULT ''");
        RenameColumnIfPresent(connection, "Loras", "UniqueName", "Filename");
        RenameColumnIfPresent(connection, "Models", "UniqueName", "Filename");
        AddRecipeVersionSchema(connection);
        CreateTagTables(connection);
        DropRecipeTagTables(connection);
        MoveNsfwFromTextPayloads(connection);
        DropColumnIfPresent(connection, "Files", "CreatedAt");
        DropColumnIfPresent(connection, "Files", "Width");
        DropColumnIfPresent(connection, "Files", "Height");
        DropColumnIfPresent(connection, "Files", "SizeParsed");
        BackfillFileSizes(connection);
        BackfillContentHashes(connection);
        // Pixel size, Comfy flag, prompt text, and workflow names are a search index.
        // The old Files.Width and Files.Height columns stay dropped.
        AddColumnIfMissing(connection, "Files", "PixelWidth", "ALTER TABLE Files ADD COLUMN PixelWidth INTEGER NULL");
        AddColumnIfMissing(connection, "Files", "PixelHeight", "ALTER TABLE Files ADD COLUMN PixelHeight INTEGER NULL");
        AddColumnIfMissing(connection, "Files", "HasComfy", "ALTER TABLE Files ADD COLUMN HasComfy INTEGER NOT NULL DEFAULT 0");
        AddColumnIfMissing(connection, "Files", "SearchText", "ALTER TABLE Files ADD COLUMN SearchText TEXT NULL");
        CreateFileUseTable(connection);
        BackfillSearchIndex();

        using (var hashIndex = connection.CreateCommand())
        {
            hashIndex.CommandText = "CREATE INDEX IF NOT EXISTS IX_Files_ContentHash ON Files(ContentHash)";
            hashIndex.ExecuteNonQuery();
        }
    }

    public Task<long> SaveAsync(
        string fileName,
        string contentType,
        byte[] content,
        bool nsfw,
        CancellationToken cancellationToken)
    {
        return SaveWithReferencesAsync(fileName, contentType, content, nsfw, "", [], cancellationToken);
    }

    public async Task<long> SaveWithReferencesAsync(
        string fileName,
        string contentType,
        byte[] content,
        bool nsfw,
        string comment,
        IReadOnlyList<PendingVideoReference> references,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var uploaded = new List<string>();
        try
        {
            foreach (var reference in references)
            {
                if (reference.ImageId is long imageId)
                {
                    if (!await IsStoredImageAsync(connection, transaction, imageId, cancellationToken))
                        throw new VideoReferenceException("A reference must be an existing image.");
                }
                else if (reference.Content is null || reference.Content.Length == 0)
                {
                    throw new VideoReferenceException("A reference image is empty.");
                }
            }

            var mainImage = contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
            var mainMatch = await FindSameKindAsync(connection, transaction, ContentHashOf(content), mainImage, cancellationToken);
            if (mainMatch is long existingFile)
                throw new DuplicateAssetException(existingFile, reference: false);

            foreach (var reference in references)
            {
                if (reference.Content is not { Length: > 0 })
                    continue;

                var imageMatch = await FindSameKindAsync(connection, transaction, ContentHashOf(reference.Content), image: true, cancellationToken);
                if (imageMatch is long existingImage)
                    throw new DuplicateAssetException(existingImage, reference: true);
            }

            var videoId = await InsertFileAsync(connection, transaction, fileName, contentType, content, nsfw, comment, uploaded, cancellationToken);
            var insertedHashes = new Dictionary<string, long>(StringComparer.Ordinal);
            for (var index = 0; index < references.Count; index++)
            {
                var reference = references[index];
                long imageId;
                if (reference.ImageId is long selectedId)
                {
                    imageId = selectedId;
                }
                else
                {
                    var bytes = reference.Content ?? throw new VideoReferenceException("A reference image is empty.");
                    var hash = ContentHashOf(bytes);
                    if (!insertedHashes.TryGetValue(hash, out imageId))
                    {
                        imageId = await InsertFileAsync(
                            connection,
                            transaction,
                            reference.FileName,
                            reference.ContentType,
                            bytes,
                            nsfw,
                            "",
                            uploaded,
                            cancellationToken);
                        insertedHashes[hash] = imageId;
                    }
                }

                if (imageId == videoId)
                    throw new VideoReferenceException("A video cannot reference itself.");

                await InsertVideoReferenceAsync(connection, transaction, videoId, imageId, reference.Role, index, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return videoId;
        }
        catch
        {
            await DiscardUploadsAsync(uploaded);
            throw;
        }
    }

    public async Task<bool> UpdateFileAsync(
        long id,
        bool nsfw,
        string comment,
        IReadOnlyList<PendingVideoReference>? references,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var uploaded = new List<string>();
        try
        {
        string contentType;
        await using (var lookup = connection.CreateCommand())
        {
            lookup.Transaction = transaction;
            lookup.CommandText = "SELECT ContentType FROM Files WHERE Id = $id";
            lookup.Parameters.AddWithValue("$id", id);
            var value = await lookup.ExecuteScalarAsync(cancellationToken);
            if (value is not string stored)
                return false;

            contentType = stored;
        }

        var isVideo = contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase);
        if (references is not null)
        {
            if (!isVideo)
                throw new VideoReferenceException("References can only be added to a video.");

            foreach (var reference in references)
            {
                if (reference.ImageId is long imageId)
                {
                    if (imageId == id)
                        throw new VideoReferenceException("A video cannot reference itself.");
                    if (!await IsStoredImageAsync(connection, transaction, imageId, cancellationToken))
                        throw new VideoReferenceException("A reference must be an existing image.");
                }
                else if (reference.Content is null || reference.Content.Length == 0)
                {
                    throw new VideoReferenceException("A reference image is empty.");
                }
                else
                {
                    var imageMatch = await FindSameKindAsync(connection, transaction, ContentHashOf(reference.Content), image: true, cancellationToken);
                    if (imageMatch is long existingImage)
                        throw new DuplicateAssetException(existingImage, reference: true);
                }
            }
        }

        await using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = "UPDATE Files SET Nsfw = $nsfw, Comment = $comment WHERE Id = $id";
            update.Parameters.AddWithValue("$nsfw", nsfw ? 1 : 0);
            update.Parameters.AddWithValue("$comment", comment);
            update.Parameters.AddWithValue("$id", id);
            if (await update.ExecuteNonQueryAsync(cancellationToken) == 0)
                return false;
        }

        if (references is not null)
        {
            await using (var clear = connection.CreateCommand())
            {
                clear.Transaction = transaction;
                clear.CommandText = "DELETE FROM VideoReferences WHERE VideoId = $id";
                clear.Parameters.AddWithValue("$id", id);
                await clear.ExecuteNonQueryAsync(cancellationToken);
            }

            var insertedHashes = new Dictionary<string, long>(StringComparer.Ordinal);
            for (var index = 0; index < references.Count; index++)
            {
                var reference = references[index];
                long imageId;
                if (reference.ImageId is long selectedId)
                {
                    imageId = selectedId;
                }
                else
                {
                    var bytes = reference.Content ?? throw new VideoReferenceException("A reference image is empty.");
                    var hash = ContentHashOf(bytes);
                    if (!insertedHashes.TryGetValue(hash, out imageId))
                    {
                        imageId = await InsertFileAsync(
                            connection,
                            transaction,
                            reference.FileName,
                            reference.ContentType,
                            bytes,
                            nsfw,
                            "",
                            uploaded,
                            cancellationToken);
                        insertedHashes[hash] = imageId;
                    }
                }

                if (imageId == id)
                    throw new VideoReferenceException("A video cannot reference itself.");

                await InsertVideoReferenceAsync(connection, transaction, id, imageId, reference.Role, index, cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
        }
        catch
        {
            await DiscardUploadsAsync(uploaded);
            throw;
        }
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        string? fid;
        await using (var lookup = connection.CreateCommand())
        {
            lookup.CommandText = "SELECT VolumeFid FROM Files WHERE Id = $id";
            lookup.Parameters.AddWithValue("$id", id);
            var value = await lookup.ExecuteScalarAsync(cancellationToken);
            if (value is null)
                return false;

            fid = value is string text && text.Length > 0 ? text : null;
        }

        if (fid is not null)
        {
            if (_store is not { IsReady: true })
                throw new VolumeStorageException("Storage is not available, so the file was kept.");
            if (!await _store.DeleteAsync(fid, cancellationToken))
                throw new VolumeStorageException("The file could not be removed from storage, so it was kept.");
        }

        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Files WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<PagedResult<FileCardRecord>> ListAsync(
        string? type,
        string? search,
        int? width,
        int? height,
        string? loraName,
        string? modelName,
        string? tagName,
        bool hideNsfw,
        int page,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var filters = new StringBuilder();
        var parameters = new List<(string Name, object Value)>();
        AppendFileFilters(filters, parameters, type, search, width, height, loraName, modelName, tagName, hideNsfw);

        await using var count = connection.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM Files f WHERE 1 = 1" + filters;
        Bind(count, parameters);
        var total = (long)(await count.ExecuteScalarAsync(cancellationToken))!;
        var (resolved, offset) = ResolvePage(page, total);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT f.Id, f.SizeBytes, f.Nsfw, f.ContentType, f.Comment
            FROM Files f
            WHERE 1 = 1
            """ + filters + " ORDER BY f.Id DESC LIMIT $limit OFFSET $offset";
        Bind(command, parameters);
        command.Parameters.AddWithValue("$limit", PageSize);
        command.Parameters.AddWithValue("$offset", offset);

        var items = new List<FileCardRecord>();
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var contentType = ReadText(reader, 3);
                items.Add(new FileCardRecord(
                    reader.GetInt64(0),
                    ReadLong(reader, 1),
                    !reader.IsDBNull(2) && reader.GetInt64(2) != 0,
                    contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ? "video" : "image",
                    ReadText(reader, 4)));
            }
        }

        return new PagedResult<FileCardRecord>(items, resolved, PageSize, total);
    }

    public async Task<FileCardRecord?> FindCardAsync(long id, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, SizeBytes, Nsfw, ContentType, Comment FROM Files WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        var contentType = ReadText(reader, 3);
        return new FileCardRecord(
            reader.GetInt64(0),
            ReadLong(reader, 1),
            !reader.IsDBNull(2) && reader.GetInt64(2) != 0,
            contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ? "video" : "image",
            ReadText(reader, 4));
    }

    public async Task<IReadOnlyDictionary<long, IReadOnlyList<VideoReferenceRow>>> ListVideoReferencesAsync(
        IReadOnlyCollection<long> videoIds,
        bool hideNsfw,
        CancellationToken cancellationToken)
    {
        if (videoIds.Count == 0)
            return new Dictionary<long, IReadOnlyList<VideoReferenceRow>>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        var names = new string[videoIds.Count];
        var index = 0;
        foreach (var videoId in videoIds)
        {
            var name = "$video" + index;
            names[index] = name;
            command.Parameters.AddWithValue(name, videoId);
            index++;
        }

        var sql = new StringBuilder("""
            SELECT r.VideoId, r.ImageId, i.FileName, r.Role, i.Nsfw
            FROM VideoReferences r
            JOIN Files i ON i.Id = r.ImageId
            WHERE r.VideoId IN (
            """);
        sql.Append(string.Join(", ", names));
        sql.Append(')');
        if (hideNsfw)
            sql.Append(" AND i.Nsfw = 0");
        sql.Append(" ORDER BY r.SortOrder, r.Id");
        command.CommandText = sql.ToString();

        var grouped = new Dictionary<long, List<VideoReferenceRow>>();
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var videoId = reader.GetInt64(0);
                if (!grouped.TryGetValue(videoId, out var list))
                {
                    list = [];
                    grouped.Add(videoId, list);
                }

                var roleNumber = Convert.ToInt32(reader.GetInt64(3));
                var role = Enum.IsDefined(typeof(VideoReferenceRole), roleNumber)
                    ? (VideoReferenceRole)roleNumber
                    : VideoReferenceRole.Other;
                var nsfw = !reader.IsDBNull(4) && reader.GetInt64(4) != 0;
                list.Add(new VideoReferenceRow(reader.GetInt64(1), ReadText(reader, 2), role, nsfw));
            }
        }

        var published = new Dictionary<long, IReadOnlyList<VideoReferenceRow>>(grouped.Count);
        foreach (var pair in grouped)
            published.Add(pair.Key, pair.Value);
        return published;
    }

    public async Task<IReadOnlyDictionary<long, IReadOnlyList<ReferencedByRow>>> ListReferencedByAsync(
        IReadOnlyCollection<long> assetIds,
        bool hideNsfw,
        CancellationToken cancellationToken)
    {
        if (assetIds.Count == 0)
            return new Dictionary<long, IReadOnlyList<ReferencedByRow>>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        var names = new string[assetIds.Count];
        var index = 0;
        foreach (var assetId in assetIds)
        {
            var name = "$asset" + index;
            names[index] = name;
            command.Parameters.AddWithValue(name, assetId);
            index++;
        }

        var sql = new StringBuilder("""
            SELECT r.ImageId, r.VideoId, v.FileName, v.ContentType, r.Role
            FROM VideoReferences r
            JOIN Files v ON v.Id = r.VideoId
            WHERE r.ImageId IN (
            """);
        sql.Append(string.Join(", ", names));
        sql.Append(')');
        if (hideNsfw)
            sql.Append(" AND v.Nsfw = 0");
        sql.Append(" ORDER BY r.VideoId, r.SortOrder, r.Id");
        command.CommandText = sql.ToString();

        var grouped = new Dictionary<long, List<ReferencedByRow>>();
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var imageId = reader.GetInt64(0);
                if (!grouped.TryGetValue(imageId, out var list))
                {
                    list = [];
                    grouped.Add(imageId, list);
                }

                var contentType = ReadText(reader, 3);
                var type = contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ? "video" : "image";
                var roleNumber = Convert.ToInt32(reader.GetInt64(4));
                var role = Enum.IsDefined(typeof(VideoReferenceRole), roleNumber)
                    ? (VideoReferenceRole)roleNumber
                    : VideoReferenceRole.Other;
                list.Add(new ReferencedByRow(reader.GetInt64(1), ReadText(reader, 2), type, role));
            }
        }

        var published = new Dictionary<long, IReadOnlyList<ReferencedByRow>>(grouped.Count);
        foreach (var pair in grouped)
            published.Add(pair.Key, pair.Value);
        return published;
    }

    public async Task<StoredFile?> ReadFileAsync(long id, CancellationToken cancellationToken)
    {
        var located = await LocateFileAsync(id, cancellationToken);
        if (located is null)
            return null;

        var bytes = await LoadBytesAsync(located.VolumeFid, located.Content, cancellationToken);
        return new StoredFile(located.ContentType, bytes, located.FileName);
    }

    public async Task<StoredFileLocation?> LocateFileAsync(long id, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT ContentType, FileName, VolumeFid, Content FROM Files WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        var fid = ReadOptionalText(reader, 2);
        var content = fid is null ? (byte[])reader.GetValue(3) : null;
        return new StoredFileLocation(reader.GetString(0), reader.GetString(1), fid, content);
    }

    public async Task<IReadOnlyDictionary<long, StoredFile>> ReadFilesAsync(
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
            return new Dictionary<long, StoredFile>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        var parameters = new string[ids.Count];
        var index = 0;
        foreach (var id in ids)
        {
            var parameter = "$id" + index;
            parameters[index] = parameter;
            command.Parameters.AddWithValue(parameter, id);
            index++;
        }

        command.CommandText = """
            SELECT Id, ContentType, FileName, VolumeFid,
                   CASE WHEN VolumeFid IS NULL OR VolumeFid = '' THEN Content ELSE x'' END
            FROM Files
            WHERE Id IN (
            """ + string.Join(", ", parameters) + ")";
        var rows = new List<(long Id, string ContentType, string FileName, string? Fid, byte[] Sqlite)>();
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var fid = ReadOptionalText(reader, 3);
                var sqlite = fid is null ? (byte[])reader.GetValue(4) : [];
                rows.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2), fid, sqlite));
            }
        }

        var files = new Dictionary<long, StoredFile>(rows.Count);
        foreach (var row in rows)
        {
            var bytes = await LoadBytesAsync(row.Fid, row.Sqlite, cancellationToken);
            files.Add(row.Id, new StoredFile(row.ContentType, bytes, row.FileName));
        }

        return files;
    }

    public async Task<TabTotals> CountFilesAsync(bool hideNsfw, CancellationToken cancellationToken)
    {
        var values = await ReadNumbersAsync(hideNsfw
            ? """
            SELECT
                COALESCE(SUM(CASE WHEN Nsfw = 0 THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN Nsfw != 0 THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN Nsfw = 0 AND ContentType LIKE 'video/%' THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN Nsfw = 0 AND ContentType NOT LIKE 'video/%' THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN Nsfw = 0 THEN COALESCE(SizeBytes, length(Content)) ELSE 0 END), 0)
            FROM Files
            """
            : """
            SELECT
                COUNT(*),
                COALESCE(SUM(CASE WHEN Nsfw != 0 THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN ContentType LIKE 'video/%' THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN ContentType NOT LIKE 'video/%' THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(COALESCE(SizeBytes, length(Content))), 0)
            FROM Files
            """, cancellationToken);
        return new TabTotals(values[0], values[1], values[2], values[3], values[4]);
    }

    public Task<TabTotals> CountLorasAsync(bool hideNsfw, CancellationToken cancellationToken)
    {
        return CountRecipeAsync("Loras", hideNsfw, cancellationToken);
    }

    public Task<TabTotals> CountModelsAsync(bool hideNsfw, CancellationToken cancellationToken)
    {
        return CountRecipeAsync("Models", hideNsfw, cancellationToken);
    }

    public async Task ForEachFileBodyAsync(Action<long, byte[]> visit, CancellationToken cancellationToken, bool hideNsfw = false)
    {
        var rows = new List<(long Id, string? Fid)>();
        await using (var connection = new SqliteConnection(_connectionString))
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = hideNsfw
                ? "SELECT Id, VolumeFid FROM Files WHERE Nsfw = 0"
                : "SELECT Id, VolumeFid FROM Files";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                rows.Add((reader.GetInt64(0), ReadOptionalText(reader, 1)));
        }

        foreach (var row in rows)
        {
            byte[] bytes;
            if (row.Fid is null)
            {
                await using var connection = new SqliteConnection(_connectionString);
                await connection.OpenAsync(cancellationToken);
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT Content FROM Files WHERE Id = $id";
                command.Parameters.AddWithValue("$id", row.Id);
                bytes = await command.ExecuteScalarAsync(cancellationToken) as byte[] ?? [];
            }
            else
            {
                bytes = await LoadBytesAsync(row.Fid, null, cancellationToken);
            }

            visit(row.Id, bytes);
        }
    }

    public async Task<bool> IsNsfwAsync(string table, long id, CancellationToken cancellationToken)
    {
        if (table is not ("Files" or "Loras" or "Models"))
            throw new ArgumentOutOfRangeException(nameof(table));

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = table is "Loras" or "Models"
            ? "SELECT MAX(member.Nsfw) FROM " + table + " AS member WHERE COALESCE(member.VersionGroupId, member.Id) = (SELECT COALESCE(VersionGroupId, Id) FROM " + table + " WHERE Id = $id)"
            : "SELECT Nsfw FROM " + table + " WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is not null and not DBNull && Convert.ToInt64(value) != 0;
    }

    public async Task<IReadOnlyDictionary<string, long>> LoraIdsByFilenameAsync(bool hideNsfw, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = hideNsfw
            ? """
            SELECT row.Id, row.Filename
            FROM Loras AS row
            WHERE NOT EXISTS (
                SELECT 1
                FROM Loras AS member
                WHERE COALESCE(member.VersionGroupId, member.Id) = COALESCE(row.VersionGroupId, row.Id)
                  AND member.Nsfw != 0)
            """
            : "SELECT Id, Filename FROM Loras";
        var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var name = ReadText(reader, 1).Trim();
            if (name.Length > 0)
                map.TryAdd(name, reader.GetInt64(0));
        }

        return map;
    }

    public async Task<IReadOnlyList<string>> ListLoraFilenamesAsync(bool hideNsfw, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = hideNsfw
            ? """
            SELECT row.Filename
            FROM Loras AS row
            WHERE NOT EXISTS (
                SELECT 1
                FROM Loras AS member
                WHERE COALESCE(member.VersionGroupId, member.Id) = COALESCE(row.VersionGroupId, row.Id)
                  AND member.Nsfw != 0)
            ORDER BY row.Filename COLLATE NOCASE
            """
            : """
            SELECT Filename
            FROM Loras
            ORDER BY Filename COLLATE NOCASE
            """;

        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var name = ReadText(reader, 0).Trim();
            if (name.Length == 0 || !seen.Add(name))
                continue;

            names.Add(name);
        }

        return names;
    }

    public async Task<PagedResult<LoraRecord>> ListLorasAsync(string? search, bool hideNsfw, int page, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var pageResult = await PageGroupsAsync(connection, "Loras", search, hideNsfw, page, cancellationToken);
        var items = new List<LoraRecord>(pageResult.Groups.Count);
        foreach (var group in pageResult.Groups)
        {
            var record = await ReadLoraOnAsync(connection, group.SelectedId, cancellationToken);
            if (record is null)
                continue;

            items.Add(await WithLoraVersionsAsync(connection, record, group.EntityNsfw, search, cancellationToken));
        }

        return new PagedResult<LoraRecord>(items, pageResult.Page, PageSize, pageResult.Total);
    }

    public async Task<LoraRecord?> ReadLoraAsync(long id, string? search, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var record = await ReadLoraOnAsync(connection, id, cancellationToken);
        if (record is null)
            return null;

        return await WithLoraVersionsAsync(connection, record, null, search, cancellationToken);
    }

    public async Task<string?> ReadLoraPromptAsync(long id, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Prompt FROM Loras WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is string prompt ? prompt : null;
    }

    public async Task<StoredFile?> ReadLoraThumbnailAsync(long id, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT ThumbnailContentType, Thumbnail FROM Loras WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken) || reader.IsDBNull(0) || reader.IsDBNull(1))
            return null;

        var content = (byte[])reader.GetValue(1);
        if (content.Length == 0)
            return null;

        return new StoredFile(reader.GetString(0), content);
    }

    public async Task<LoraWriteResult> InsertLoraAsync(
        string displayName,
        string uniqueName,
        string prompt,
        string comment,
        string baseModel,
        string downloadUrl,
        bool nsfw,
        string versionName,
        byte[]? thumbnail,
        string? thumbnailContentType,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        if (await FilenameTakenAsync(connection, transaction, uniqueName, 0, cancellationToken))
            return new LoraWriteResult(LoraWriteStatus.DuplicateName, 0);

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Loras (DisplayName, Filename, Thumbnail, ThumbnailContentType, Prompt, Comment, BaseModel, DownloadUrl, Nsfw, CivitAIVersionName)
            VALUES ($displayName, $uniqueName, $thumbnail, $contentType, $prompt, $comment, $baseModel, $downloadUrl, $nsfw, $versionName);
            """;
        command.Parameters.AddWithValue("$displayName", displayName);
        command.Parameters.AddWithValue("$uniqueName", uniqueName);
        var hasThumbnail = thumbnail is { Length: > 0 } && !string.IsNullOrWhiteSpace(thumbnailContentType);
        var blob = command.Parameters.Add("$thumbnail", SqliteType.Blob);
        blob.Value = hasThumbnail ? thumbnail : DBNull.Value;
        command.Parameters.AddWithValue("$contentType", hasThumbnail ? thumbnailContentType : DBNull.Value);
        command.Parameters.AddWithValue("$prompt", prompt);
        command.Parameters.AddWithValue("$comment", comment);
        command.Parameters.AddWithValue("$baseModel", baseModel);
        command.Parameters.AddWithValue("$downloadUrl", downloadUrl);
        command.Parameters.AddWithValue("$nsfw", nsfw ? 1 : 0);
        command.Parameters.AddWithValue("$versionName", string.IsNullOrWhiteSpace(versionName) ? DBNull.Value : versionName);
        await command.ExecuteNonQueryAsync(cancellationToken);
        command.Parameters.Clear();
        command.CommandText = "SELECT last_insert_rowid();";
        var id = (long)(await command.ExecuteScalarAsync(cancellationToken))!;
        command.CommandText = "UPDATE Loras SET VersionGroupId = $id WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new LoraWriteResult(LoraWriteStatus.Saved, id);
    }

    public async Task<LoraWriteResult> UpdateLoraAsync(
        long id,
        string displayName,
        string uniqueName,
        string prompt,
        string comment,
        string baseModel,
        string downloadUrl,
        bool nsfw,
        string versionName,
        byte[]? thumbnail,
        string? thumbnailContentType,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        long? civitaiModelId;
        await using (var exists = connection.CreateCommand())
        {
            exists.Transaction = transaction;
            exists.CommandText = "SELECT CivitAIModelId FROM Loras WHERE Id = $id";
            exists.Parameters.AddWithValue("$id", id);
            var marker = await exists.ExecuteScalarAsync(cancellationToken);
            if (marker is null)
                return new LoraWriteResult(LoraWriteStatus.NotFound, id);

            civitaiModelId = marker is DBNull ? null : Convert.ToInt64(marker);
        }

        if (civitaiModelId is not null)
        {
            await using var nsfwOnly = connection.CreateCommand();
            nsfwOnly.Transaction = transaction;
            nsfwOnly.CommandText = "UPDATE Loras SET Nsfw = $nsfw WHERE Id = $id";
            nsfwOnly.Parameters.AddWithValue("$nsfw", nsfw ? 1 : 0);
            nsfwOnly.Parameters.AddWithValue("$id", id);
            await nsfwOnly.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new LoraWriteResult(LoraWriteStatus.Saved, id);
        }

        if (await FilenameTakenAsync(connection, transaction, uniqueName, id, cancellationToken))
            return new LoraWriteResult(LoraWriteStatus.DuplicateName, id);

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE Loras
                SET DisplayName = $displayName,
                    Filename = $uniqueName,
                    Prompt = $prompt,
                    Comment = $comment,
                    BaseModel = $baseModel,
                    DownloadUrl = $downloadUrl,
                    Nsfw = $nsfw,
                    CivitAIVersionName = $versionName
                WHERE Id = $id
                """;
            command.Parameters.AddWithValue("$displayName", displayName);
            command.Parameters.AddWithValue("$uniqueName", uniqueName);
            command.Parameters.AddWithValue("$prompt", prompt);
            command.Parameters.AddWithValue("$comment", comment);
            command.Parameters.AddWithValue("$baseModel", baseModel);
            command.Parameters.AddWithValue("$downloadUrl", downloadUrl);
            command.Parameters.AddWithValue("$nsfw", nsfw ? 1 : 0);
            command.Parameters.AddWithValue("$versionName", string.IsNullOrWhiteSpace(versionName) ? DBNull.Value : versionName);
            command.Parameters.AddWithValue("$id", id);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        if (thumbnail is not null && thumbnailContentType is not null)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE Loras
                SET Thumbnail = $thumbnail, ThumbnailContentType = $contentType
                WHERE Id = $id
                """;
            var blob = command.Parameters.Add("$thumbnail", SqliteType.Blob);
            blob.Value = thumbnail;
            command.Parameters.AddWithValue("$contentType", thumbnailContentType);
            command.Parameters.AddWithValue("$id", id);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new LoraWriteResult(LoraWriteStatus.Saved, id);
    }

    public Task<IReadOnlyList<long>> DeleteLoraAsync(long id, CancellationToken cancellationToken)
    {
        return DeleteRecipeGroupAsync("Loras", id, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, long>> ModelIdsByFilenameAsync(bool hideNsfw, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = hideNsfw
            ? """
            SELECT row.Id, row.Filename
            FROM Models AS row
            WHERE NOT EXISTS (
                SELECT 1
                FROM Models AS member
                WHERE COALESCE(member.VersionGroupId, member.Id) = COALESCE(row.VersionGroupId, row.Id)
                  AND member.Nsfw != 0)
            """
            : "SELECT Id, Filename FROM Models";
        var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var name = ReadText(reader, 1).Trim();
            if (name.Length > 0)
                map.TryAdd(name, reader.GetInt64(0));
        }

        return map;
    }

    public async Task<IReadOnlyList<string>> ListModelFilenamesAsync(bool hideNsfw, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = hideNsfw
            ? """
            SELECT row.Filename
            FROM Models AS row
            WHERE NOT EXISTS (
                SELECT 1
                FROM Models AS member
                WHERE COALESCE(member.VersionGroupId, member.Id) = COALESCE(row.VersionGroupId, row.Id)
                  AND member.Nsfw != 0)
            ORDER BY row.Filename COLLATE NOCASE
            """
            : """
            SELECT Filename
            FROM Models
            ORDER BY Filename COLLATE NOCASE
            """;

        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var name = ReadText(reader, 0).Trim();
            if (name.Length == 0 || !seen.Add(name))
                continue;

            names.Add(name);
        }

        return names;
    }

    public async Task<PagedResult<ModelRecord>> ListModelsAsync(string? search, bool hideNsfw, int page, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var pageResult = await PageGroupsAsync(connection, "Models", search, hideNsfw, page, cancellationToken);
        var items = new List<ModelRecord>(pageResult.Groups.Count);
        foreach (var group in pageResult.Groups)
        {
            var record = await ReadModelOnAsync(connection, group.SelectedId, cancellationToken);
            if (record is null)
                continue;

            items.Add(await WithModelVersionsAsync(connection, record, group.EntityNsfw, search, cancellationToken));
        }

        return new PagedResult<ModelRecord>(items, pageResult.Page, PageSize, pageResult.Total);
    }

    public async Task<ModelRecord?> ReadModelAsync(long id, string? search, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var record = await ReadModelOnAsync(connection, id, cancellationToken);
        if (record is null)
            return null;

        return await WithModelVersionsAsync(connection, record, null, search, cancellationToken);
    }

    public async Task<StoredFile?> ReadModelThumbnailAsync(long id, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT ThumbnailContentType, Thumbnail FROM Models WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken) || reader.IsDBNull(0) || reader.IsDBNull(1))
            return null;

        var content = (byte[])reader.GetValue(1);
        if (content.Length == 0)
            return null;

        return new StoredFile(reader.GetString(0), content);
    }

    public async Task<LoraWriteResult> InsertModelAsync(
        string displayName,
        string uniqueName,
        string baseModel,
        string downloadUrl,
        string comment,
        bool nsfw,
        string versionName,
        IReadOnlyList<ModelResolution> resolutions,
        byte[]? thumbnail,
        string? thumbnailContentType,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        if (await ModelNameTakenAsync(connection, transaction, uniqueName, 0, cancellationToken))
            return new LoraWriteResult(LoraWriteStatus.DuplicateName, 0);

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Models (DisplayName, Filename, BaseModel, DownloadUrl, Comment, Thumbnail, ThumbnailContentType, Nsfw, CivitAIVersionName)
            VALUES ($displayName, $uniqueName, $baseModel, $downloadUrl, $comment, $thumbnail, $contentType, $nsfw, $versionName);
            """;
        command.Parameters.AddWithValue("$displayName", displayName);
        command.Parameters.AddWithValue("$uniqueName", uniqueName);
        command.Parameters.AddWithValue("$baseModel", baseModel);
        command.Parameters.AddWithValue("$downloadUrl", downloadUrl);
        command.Parameters.AddWithValue("$comment", comment);
        command.Parameters.AddWithValue("$nsfw", nsfw ? 1 : 0);
        command.Parameters.AddWithValue("$versionName", string.IsNullOrWhiteSpace(versionName) ? DBNull.Value : versionName);
        var blob = command.Parameters.Add("$thumbnail", SqliteType.Blob);
        blob.Value = thumbnail is { Length: > 0 } ? thumbnail : DBNull.Value;
        command.Parameters.AddWithValue("$contentType", string.IsNullOrWhiteSpace(thumbnailContentType) ? DBNull.Value : thumbnailContentType);
        await command.ExecuteNonQueryAsync(cancellationToken);
        command.Parameters.Clear();
        command.CommandText = "SELECT last_insert_rowid();";
        var id = (long)(await command.ExecuteScalarAsync(cancellationToken))!;
        command.Parameters.Clear();
        command.CommandText = "UPDATE Models SET VersionGroupId = $id WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync(cancellationToken);
        await InsertResolutionsAsync(connection, transaction, id, resolutions, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new LoraWriteResult(LoraWriteStatus.Saved, id);
    }

    public async Task<LoraWriteResult> UpdateModelAsync(
        long id,
        string displayName,
        string uniqueName,
        string baseModel,
        string downloadUrl,
        string comment,
        bool nsfw,
        string versionName,
        IReadOnlyList<ModelResolution> resolutions,
        byte[]? thumbnail,
        string? thumbnailContentType,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        long? civitaiModelId;
        await using (var exists = connection.CreateCommand())
        {
            exists.Transaction = transaction;
            exists.CommandText = "SELECT CivitAIModelId FROM Models WHERE Id = $id";
            exists.Parameters.AddWithValue("$id", id);
            var marker = await exists.ExecuteScalarAsync(cancellationToken);
            if (marker is null)
                return new LoraWriteResult(LoraWriteStatus.NotFound, id);

            civitaiModelId = marker is DBNull ? null : Convert.ToInt64(marker);
        }

        if (civitaiModelId is not null)
        {
            await using var nsfwOnly = connection.CreateCommand();
            nsfwOnly.Transaction = transaction;
            nsfwOnly.CommandText = "UPDATE Models SET Nsfw = $nsfw WHERE Id = $id";
            nsfwOnly.Parameters.AddWithValue("$nsfw", nsfw ? 1 : 0);
            nsfwOnly.Parameters.AddWithValue("$id", id);
            await nsfwOnly.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new LoraWriteResult(LoraWriteStatus.Saved, id);
        }

        if (await ModelNameTakenAsync(connection, transaction, uniqueName, id, cancellationToken))
            return new LoraWriteResult(LoraWriteStatus.DuplicateName, id);

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE Models
                SET DisplayName = $displayName,
                    Filename = $uniqueName,
                    BaseModel = $baseModel,
                    DownloadUrl = $downloadUrl,
                    Comment = $comment,
                    Nsfw = $nsfw,
                    CivitAIVersionName = $versionName
                WHERE Id = $id
                """;
            command.Parameters.AddWithValue("$displayName", displayName);
            command.Parameters.AddWithValue("$uniqueName", uniqueName);
            command.Parameters.AddWithValue("$baseModel", baseModel);
            command.Parameters.AddWithValue("$downloadUrl", downloadUrl);
            command.Parameters.AddWithValue("$comment", comment);
            command.Parameters.AddWithValue("$nsfw", nsfw ? 1 : 0);
            command.Parameters.AddWithValue("$versionName", string.IsNullOrWhiteSpace(versionName) ? DBNull.Value : versionName);
            command.Parameters.AddWithValue("$id", id);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "DELETE FROM ModelResolutions WHERE ModelId = $id";
            clear.Parameters.AddWithValue("$id", id);
            await clear.ExecuteNonQueryAsync(cancellationToken);
        }

        await InsertResolutionsAsync(connection, transaction, id, resolutions, cancellationToken);
        if (thumbnail is { Length: > 0 } && !string.IsNullOrWhiteSpace(thumbnailContentType))
        {
            await using var image = connection.CreateCommand();
            image.Transaction = transaction;
            image.CommandText = """
                UPDATE Models
                SET Thumbnail = $thumbnail, ThumbnailContentType = $contentType
                WHERE Id = $id
                """;
            var blob = image.Parameters.Add("$thumbnail", SqliteType.Blob);
            blob.Value = thumbnail;
            image.Parameters.AddWithValue("$contentType", thumbnailContentType);
            image.Parameters.AddWithValue("$id", id);
            await image.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new LoraWriteResult(LoraWriteStatus.Saved, id);
    }

    public Task<IReadOnlyList<long>> DeleteModelAsync(long id, CancellationToken cancellationToken)
    {
        return DeleteRecipeGroupAsync("Models", id, cancellationToken);
    }

    private static async Task InsertResolutionsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long modelId,
        IReadOnlyList<ModelResolution> resolutions,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < resolutions.Count; index++)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO ModelResolutions (ModelId, Width, Height, SortOrder)
                VALUES ($modelId, $width, $height, $sortOrder)
                """;
            command.Parameters.AddWithValue("$modelId", modelId);
            command.Parameters.AddWithValue("$width", resolutions[index].Width);
            command.Parameters.AddWithValue("$height", resolutions[index].Height);
            command.Parameters.AddWithValue("$sortOrder", index);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task<Dictionary<long, List<ModelResolution>>> ReadResolutionsAsync(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        IReadOnlyList<long> modelIds,
        CancellationToken cancellationToken)
    {
        var map = new Dictionary<long, List<ModelResolution>>();
        if (modelIds.Count == 0)
            return map;

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var names = new string[modelIds.Count];
        for (var index = 0; index < modelIds.Count; index++)
        {
            names[index] = "$model" + index;
            command.Parameters.AddWithValue(names[index], modelIds[index]);
        }

        command.CommandText = """
            SELECT ModelId, Width, Height
            FROM ModelResolutions
            WHERE ModelId IN (
            """ + string.Join(", ", names) + """
            )
            ORDER BY SortOrder, Id
            """;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var modelId = reader.GetInt64(0);
            if (!map.TryGetValue(modelId, out var pairs))
            {
                pairs = [];
                map.Add(modelId, pairs);
            }

            pairs.Add(new ModelResolution(reader.GetInt32(1), reader.GetInt32(2)));
        }

        return map;
    }

    private static async Task<bool> ModelNameTakenAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string uniqueName,
        long exceptId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT 1
            FROM Models
            WHERE Filename = $uniqueName COLLATE NOCASE AND Id <> $exceptId
            """;
        command.Parameters.AddWithValue("$uniqueName", uniqueName);
        command.Parameters.AddWithValue("$exceptId", exceptId);
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    private static LoraRecord ReadLoraRecord(SqliteDataReader reader)
    {
        var id = reader.GetInt64(0);
        var nsfw = !reader.IsDBNull(5) && reader.GetInt64(5) != 0;
        return new LoraRecord(
            id,
            ReadText(reader, 1),
            ReadText(reader, 2),
            ReadText(reader, 3),
            ReadText(reader, 9),
            ReadText(reader, 4),
            ReadText(reader, 8),
            nsfw,
            reader.IsDBNull(6) ? null : reader.GetString(6),
            reader.IsDBNull(7) ? null : (byte[])reader.GetValue(7),
            reader.IsDBNull(10) ? null : reader.GetInt64(10),
            reader.IsDBNull(11) ? null : reader.GetInt64(11),
            reader.IsDBNull(12) ? "" : reader.GetString(12),
            reader.IsDBNull(13) ? id : reader.GetInt64(13),
            nsfw,
            []);
    }

    private static async Task<bool> FilenameTakenAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string uniqueName,
        long exceptId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT 1
            FROM Loras
            WHERE Filename = $uniqueName COLLATE NOCASE AND Id <> $exceptId
            """;
        command.Parameters.AddWithValue("$uniqueName", uniqueName);
        command.Parameters.AddWithValue("$exceptId", exceptId);
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    public async Task MigrateVolumesAsync(CancellationToken cancellationToken)
    {
        if (_store is not { IsReady: true })
            return;

        var ids = new List<long>();
        await using (var connection = new SqliteConnection(_connectionString))
        {
            await connection.OpenAsync(cancellationToken);
            await using var list = connection.CreateCommand();
            list.CommandText = """
                SELECT Id
                FROM Files
                WHERE (VolumeFid IS NULL OR VolumeFid = '') AND length(Content) > 0
                ORDER BY Id
                """;
            await using var reader = await list.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                ids.Add(reader.GetInt64(0));
        }

        _log?.LogInformation("SeaweedFS is copying {Count} files out of the library database.", ids.Count);
        var cleared = 0;
        foreach (var id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await MigrateOneAsync(id, cancellationToken))
                cleared++;
        }

        var pending = await CountPendingVolumesAsync(cancellationToken);
        if (pending > 0)
        {
            if (cleared > 0)
                DeleteVacuumMarker();
            _log?.LogWarning("SeaweedFS copied {Cleared} files. {Pending} files still have their bytes in the library database.", cleared, pending);
            return;
        }

        if (cleared == 0 && _vacuumMarkerPath is not null && File.Exists(_vacuumMarkerPath))
            return;

        var compacted = false;
        try
        {
            SqliteConnection.ClearAllPools();
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var vacuum = connection.CreateCommand();
            vacuum.CommandText = "VACUUM";
            await vacuum.ExecuteNonQueryAsync(cancellationToken);
            compacted = true;
        }
        catch (SqliteException exception) when (exception.SqliteExtendedErrorCode == 1546)
        {
            // Windows can refuse SQLite's truncate after VACUUM has already rewritten the file. The bytes past the header page count are not part of the database.
            compacted = ShrinkToHeaderSize();
            if (!compacted)
                _log?.LogWarning(exception, "SeaweedFS copied the files, and the database vacuum did not finish.");
        }
        catch (Exception exception)
        {
            _log?.LogWarning(exception, "SeaweedFS copied the files, and the database vacuum did not finish.");
        }

        if (!compacted || _vacuumMarkerPath is null)
            return;

        var directory = Path.GetDirectoryName(_vacuumMarkerPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(_vacuumMarkerPath, "ok", cancellationToken);
        _log?.LogInformation("SeaweedFS finished copying files and compacted the library database.");
    }

    private bool ShrinkToHeaderSize()
    {
        try
        {
            SqliteConnection.ClearAllPools();
            long pages;
            long pageSize;
            using (var connection = new SqliteConnection(_connectionString))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "PRAGMA page_count";
                pages = (long)command.ExecuteScalar()!;
                command.CommandText = "PRAGMA page_size";
                pageSize = (long)command.ExecuteScalar()!;
            }

            var expected = pages * pageSize;
            if (expected <= 0 || new FileInfo(_databasePath).Length <= expected)
                return false;

            SqliteConnection.ClearAllPools();
            using (var stream = new FileStream(_databasePath, FileMode.Open, FileAccess.Write, FileShare.None))
                stream.SetLength(expected);

            using var check = new SqliteConnection(_connectionString);
            check.Open();
            using var integrity = check.CreateCommand();
            integrity.CommandText = "PRAGMA integrity_check";
            return string.Equals(integrity.ExecuteScalar()?.ToString(), "ok", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (exception is IOException or SqliteException or UnauthorizedAccessException)
        {
            _log?.LogWarning(exception, "SeaweedFS copied the files, and the database vacuum did not finish.");
            return false;
        }
    }

    private async Task<bool> MigrateOneAsync(long id, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            string? uploaded = null;
            try
            {
                byte[] content;
                string hash;
                string contentType;
                await using (var connection = new SqliteConnection(_connectionString))
                {
                    await connection.OpenAsync(cancellationToken);
                    await using var read = connection.CreateCommand();
                    read.CommandText = "SELECT Content, ContentHash, ContentType, VolumeFid FROM Files WHERE Id = $id";
                    read.Parameters.AddWithValue("$id", id);
                    await using var reader = await read.ExecuteReaderAsync(cancellationToken);
                    if (!await reader.ReadAsync(cancellationToken))
                        return false;
                    if (!reader.IsDBNull(3) && reader.GetString(3).Length > 0)
                        return false;

                    content = reader.IsDBNull(0) ? [] : (byte[])reader.GetValue(0);
                    if (content.Length == 0)
                        return false;

                    hash = reader.IsDBNull(1) || reader.GetString(1).Length == 0
                        ? ContentHashOf(content)
                        : reader.GetString(1);
                    contentType = reader.GetString(2);
                }

                uploaded = await _store!.UploadAsync(content, contentType, cancellationToken);
                var readBack = await _store.ReadAllAsync(uploaded, cancellationToken);
                if (readBack.LongLength != content.LongLength || !string.Equals(ContentHashOf(readBack), hash, StringComparison.OrdinalIgnoreCase))
                {
                    _log?.LogWarning("SeaweedFS readback did not match file {FileId}. The library copy was kept.", id);
                    await _store.DeleteAsync(uploaded, CancellationToken.None);
                    return false;
                }

                await using (var connection = new SqliteConnection(_connectionString))
                {
                    await connection.OpenAsync(cancellationToken);
                    await using var update = connection.CreateCommand();
                    update.CommandText = """
                        UPDATE Files
                        SET VolumeFid = $fid, Content = x''
                        WHERE Id = $id AND (VolumeFid IS NULL OR VolumeFid = '') AND length(Content) > 0
                        """;
                    update.Parameters.AddWithValue("$fid", uploaded);
                    update.Parameters.AddWithValue("$id", id);
                    if (await update.ExecuteNonQueryAsync(cancellationToken) != 1)
                    {
                        await _store.DeleteAsync(uploaded, CancellationToken.None);
                        return false;
                    }
                }

                _log?.LogInformation("SeaweedFS copied file {FileId}.", id);
                return true;
            }
            catch (SqliteException) when (attempt < 3)
            {
                await DeleteUploadedQuietlyAsync(uploaded);
                SqliteConnection.ClearAllPools();
                await Task.Delay(200 * attempt, cancellationToken);
            }
            catch (Exception exception)
            {
                _log?.LogWarning(exception, "SeaweedFS left file {FileId} in the library database.", id);
                await DeleteUploadedQuietlyAsync(uploaded);
                return false;
            }
        }
    }

    private async Task<long> CountPendingVolumesAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*)
            FROM Files
            WHERE (VolumeFid IS NULL OR VolumeFid = '') AND length(Content) > 0
            """;
        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private async Task<byte[]> LoadBytesAsync(string? fid, byte[]? sqlite, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(fid))
            return sqlite ?? [];
        if (_store is not { IsReady: true })
            throw new VolumeStorageException("Storage is not available.");

        return await _store.ReadAllAsync(fid, cancellationToken);
    }

    private async Task DiscardUploadsAsync(List<string> fids)
    {
        foreach (var fid in fids)
            await DeleteUploadedQuietlyAsync(fid);
    }

    private async Task DeleteUploadedQuietlyAsync(string? fid)
    {
        if (fid is null || _store is null)
            return;

        try
        {
            await _store.DeleteAsync(fid, CancellationToken.None);
        }
        catch (Exception exception)
        {
            _log?.LogWarning(exception, "A file that was not saved was left in storage.");
        }
    }

    private void DeleteVacuumMarker()
    {
        if (_vacuumMarkerPath is null || !File.Exists(_vacuumMarkerPath))
            return;

        try
        {
            File.Delete(_vacuumMarkerPath);
        }
        catch (IOException exception)
        {
            _log?.LogWarning(exception, "The database vacuum marker could not be removed.");
        }
    }

    private async Task<long> InsertFileAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string fileName,
        string contentType,
        byte[] content,
        bool nsfw,
        string comment,
        List<string> uploaded,
        CancellationToken cancellationToken)
    {
        string? fid = null;
        var stored = content;
        if (_store is { IsReady: true })
        {
            try
            {
                fid = await _store.UploadAsync(content, contentType, cancellationToken);
                uploaded.Add(fid);
                stored = [];
            }
            catch (Exception exception)
            {
                _log?.LogWarning(exception, "A new file was kept in the library database because storage did not accept the upload.");
                fid = null;
                stored = content;
            }
        }

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Files (FileName, ContentType, Content, SizeBytes, Nsfw, Comment, ContentHash, VolumeFid)
            VALUES ($fileName, $contentType, $content, $sizeBytes, $nsfw, $comment, $hash, $fid);
            """;
        command.Parameters.AddWithValue("$fileName", fileName);
        command.Parameters.AddWithValue("$contentType", contentType);
        var blob = command.Parameters.Add("$content", SqliteType.Blob);
        blob.Value = stored;
        command.Parameters.AddWithValue("$sizeBytes", content.LongLength);
        command.Parameters.AddWithValue("$nsfw", nsfw ? 1 : 0);
        command.Parameters.AddWithValue("$comment", comment ?? "");
        command.Parameters.AddWithValue("$hash", ContentHashOf(content));
        command.Parameters.AddWithValue("$fid", fid is null ? DBNull.Value : fid);
        await command.ExecuteNonQueryAsync(cancellationToken);

        command.Parameters.Clear();
        command.CommandText = "SELECT last_insert_rowid();";
        var id = (long)(await command.ExecuteScalarAsync(cancellationToken))!;
        WriteSearchIndex(connection, transaction, id, content);
        return id;
    }

    private static async Task<bool> IsStoredImageAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long id,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT ContentType FROM Files WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        if (value is not string contentType)
            return false;

        return contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
            && contentType.Length > "image/".Length;
    }

    private static async Task InsertVideoReferenceAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long videoId,
        long imageId,
        VideoReferenceRole role,
        int sortOrder,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO VideoReferences (VideoId, ImageId, Role, SortOrder)
            VALUES ($videoId, $imageId, $role, $sortOrder);
            """;
        command.Parameters.AddWithValue("$videoId", videoId);
        command.Parameters.AddWithValue("$imageId", imageId);
        command.Parameters.AddWithValue("$role", (int)role);
        command.Parameters.AddWithValue("$sortOrder", sortOrder);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void MoveNsfwFromTextPayloads(SqliteConnection connection)
    {
        if (!TableExists(connection, "TextPayloads"))
            return;

        AddColumnIfMissing(connection, "TextPayloads", "Nsfw", "ALTER TABLE TextPayloads ADD COLUMN Nsfw INTEGER NOT NULL DEFAULT 0");
        using (var copy = connection.CreateCommand())
        {
            copy.CommandText = """
                UPDATE Files
                SET Nsfw = COALESCE((
                    SELECT tp.Nsfw
                    FROM TextPayloads tp
                    WHERE tp.FileId = Files.Id
                    ORDER BY tp.Id DESC
                    LIMIT 1
                ), 0)
                """;
            copy.ExecuteNonQuery();
        }

        using var drop = connection.CreateCommand();
        drop.CommandText = "DROP TABLE TextPayloads";
        drop.ExecuteNonQuery();
    }

    private static bool TableExists(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = $name";
        command.Parameters.AddWithValue("$name", table);
        return command.ExecuteScalar() is not null;
    }

    private static void AddColumnIfMissing(SqliteConnection connection, string table, string column, string sql)
    {
        if (HasColumn(connection, table, column))
            return;

        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static void DropColumnIfPresent(SqliteConnection connection, string table, string column)
    {
        if (!HasColumn(connection, table, column))
            return;

        using var command = connection.CreateCommand();
        command.CommandText = "ALTER TABLE " + table + " DROP COLUMN " + column;
        command.ExecuteNonQuery();
    }

    private static void RenameColumnIfPresent(SqliteConnection connection, string table, string from, string to)
    {
        if (!HasColumn(connection, table, from) || HasColumn(connection, table, to))
            return;

        using var command = connection.CreateCommand();
        command.CommandText = "ALTER TABLE " + table + " RENAME COLUMN " + from + " TO " + to;
        command.ExecuteNonQuery();
    }

    private static bool HasColumn(SqliteConnection connection, string table, string column)
    {
        if (table is not ("Files" or "TextPayloads" or "Loras" or "Models"))
            throw new ArgumentOutOfRangeException(nameof(table));

        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA table_info('" + table + "')";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static void BackfillFileSizes(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Files SET SizeBytes = length(Content) WHERE SizeBytes IS NULL";
        command.ExecuteNonQuery();
    }

    private static void BackfillContentHashes(SqliteConnection connection)
    {
        var ids = new List<long>();
        using (var list = connection.CreateCommand())
        {
            list.CommandText = "SELECT Id FROM Files WHERE ContentHash IS NULL OR ContentHash = ''";
            using var reader = list.ExecuteReader();
            while (reader.Read())
                ids.Add(reader.GetInt64(0));
        }

        foreach (var id in ids)
        {
            byte[] content;
            using (var read = connection.CreateCommand())
            {
                read.CommandText = "SELECT Content FROM Files WHERE Id = $id";
                read.Parameters.AddWithValue("$id", id);
                content = read.ExecuteScalar() as byte[] ?? [];
            }

            using var update = connection.CreateCommand();
            update.CommandText = "UPDATE Files SET ContentHash = $hash WHERE Id = $id";
            update.Parameters.AddWithValue("$hash", ContentHashOf(content));
            update.Parameters.AddWithValue("$id", id);
            update.ExecuteNonQuery();
        }
    }

    private static string ContentHashOf(byte[] content)
    {
        return Convert.ToHexString(SHA256.HashData(content));
    }

    private static async Task<long?> FindSameKindAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string hash,
        bool image,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT Id
            FROM Files
            WHERE ContentHash = $hash AND ContentType LIKE $prefix
            ORDER BY Id
            LIMIT 1
            """;
        command.Parameters.AddWithValue("$hash", hash);
        command.Parameters.AddWithValue("$prefix", image ? "image/%" : "video/%");
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is long id ? id : null;
    }

    private static string ReadText(SqliteDataReader reader, int ordinal)
    {
        return reader.IsDBNull(ordinal) ? "" : reader.GetString(ordinal);
    }

    private static string? ReadOptionalText(SqliteDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
            return null;

        var text = reader.GetString(ordinal).Trim();
        return text.Length == 0 ? null : text;
    }

    private static byte[]? ReadBlob(SqliteDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
            return null;

        var content = (byte[])reader.GetValue(ordinal);
        return content.Length == 0 ? null : content;
    }

    private static long ReadLong(SqliteDataReader reader, int ordinal)
    {
        return reader.IsDBNull(ordinal) ? 0 : reader.GetInt64(ordinal);
    }

    private async Task<long[]> ReadNumbersAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return [];

        var values = new long[reader.FieldCount];
        for (var index = 0; index < reader.FieldCount; index++)
            values[index] = reader.IsDBNull(index) ? 0 : Convert.ToInt64(reader.GetValue(index));
        return values;
    }

    private static void CreateFileUseTable(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS FileUses (
                FileId INTEGER NOT NULL REFERENCES Files(Id) ON DELETE CASCADE,
                Kind TEXT NOT NULL,
                Name TEXT NOT NULL,
                PRIMARY KEY (FileId, Kind, Name)
            );
            CREATE INDEX IF NOT EXISTS IX_FileUses_Kind_Name ON FileUses(Kind, Name);
            """;
        command.ExecuteNonQuery();
    }

    private void BackfillSearchIndex()
    {
        var ids = new List<long>();
        using (var connection = new SqliteConnection(_connectionString))
        {
            connection.Open();
            using var list = connection.CreateCommand();
            list.CommandText = "SELECT Id FROM Files WHERE SearchText IS NULL";
            using var reader = list.ExecuteReader();
            while (reader.Read())
                ids.Add(reader.GetInt64(0));
        }

        foreach (var id in ids)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    using var connection = new SqliteConnection(_connectionString);
                    connection.Open();
                    byte[] content;
                    using (var read = connection.CreateCommand())
                    {
                        read.CommandText = "SELECT Content FROM Files WHERE Id = $id";
                        read.Parameters.AddWithValue("$id", id);
                        content = read.ExecuteScalar() as byte[] ?? [];
                    }

                    WriteSearchIndex(connection, null, id, content);
                    break;
                }
                catch (SqliteException) when (attempt < 3)
                {
                    SqliteConnection.ClearAllPools();
                    Thread.Sleep(200 * attempt);
                }
            }
        }
    }

    private static void WriteSearchIndex(SqliteConnection connection, SqliteTransaction? transaction, long fileId, byte[] content)
    {
        var parsed = ComfyMetadata.Parse(content);
        int? width = null;
        int? height = null;
        if (MediaInspector.TryGetPixelSize(content, out var parsedWidth, out var parsedHeight) && parsedWidth > 0 && parsedHeight > 0)
        {
            width = parsedWidth;
            height = parsedHeight;
        }

        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE Files
                SET PixelWidth = $width,
                    PixelHeight = $height,
                    HasComfy = $hasComfy,
                    SearchText = $search
                WHERE Id = $id
                """;
            update.Parameters.AddWithValue("$width", width.HasValue ? width.Value : DBNull.Value);
            update.Parameters.AddWithValue("$height", height.HasValue ? height.Value : DBNull.Value);
            update.Parameters.AddWithValue("$hasComfy", ComfyMetadata.HasComfyMetadata(content) ? 1 : 0);
            update.Parameters.AddWithValue("$search", PromptSearchText(parsed.Prompts));
            update.Parameters.AddWithValue("$id", fileId);
            update.ExecuteNonQuery();
        }

        using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "DELETE FROM FileUses WHERE FileId = $id";
            clear.Parameters.AddWithValue("$id", fileId);
            clear.ExecuteNonQuery();
        }

        foreach (var use in parsed.Loras)
            AddFileUse(connection, transaction, fileId, "lora", use.Name);
        foreach (var checkpoint in parsed.Checkpoints)
            AddFileUse(connection, transaction, fileId, "checkpoint", checkpoint.CkptName);
        foreach (var diffusion in parsed.DiffusionModels)
            AddFileUse(connection, transaction, fileId, "diffusion", diffusion.Name);
    }

    private static string PromptSearchText(ComfyMetadata.Prompts prompts)
    {
        var positive = prompts.Positive?.Trim() ?? "";
        var negative = prompts.Negative?.Trim() ?? "";
        if (positive.Length == 0)
            return negative;
        if (negative.Length == 0)
            return positive;
        return positive + "\n" + negative;
    }

    private static void AddFileUse(SqliteConnection connection, SqliteTransaction? transaction, long fileId, string kind, string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return;

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT OR IGNORE INTO FileUses (FileId, Kind, Name)
            VALUES ($fileId, $kind, $name)
            """;
        command.Parameters.AddWithValue("$fileId", fileId);
        command.Parameters.AddWithValue("$kind", kind);
        command.Parameters.AddWithValue("$name", trimmed);
        command.ExecuteNonQuery();
    }

    private static (int Page, long Offset) ResolvePage(int page, long total)
    {
        var pages = total <= 0 ? 1 : (total + PageSize - 1) / PageSize;
        if (page < 1)
            page = 1;
        if (page > pages)
            page = pages > int.MaxValue ? int.MaxValue : (int)pages;
        return (page, (long)(page - 1) * PageSize);
    }

    private static void Bind(SqliteCommand command, IReadOnlyList<(string Name, object Value)> parameters)
    {
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
    }

    private static void AppendFileFilters(
        StringBuilder sql,
        List<(string Name, object Value)> parameters,
        string? type,
        string? search,
        int? width,
        int? height,
        string? loraName,
        string? modelName,
        string? tagName,
        bool hideNsfw)
    {
        if (type is "image" or "video")
        {
            sql.Append(" AND f.ContentType COLLATE NOCASE LIKE $typePrefix");
            parameters.Add(("$typePrefix", type + "/%"));
        }

        if (hideNsfw)
            sql.Append(" AND f.Nsfw = 0");

        if (width is > 0)
        {
            sql.Append(" AND f.PixelWidth = $width");
            parameters.Add(("$width", width.Value));
        }

        if (height is > 0)
        {
            sql.Append(" AND f.PixelHeight = $height");
            parameters.Add(("$height", height.Value));
        }

        if (!string.IsNullOrWhiteSpace(tagName))
        {
            var tag = tagName.Trim();
            var builtin = tag.Equals("NSFW", StringComparison.OrdinalIgnoreCase)
                ? "f.Nsfw != 0"
                : tag.Equals("ComfyUI", StringComparison.OrdinalIgnoreCase)
                    ? "f.HasComfy != 0"
                    : null;
            if (builtin is null)
            {
                sql.Append("""
                     AND EXISTS (
                        SELECT 1
                        FROM FileTags AS link
                        JOIN Tags AS tag ON tag.Id = link.TagId
                        WHERE link.FileId = f.Id
                          AND tag.Name = $tag COLLATE NOCASE)
                    """);
            }
            else
            {
                sql.Append("""
                     AND (
                    """);
                sql.Append(builtin);
                sql.Append("""
                     OR EXISTS (
                        SELECT 1
                        FROM FileTags AS link
                        JOIN Tags AS tag ON tag.Id = link.TagId
                        WHERE link.FileId = f.Id
                          AND tag.Name = $tag COLLATE NOCASE))
                    """);
            }
            parameters.Add(("$tag", tag));
        }

        if (!string.IsNullOrWhiteSpace(loraName))
        {
            sql.Append("""
                 AND EXISTS (
                    SELECT 1
                    FROM FileUses AS use
                    WHERE use.FileId = f.Id
                      AND use.Kind = 'lora'
                      AND use.Name = $lora COLLATE NOCASE)
                """);
            parameters.Add(("$lora", loraName.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(modelName))
        {
            sql.Append("""
                 AND EXISTS (
                    SELECT 1
                    FROM FileUses AS use
                    WHERE use.FileId = f.Id
                      AND use.Kind IN ('checkpoint', 'diffusion')
                      AND use.Name = $model COLLATE NOCASE)
                """);
            parameters.Add(("$model", modelName.Trim()));
        }

        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (term is null)
            return;

        var compact = term.Replace(" ", "", StringComparison.Ordinal).Replace("×", "x", StringComparison.OrdinalIgnoreCase);
        sql.Append("""
             AND (
                f.FileName COLLATE NOCASE LIKE $search ESCAPE '\'
                OR f.Comment COLLATE NOCASE LIKE $search ESCAPE '\'
                OR IFNULL(f.SearchText, '') COLLATE NOCASE LIKE $search ESCAPE '\'
                OR EXISTS (
                    SELECT 1
                    FROM FileTags AS link
                    JOIN Tags AS tag ON tag.Id = link.TagId
                    WHERE link.FileId = f.Id
                      AND tag.Name COLLATE NOCASE LIKE $search ESCAPE '\')
                OR EXISTS (
                    SELECT 1
                    FROM FileUses AS use
                    WHERE use.FileId = f.Id
                      AND use.Name COLLATE NOCASE LIKE $search ESCAPE '\')
                OR ('image' LIKE $search ESCAPE '\' AND f.ContentType LIKE 'image/%')
                OR ('video' LIKE $search ESCAPE '\' AND f.ContentType LIKE 'video/%')
                OR (f.HasComfy = 1 AND 'comfyui' LIKE $search ESCAPE '\')
                OR (f.Nsfw = 1 AND 'nsfw' LIKE $search ESCAPE '\')
                OR (
                    f.PixelWidth IS NOT NULL
                    AND f.PixelHeight IS NOT NULL
                    AND (CAST(f.PixelWidth AS TEXT) || 'x' || CAST(f.PixelHeight AS TEXT)) LIKE $resolution ESCAPE '\'))
            """);
        parameters.Add(("$search", "%" + EscapeLike(term) + "%"));
        parameters.Add(("$resolution", "%" + EscapeLike(compact) + "%"));
    }

    private static string EscapeLike(string value)
    {
        return value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
    }
}
