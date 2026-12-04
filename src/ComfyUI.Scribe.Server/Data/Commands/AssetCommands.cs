using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using static ComfyUI.Scribe.Server.DataConstants;

namespace ComfyUI.Scribe.Server
{
    public sealed class AssetCommands
    {
        public const string AssetDirName = "assets";
        public const string ThumbnailDirName = "thumbnails";

        public const byte MaxFilesPerDir = 100;

        private readonly string _connectionString;
        private readonly ExiftoolWrapper _exiftoolWrapper;
        private readonly SeaweedFSClient _seaweedFSClient;
        private readonly ThumbnailGenerator _thumbnailGenerator;
        private readonly TagCommands _tagCommands;
        private readonly ILogger<AssetCommands> _logger;

        public AssetCommands(ScribeDBOptions options,
            ExiftoolWrapper exiftoolWrapper,
            SeaweedFSClient seaweedFSClient,
            ThumbnailGenerator thumbnailGenerator,
            TagCommands tagCommands,
            ILogger<AssetCommands> logger)
        {
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = options.DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true
            }.ConnectionString;

            _exiftoolWrapper = exiftoolWrapper;
            _seaweedFSClient = seaweedFSClient;
            _thumbnailGenerator = thumbnailGenerator;
            _tagCommands = tagCommands;
            _logger = logger;
        }

        public async Task UpdateAssetAsync(long assetId, AssetUpdateRequest request, CancellationToken cancellationToken)
        {
            await using (var connection = new SqliteConnection(_connectionString))
            {
                await connection.OpenAsync(cancellationToken);

                await using var exists = connection.CreateCommand();

                exists.CommandText = $"""
                    SELECT EXISTS (SELECT 1 FROM {TAssets} WHERE {TAssets_Id} = $id)
                """;
                exists.Parameters.AddWithValue("$id", assetId);

                // EXISTS returns a scalar (0/1); ExecuteNonQuery always returns -1 for SELECT.
                var existsValue = await exists.ExecuteScalarAsync(cancellationToken);
                var result = existsValue is long l ? l : Convert.ToInt64(existsValue);

                if (result == 0)
                {
                    throw new ServerException(ErrorCode.AssetNotFound,
                        "Asset is not found.", StatusCodes.Status404NotFound);
                }
            }

            TagViewModel[]? newTags = null;

            if (request.Tags is not null && request.Tags.Any())
            {
                newTags = await _tagCommands.InsertManyTagsAsync(request.Tags, cancellationToken);
            }

            await _tagCommands.UpdateAssetTagsAsync(
                assetId, newTags?.Select(t => t.Id)?.ToArray(), cancellationToken);

            await using (var connection = new SqliteConnection(_connectionString))
            {
                await connection.OpenAsync(cancellationToken);

                await using var update = connection.CreateCommand();

                update.CommandText = $"""
                    UPDATE {TAssets} SET
                        {TAssets_Comment} = $comment,
                        {TAssets_IsNSFW} = $isNSFW
                    WHERE {TAssets_Id} = $id
                """;

                update.Parameters.AddWithValue("$id", assetId);
                update.Parameters.AddWithValue("$comment", string.IsNullOrWhiteSpace(request.Comment)
                    ? DBNull.Value : request.Comment);

                var nsfw = request.IsNSFW.HasValue
                    ? request.IsNSFW.Value
                        ? 1
                        : 0
                    : 0;

                update.Parameters.AddWithValue("$isNSFW", nsfw);

                var result = await update.ExecuteNonQueryAsync(cancellationToken);

                if (result == 0)
                {
                    throw new ServerException(ErrorCode.AssetNotFound,
                        "Asset is not found.", StatusCodes.Status404NotFound);
                }
            }
        }

        public async Task DeleteBatchAssetAsync(long[] ids, CancellationToken cancellationToken)
        {
            if (ids is null || ids.Length == 0)
            {
                throw new ServerException(ErrorCode.IdIsInvalid,
                    "At least one asset id is required.", StatusCodes.Status400BadRequest);
            }

            var storageKeys = await GetStorageKeysAsync(ids, cancellationToken);

            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var delete = connection.CreateCommand();

            delete.CommandText = $"""
                DELETE FROM {TAssets}
                WHERE 
            """;

            for (int i = 0; i < ids.Length; i++)
            {
                if (i > 0)
                {
                    delete.CommandText += " OR ";
                }

                delete.CommandText += $"""{TAssets_Id} = $id_{i}""";
                delete.Parameters.AddWithValue($"$id_{i}", ids[i]);
            }

            var result = await delete.ExecuteNonQueryAsync(cancellationToken);

            if (result == 0)
            {
                throw new ServerException(ErrorCode.AssetNotFound, "Asset is not found.", StatusCodes.Status404NotFound);
            }

            await DeleteSeaweedObjectsBestEffortAsync(storageKeys, cancellationToken);
        }

        public async Task DeleteAssetAsync(long id, CancellationToken cancellationToken)
        {
            var storageKeys = await GetStorageKeysAsync([id], cancellationToken);

            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var delete = connection.CreateCommand();

            delete.CommandText = $"""
                DELETE FROM {TAssets}
                WHERE {TAssets_Id} = $id
            """;

            delete.Parameters.AddWithValue("$id", id);

            var result = await delete.ExecuteNonQueryAsync(cancellationToken);

            if (result == 0)
            {
                throw new ServerException(ErrorCode.AssetNotFound, "Asset is not found.", StatusCodes.Status404NotFound);
            }

            await DeleteSeaweedObjectsBestEffortAsync(storageKeys, cancellationToken);
        }

        public async Task<AssetUploadResult> InsertAssetAsync(AssetAddRequest request, CancellationToken cancellationToken)
        {
            IEnumerable<TagViewModel>? tags = null;

            if (request.Tags is not null && request.Tags.Any())
            {
                tags = await _tagCommands.InsertManyTagsAsync(request.Tags, cancellationToken);
            }

            var fileName = string.IsNullOrWhiteSpace(request.File.FileName)
                ? "file"
                : Path.GetFileName(request.File.FileName);

            var outcome = await InsertOneAssetAsync(
                request.File,
                fileName,
                request.Comment,
                request.IsNSFW,
                tags,
                request.IgnoreDuplicates,
                cancellationToken);

            return new AssetUploadResult
            {
                Asset = outcome.Asset,
                SkippedDuplicate = outcome.SkippedDuplicate,
                ExistingAssetId = outcome.ExistingAssetId,
                FileName = fileName
            };
        }

        /// <summary>
        /// Insert many assets from one multipart request. Shared tags/comment/NSFW apply to every file.
        /// Files are processed sequentially so ExifTool, Seaweed, and SQLite stay stable.
        /// Per-file failures are returned in the result; they do not abort the rest of the batch.
        /// </summary>
        public async Task<AssetBatchUploadResult> InsertAssetsBatchAsync(
            AssetBatchAddRequest request,
            CancellationToken cancellationToken)
        {
            var files = (request.Files ?? [])
                .Where(file => file is not null && file.Length >= 0)
                .ToList();

            if (files.Count == 0)
            {
                throw new ServerException(
                    ErrorCode.BatchUploadEmpty,
                    "Send at least one asset in the Files field.",
                    StatusCodes.Status400BadRequest);
            }

            if (files.Count > GeneralConstants.MaxBatchUploadFiles)
            {
                throw new ServerException(
                    ErrorCode.BatchUploadTooManyFiles,
                    $"A batch may contain at most {GeneralConstants.MaxBatchUploadFiles} assets. Send chunks of 20–30.",
                    StatusCodes.Status400BadRequest);
            }

            IEnumerable<TagViewModel>? tags = null;

            if (request.Tags is not null && request.Tags.Any())
            {
                // Resolve shared tags once for the whole chunk.
                tags = await _tagCommands.InsertManyTagsAsync(request.Tags, cancellationToken);
            }

            var results = new List<AssetBatchItemResult>(files.Count);
            var duplicateFileNames = new List<string>();
            var succeeded = 0;
            var failed = 0;
            var skippedDuplicates = 0;

            for (var index = 0; index < files.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var file = files[index];
                var fileName = string.IsNullOrWhiteSpace(file.FileName)
                    ? $"file-{index + 1}"
                    : Path.GetFileName(file.FileName);

                try
                {
                    if (file.Length == 0)
                    {
                        throw new ServerException(
                            ErrorCode.UnsupportedMediaType,
                            "The asset is empty.",
                            StatusCodes.Status400BadRequest);
                    }

                    var outcome = await InsertOneAssetAsync(
                        file,
                        fileName,
                        request.Comment,
                        request.IsNSFW,
                        tags,
                        request.IgnoreDuplicates,
                        cancellationToken);

                    if (outcome.SkippedDuplicate)
                    {
                        results.Add(new AssetBatchItemResult
                        {
                            Index = index,
                            FileName = fileName,
                            Ok = true,
                            SkippedDuplicate = true,
                            ExistingAssetId = outcome.ExistingAssetId
                        });
                        duplicateFileNames.Add(fileName);
                        skippedDuplicates += 1;
                        continue;
                    }

                    results.Add(new AssetBatchItemResult
                    {
                        Index = index,
                        FileName = fileName,
                        Ok = true,
                        Asset = outcome.Asset
                    });
                    succeeded += 1;
                }
                catch (ServerException ex)
                {
                    results.Add(new AssetBatchItemResult
                    {
                        Index = index,
                        FileName = fileName,
                        Ok = false,
                        Error = ex.ToJsonError()
                    });
                    failed += 1;
                    _logger.LogWarning(
                        ex,
                        "Batch upload item {Index} ({FileName}) failed with {ErrorCode}.",
                        index,
                        fileName,
                        ex.Code);
                }
                catch (Exception ex)
                {
                    results.Add(new AssetBatchItemResult
                    {
                        Index = index,
                        FileName = fileName,
                        Ok = false,
                        Error = new JsonError(ErrorCode.Unknown, ex.Message)
                    });
                    failed += 1;
                    _logger.LogError(
                        ex,
                        "Batch upload item {Index} ({FileName}) failed unexpectedly.",
                        index,
                        fileName);
                }
            }

            return new AssetBatchUploadResult
            {
                Results = results,
                Succeeded = succeeded,
                Failed = failed,
                SkippedDuplicates = skippedDuplicates,
                DuplicateFileNames = duplicateFileNames
            };
        }

        /// <summary>
        /// Ingest raw bytes (e.g. Comfy Cloud job outputs) as a new library asset.
        /// Content-hash duplicates are skipped when <paramref name="ignoreDuplicates"/> is true.
        /// </summary>
        public async Task<AssetUploadResult> InsertAssetFromBytesAsync(
            byte[] content,
            string fileName,
            string? contentType,
            string? comment,
            bool isNsfw,
            bool ignoreDuplicates,
            CancellationToken cancellationToken,
            IEnumerable<TagViewModel>? tags = null)
        {
            if (content is null || content.Length == 0)
            {
                throw new ServerException(
                    ErrorCode.FailedToExtractMetadata,
                    "The downloaded asset is empty.",
                    StatusCodes.Status400BadRequest);
            }

            var safeName = string.IsNullOrWhiteSpace(fileName)
                ? "cloud-output" + ExiftoolWrapper.ExtensionFor(contentType)
                : Path.GetFileName(fileName);

            IFormFile formFile = new ByteArrayFormFile(
                content,
                safeName,
                string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);

            var outcome = await InsertOneAssetAsync(
                formFile,
                safeName,
                comment,
                isNsfw,
                tags,
                ignoreDuplicates,
                cancellationToken);

            return new AssetUploadResult
            {
                Asset = outcome.Asset,
                SkippedDuplicate = outcome.SkippedDuplicate,
                ExistingAssetId = outcome.ExistingAssetId,
                FileName = safeName
            };
        }

        /// <summary>
        /// <see cref="IFormFile"/> over a byte array that returns a fresh stream on each open
        /// (hash → ExifTool → thumbnail → Seaweed each call <c>OpenReadStream</c>).
        /// </summary>
        private sealed class ByteArrayFormFile : IFormFile
        {
            private readonly byte[] _content;

            public ByteArrayFormFile(byte[] content, string fileName, string contentType)
            {
                _content = content;
                FileName = fileName;
                Name = "file";
                ContentType = contentType;
                Headers = new HeaderDictionary
                {
                    ["Content-Type"] = contentType
                };
            }

            public string ContentType { get; }
            public string ContentDisposition => $"form-data; name=\"{Name}\"; filename=\"{FileName}\"";
            public IHeaderDictionary Headers { get; }
            public long Length => _content.LongLength;
            public string Name { get; }
            public string FileName { get; }

            public Stream OpenReadStream() => new MemoryStream(_content, writable: false);

            public void CopyTo(Stream target) => target.Write(_content, 0, _content.Length);

            public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default)
                => target.WriteAsync(_content, cancellationToken).AsTask();
        }

        private sealed record InsertOneOutcome(
            AssetViewModel? Asset,
            bool SkippedDuplicate,
            long ExistingAssetId = 0);

        private async Task<InsertOneOutcome> InsertOneAssetAsync(
            IFormFile file,
            string fileName,
            string? comment,
            bool isNsfw,
            IEnumerable<TagViewModel>? tags,
            bool ignoreDuplicates,
            CancellationToken cancellationToken)
        {
            var contentHash = string.Empty;

            using (var fileStream = file.OpenReadStream())
            {
                contentHash = BitConverter.ToString(
                    await SHA256.HashDataAsync(fileStream, cancellationToken));

                var existingId = await FindDuplicateIdAsync(contentHash, cancellationToken);
                if (existingId > 0)
                {
                    if (ignoreDuplicates)
                    {
                        _logger.LogInformation(
                            "Skipping duplicate asset upload for {FileName} (existing {ExistingAssetId}).",
                            fileName,
                            existingId);
                        return new InsertOneOutcome(null, true, existingId);
                    }

                    throw new ServerException(ErrorCode.DuplicateAsset,
                        "Exactly the same asset already exists.", StatusCodes.Status409Conflict);
                }
            }
            var asset = await _exiftoolWrapper.PreviewAssetAsync(file, cancellationToken)
                ?? throw new ServerException(
                    ErrorCode.FailedToExtractMetadata,
                    "ExifTool could not read metadata from this asset.",
                    StatusCodes.Status400BadRequest);

            if (string.IsNullOrWhiteSpace(asset.FileType) ||
                !GeneralConstants.SupportedMediaTypes.Contains(
                    asset.FileType, StringComparer.InvariantCultureIgnoreCase))
            {
                var format = string.IsNullOrWhiteSpace(asset.FileType) ? "unknown" : asset.FileType;
                throw new ServerException(ErrorCode.UnsupportedMediaType,
                    $"Unsupported media type ({format}).", StatusCodes.Status400BadRequest);
            }

            asset.IsNSFW = isNsfw;
            asset.Comment = comment;
            asset.ContentHash = contentHash;

            Stream thumbnail;

            if (asset.Duration > 0 && asset.FrameRate > 0)
            {
                thumbnail = await _thumbnailGenerator.GenerateThumbnailForVideoAsync(
                    file.OpenReadStream(), asset.PixelWidth, asset.PixelHeight, cancellationToken);
            }

            else
            {
                thumbnail = await _thumbnailGenerator.GenerateThumbnailForImageAsync(
                    file.OpenReadStream(), asset.PixelWidth, asset.PixelHeight, cancellationToken);
            }

            thumbnail.Position = 0;

            var storageKeys = await BuildStorageKeysAsync(cancellationToken);

            asset.AssetStorageKey = storageKeys.Item1;
            asset.ThumbnailStorageKey = storageKeys.Item2;

            await _seaweedFSClient.UploadAsync(file.OpenReadStream(), asset.AssetStorageKey, cancellationToken);
            await _seaweedFSClient.UploadAsync(thumbnail, asset.ThumbnailStorageKey, cancellationToken);

            asset.UploadDate = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            var assetId = await SaveAssetToDatabaseAsync(asset, cancellationToken);
            asset.Id = assetId;

            if (tags is not null && tags.Any())
            {
                await _tagCommands.UpdateAssetTagsAsync(
                    assetId, tags.Select(t => t.Id).ToArray(), cancellationToken);

                asset.Tags = tags;
            }

            return new InsertOneOutcome(asset, false);
        }

        private async Task<List<(string AssetKey, string ThumbnailKey)>> GetStorageKeysAsync(
            long[] ids, CancellationToken cancellationToken)
        {
            var keys = new List<(string AssetKey, string ThumbnailKey)>();

            if (ids.Length == 0)
            {
                return keys;
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();

            read.CommandText = $"""
                SELECT {TAssets_AssetStorageKey}, {TAssets_ThumbnailStorageKey}
                FROM {TAssets}
                WHERE 
            """;

            for (int i = 0; i < ids.Length; i++)
            {
                if (i > 0)
                {
                    read.CommandText += " OR ";
                }

                read.CommandText += $"""{TAssets_Id} = $id_{i}""";
                read.Parameters.AddWithValue($"$id_{i}", ids[i]);
            }

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                keys.Add((reader.GetString(0), reader.GetString(1)));
            }

            return keys;
        }

        private async Task DeleteSeaweedObjectsBestEffortAsync(
            IEnumerable<(string AssetKey, string ThumbnailKey)> storageKeys,
            CancellationToken cancellationToken)
        {
            foreach (var (assetKey, thumbnailKey) in storageKeys)
            {
                await TryDeleteSeaweedKeyAsync(assetKey, cancellationToken);
                await TryDeleteSeaweedKeyAsync(thumbnailKey, cancellationToken);
            }
        }

        private async Task TryDeleteSeaweedKeyAsync(string storageKey, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(storageKey))
            {
                return;
            }

            try
            {
                var deleted = await _seaweedFSClient.DeleteAsync(storageKey, cancellationToken);

                if (!deleted)
                {
                    _logger.LogWarning(
                        "Seaweed filer did not confirm delete for storage key {StorageKey} after DB delete succeeded.",
                        storageKey);
                }
            }
            catch (Exception ex)
            {
                // DB row is already gone; log and continue so a filer outage cannot undo the delete.
                _logger.LogWarning(
                    ex,
                    "Failed to delete Seaweed filer object {StorageKey} after DB delete succeeded.",
                    storageKey);
            }
        }

        /// <summary>
        /// Returns the existing asset id for a content hash, or 0 when none.
        /// </summary>
        private async Task<long> FindDuplicateIdAsync(string contentHash, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();

            read.CommandText = $"""
                SELECT {TAssets_Id}
                FROM {TAssets}
                WHERE {TAssets_ContentHash} = $hash
                LIMIT 1
            """;

            read.Parameters.AddWithValue("$hash", contentHash);

            var value = await read.ExecuteScalarAsync(cancellationToken);
            await connection.CloseAsync();

            if (value is null || value is DBNull)
            {
                return 0;
            }

            return Convert.ToInt64(value);
        }

        private async Task<long> SaveAssetToDatabaseAsync(AssetViewModel asset, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();

            insert.CommandText = $"""
                INSERT INTO {TAssets} (
                    {TAssets_FileName},
                    {TAssets_AssetStorageKey},
                    {TAssets_Comment},
                    {TAssets_ContentHash},
                    {TAssets_Duration},
                    {TAssets_FileType},
                    {TAssets_FrameRate},
                    {TAssets_IsNSFW},
                    {TAssets_Megapixels},
                    {TAssets_MIMEType},
                    {TAssets_PixelWidth},
                    {TAssets_PixelHeight},
                    {TAssets_SizeBytes},
                    {TAssets_ThumbnailStorageKey},
                    {TAssets_UploadDate},
                    {TAssets_HasWorkflow},
                    {TAssets_HasPrompt}
                ) VALUES (
                    $fileName,
                    $assetSK,
                    $comment,
                    $hash,
                    $duration,
                    $fileType,
                    $frameRate,
                    $isNSFW,
                    $megapixels,
                    $mimeType,
                    $width,
                    $height,
                    $sizeBytes,
                    $thumbnailSK,
                    $uploadDate,
                    $hasWorkflow,
                    $hasPrompt
                )
                ON CONFLICT ({TAssets_ContentHash}) DO NOTHING
                RETURNING {TAssets_Id}
            """;

            insert.Parameters.AddWithValue("$fileName", asset.FileName);
            insert.Parameters.AddWithValue("$assetSK", asset.AssetStorageKey);
            insert.Parameters.AddWithValue("$comment", string.IsNullOrWhiteSpace(asset.Comment) ? DBNull.Value : asset.Comment);
            insert.Parameters.AddWithValue("$hash", asset.ContentHash);
            insert.Parameters.AddWithValue("$duration", asset.Duration is null ? DBNull.Value : asset.Duration);
            insert.Parameters.AddWithValue("$fileType", asset.FileType);
            insert.Parameters.AddWithValue("$frameRate", asset.FrameRate is null ? DBNull.Value : asset.FrameRate);
            insert.Parameters.AddWithValue("$isNSFW", asset.IsNSFW);
            insert.Parameters.AddWithValue("$megapixels", asset.Megapixels is null ? DBNull.Value : asset.Megapixels);
            insert.Parameters.AddWithValue("$mimeType", asset.MIMEType);
            insert.Parameters.AddWithValue("$width", asset.PixelWidth);
            insert.Parameters.AddWithValue("$height", asset.PixelHeight);
            insert.Parameters.AddWithValue("$sizeBytes", asset.SizeBytes);
            insert.Parameters.AddWithValue("$thumbnailSK", asset.ThumbnailStorageKey);
            insert.Parameters.AddWithValue("$uploadDate", asset.UploadDate);
            insert.Parameters.AddWithValue("$hasWorkflow", asset.HasWorkflow ? 1 : 0);
            insert.Parameters.AddWithValue("$hasPrompt", asset.HasPrompt ? 1 : 0);

            using var reader = await insert.ExecuteReaderAsync(cancellationToken);

            _ = await reader.ReadAsync(cancellationToken);

            if (!reader.HasRows)
            {
                throw new ServerException(
                    ErrorCode.FailedToSaveAssetToDatabase, "No rows inserted.", StatusCodes.Status400BadRequest);
            }

            var assetId = reader.GetInt64(0);

            if (asset.ComfyUINodes is not null &&
                asset.ComfyUINodes.Any())
            {
                using var insertNodes = connection.CreateCommand();

                insertNodes.CommandText = $"""
                    INSERT INTO {TAssetNodes} (
                        {TAssetNodes_AssetId},
                        {TAssetNodes_ClassType},
                        {TAssetNodes_ComfyUIId},
                        {TAssetNodes_Title},
                        {TAssetNodes_Inputs}
                    ) VALUES 
                """;

                insertNodes.Parameters.AddWithValue("$assetId", assetId);
                var counter = 1;

                foreach (var node in asset.ComfyUINodes)
                {
                    insertNodes.CommandText += $"""
                        ($assetId, $classType_{counter}, $comfyUIId_{counter}, $title_{counter}, $inputs_{counter}), 
                    """;

                    insertNodes.Parameters.AddWithValue($"$classType_{counter}", node.ClassType ?? string.Empty);
                    insertNodes.Parameters.AddWithValue($"$comfyUIId_{counter}", node.ComfyUIId ?? string.Empty);
                    insertNodes.Parameters.AddWithValue($"$title_{counter}", node.Title ?? string.Empty);
                    insertNodes.Parameters.AddWithValue(
                        $"$inputs_{counter}",
                        (object?)node.Inputs?.RootElement.GetRawText() ?? DBNull.Value);

                    counter++;
                }

                insertNodes.CommandText = insertNodes.CommandText.TrimEnd(',', ' ', '\r', '\n');

                _ = await insertNodes.ExecuteNonQueryAsync(cancellationToken);
            }

            await connection.CloseAsync();

            return assetId;
        }

        private async Task<Tuple<string, string>> BuildStorageKeysAsync(CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();

            read.CommandText = $"""
                SELECT * FROM {TSeaweedFS}
            """;

            var reader = await read.ExecuteReaderAsync(cancellationToken);

            _ = await reader.ReadAsync(cancellationToken);

            var assetActiveDir = reader.GetInt64(1);
            var assetDirCount = await _seaweedFSClient.GetFileCountAsync(
                $"{AssetDirName}/{assetActiveDir}", cancellationToken);

            var thumbnailActiveDir = reader.GetInt64(2);
            var thumbnailDirCount = await _seaweedFSClient.GetFileCountAsync(
                $"{ThumbnailDirName}/{thumbnailActiveDir}", cancellationToken);

            var assetSK = string.Empty;
            var thumbnailSK = string.Empty;
            var dirNamesChanged = false;

            if (assetDirCount > MaxFilesPerDir)
            {
                assetActiveDir = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                dirNamesChanged = true;
            }

            if (thumbnailDirCount > MaxFilesPerDir)
            {
                thumbnailActiveDir = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                dirNamesChanged = true;
            }

            if (dirNamesChanged)
            {
                await using var update = connection.CreateCommand();

                update.CommandText = $"""
                    UPDATE {TSeaweedFS}
                    SET {TSeaweedFS_ActiveAssetDirectory} = $assetDir,
                        {TSeaweedFS_ActiveThumbnailDirectory} = $thumbnailDir
                    WHERE {TSeaweedFS_Id} = 1
                """;

                update.Parameters.AddWithValue("$assetDir", assetActiveDir);
                update.Parameters.AddWithValue("$thumbnailDir", thumbnailActiveDir);

                await update.ExecuteNonQueryAsync(cancellationToken);
            }

            await connection.CloseAsync();

            var unixTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
            var firstPart = unixTime.Substring(unixTime.Length - 3, 3);
            var secondPart = unixTime.Substring(unixTime.Length - 6, 3);
            // Unique suffix so sequential batch inserts in the same millisecond do not collide.
            var unique = Guid.NewGuid().ToString("N")[..8];

            assetSK = $"{AssetDirName}/{assetActiveDir}/{firstPart}_a_{secondPart}_{unique}";

            thumbnailSK = $"{ThumbnailDirName}/{thumbnailActiveDir}/{firstPart}_t_{secondPart}_{unique}";

            return new Tuple<string, string>(assetSK, thumbnailSK);
        }
    }
}
