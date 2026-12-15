using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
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

        // Avoid listing Seaweed directories on every upload — track active dirs + counts in-process.
        private readonly SemaphoreSlim _storageDirLock = new(1, 1);
        private long _cachedAssetDir;
        private long _cachedThumbnailDir;
        private int _cachedAssetCount = -1;
        private int _cachedThumbnailCount = -1;

        public AssetCommands(ScribeDBOptions options,
            ExiftoolWrapper exiftoolWrapper,
            SeaweedFSClient seaweedFSClient,
            ThumbnailGenerator thumbnailGenerator,
            TagCommands tagCommands,
            ILogger<AssetCommands> logger)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);

            _exiftoolWrapper = exiftoolWrapper;
            _seaweedFSClient = seaweedFSClient;
            _thumbnailGenerator = thumbnailGenerator;
            _tagCommands = tagCommands;
            _logger = logger;
        }

        public async Task UpdateAssetAsync(long assetId, AssetUpdateRequest request, CancellationToken cancellationToken)
        {
            // Update the asset row first so a missing id returns 404 before any tag FK inserts.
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
                update.Parameters.AddWithValue("$comment", SqliteHelper.DbNullIfWhiteSpace(request.Comment));

                var nsfw = request.IsNSFW == true ? 1 : 0;
                update.Parameters.AddWithValue("$isNSFW", nsfw);

                var result = await update.ExecuteNonQueryAsync(cancellationToken);

                if (result == 0)
                {
                    throw new ServerException(ErrorCode.AssetNotFound,
                        "Asset is not found.", StatusCodes.Status404NotFound);
                }
            }

            TagViewModel[]? newTags = null;

            if (request.Tags is { Length: > 0 })
            {
                newTags = await _tagCommands.InsertManyTagsAsync(request.Tags, cancellationToken);
            }

            await _tagCommands.UpdateAssetTagsAsync(
                assetId, newTags?.Select(t => t.Id).ToArray(), cancellationToken);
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

            var sql = new StringBuilder();
            sql.Append("DELETE FROM ").Append(TAssets).Append(" WHERE ");
            if (!SqliteHelper.AppendInClause(sql, delete.Parameters, TAssets_Id, ids))
            {
                throw new ServerException(ErrorCode.IdIsInvalid,
                    "At least one asset id is required.", StatusCodes.Status400BadRequest);
            }

            delete.CommandText = sql.ToString();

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

            if (request.Tags is { Length: > 0 })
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
                request.IsNSFW == true,
                tags,
                request.IgnoreDuplicates == true,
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
        /// Max concurrent per-file ingest workers inside one batch request.
        /// Keeps ExifTool/FFmpeg load bounded while overlapping I/O-heavy work.
        /// </summary>
        public const int BatchIngestParallelism = 2;

        /// <summary>
        /// Insert many assets from one multipart request. Shared tags/comment/NSFW apply to every file.
        /// Files run with limited parallelism (<see cref="BatchIngestParallelism"/>); per-file failures
        /// are returned in the result and do not abort the rest of the batch.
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

            if (request.Tags is { Length: > 0 })
            {
                // Resolve shared tags once for the whole chunk.
                tags = await _tagCommands.InsertManyTagsAsync(request.Tags, cancellationToken);
            }

            var results = new AssetBatchItemResult[files.Count];
            using var gate = new SemaphoreSlim(BatchIngestParallelism, BatchIngestParallelism);
            var tasks = new Task[files.Count];

            for (var index = 0; index < files.Count; index++)
            {
                var captureIndex = index;
                var file = files[captureIndex];
                tasks[captureIndex] = IngestBatchItemAsync(
                    captureIndex,
                    file,
                    request,
                    tags,
                    results,
                    gate,
                    cancellationToken);
            }

            await Task.WhenAll(tasks);

            var duplicateFileNames = new List<string>();
            var succeeded = 0;
            var failed = 0;
            var skippedDuplicates = 0;

            var resultList = new List<AssetBatchItemResult>(files.Count);
            foreach (var row in results)
            {
                resultList.Add(row);
                if (row.SkippedDuplicate)
                {
                    skippedDuplicates += 1;
                    if (!string.IsNullOrWhiteSpace(row.FileName))
                    {
                        duplicateFileNames.Add(row.FileName);
                    }
                }
                else if (row.Ok)
                {
                    succeeded += 1;
                }
                else
                {
                    failed += 1;
                }
            }

            return new AssetBatchUploadResult
            {
                Results = resultList,
                Succeeded = succeeded,
                Failed = failed,
                SkippedDuplicates = skippedDuplicates,
                DuplicateFileNames = duplicateFileNames
            };
        }

        private async Task IngestBatchItemAsync(
            int index,
            IFormFile file,
            AssetBatchAddRequest request,
            IEnumerable<TagViewModel>? tags,
            AssetBatchItemResult[] results,
            SemaphoreSlim gate,
            CancellationToken cancellationToken)
        {
            var fileName = string.IsNullOrWhiteSpace(file.FileName)
                ? $"file-{index + 1}"
                : Path.GetFileName(file.FileName);

            await gate.WaitAsync(cancellationToken);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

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
                    request.IsNSFW == true,
                    tags,
                    request.IgnoreDuplicates == true,
                    cancellationToken);

                if (outcome.SkippedDuplicate)
                {
                    results[index] = new AssetBatchItemResult
                    {
                        Index = index,
                        FileName = fileName,
                        Ok = true,
                        SkippedDuplicate = true,
                        ExistingAssetId = outcome.ExistingAssetId
                    };
                    return;
                }

                results[index] = new AssetBatchItemResult
                {
                    Index = index,
                    FileName = fileName,
                    Ok = true,
                    Asset = outcome.Asset
                };
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (ServerException ex)
            {
                results[index] = new AssetBatchItemResult
                {
                    Index = index,
                    FileName = fileName,
                    Ok = false,
                    Error = ex.ToJsonError()
                };
                _logger.LogWarning(
                    ex,
                    "Batch upload item {Index} ({FileName}) failed with {ErrorCode}.",
                    index,
                    fileName,
                    ex.Code);
            }
            catch (Exception ex)
            {
                results[index] = new AssetBatchItemResult
                {
                    Index = index,
                    FileName = fileName,
                    Ok = false,
                    Error = new JsonError(ErrorCode.Unknown, ex.Message)
                };
                _logger.LogError(
                    ex,
                    "Batch upload item {Index} ({FileName}) failed unexpectedly.",
                    index,
                    fileName);
            }
            finally
            {
                gate.Release();
            }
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
            // One on-disk materialization for hash → ExifTool → thumb → Seaweed (and video FFmpeg).
            var ingestPath = Path.Combine(Path.GetTempPath(), $"scribe-ingest-{Guid.NewGuid():N}");
            try
            {
                await using (var input = file.OpenReadStream())
                await using (var output = File.Create(ingestPath))
                {
                    await input.CopyToAsync(output, cancellationToken);
                }

                string contentHash;
                await using (var hashStream = File.OpenRead(ingestPath))
                {
                    contentHash = BitConverter.ToString(
                        await SHA256.HashDataAsync(hashStream, cancellationToken));
                }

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

                var asset = await _exiftoolWrapper.PreviewAssetAsync(
                        ingestPath,
                        fileName,
                        file.Length,
                        cancellationToken)
                    ?? throw new ServerException(
                        ErrorCode.FailedToExtractMetadata,
                        "ExifTool could not read metadata from this asset.",
                        StatusCodes.Status400BadRequest);

                if (string.IsNullOrWhiteSpace(asset.FileType) ||
                    !GeneralConstants.SupportedMediaTypeSet.Contains(asset.FileType))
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
                    // Path-based: FFmpeg reads ingestPath directly (no second full copy).
                    thumbnail = await _thumbnailGenerator.GenerateThumbnailForVideoAsync(
                        ingestPath, asset.PixelWidth, asset.PixelHeight, cancellationToken);
                }
                else
                {
                    await using var imageStream = File.OpenRead(ingestPath);
                    thumbnail = await _thumbnailGenerator.GenerateThumbnailForImageAsync(
                        imageStream, asset.PixelWidth, asset.PixelHeight, cancellationToken);
                }

                await using (thumbnail)
                {
                    thumbnail.Position = 0;

                    var storageKeys = await BuildStorageKeysAsync(cancellationToken);

                    asset.AssetStorageKey = storageKeys.AssetKey;
                    asset.ThumbnailStorageKey = storageKeys.ThumbnailKey;

                    // Parallel Seaweed PUTs — separate streams (asset file + thumb memory).
                    await using var assetStream = File.OpenRead(ingestPath);
                    try
                    {
                        await Task.WhenAll(
                            _seaweedFSClient.UploadAsync(
                                assetStream, asset.AssetStorageKey, cancellationToken),
                            _seaweedFSClient.UploadAsync(
                                thumbnail, asset.ThumbnailStorageKey, cancellationToken));
                    }
                    catch
                    {
                        await TryDeleteSeaweedKeyAsync(asset.AssetStorageKey, cancellationToken);
                        await TryDeleteSeaweedKeyAsync(asset.ThumbnailStorageKey, cancellationToken);
                        throw;
                    }
                }

                asset.UploadDate = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                long assetId;
                try
                {
                    assetId = await SaveAssetToDatabaseAsync(asset, cancellationToken);
                }
                catch (ServerException ex) when (ex.Code == ErrorCode.DuplicateAsset)
                {
                    // Parallel batch race: another worker inserted the same hash after our pre-check.
                    await TryDeleteSeaweedKeyAsync(asset.AssetStorageKey, cancellationToken);
                    await TryDeleteSeaweedKeyAsync(asset.ThumbnailStorageKey, cancellationToken);
                    if (ignoreDuplicates)
                    {
                        var racedId = await FindDuplicateIdAsync(asset.ContentHash!, cancellationToken);
                        return new InsertOneOutcome(null, true, racedId);
                    }

                    throw;
                }

                asset.Id = assetId;

                if (tags is not null)
                {
                    var tagList = tags as IList<TagViewModel> ?? tags.ToList();
                    if (tagList.Count > 0)
                    {
                        var tagIds = new long[tagList.Count];
                        for (var i = 0; i < tagList.Count; i++)
                        {
                            tagIds[i] = tagList[i].Id;
                        }

                        await _tagCommands.UpdateAssetTagsAsync(assetId, tagIds, cancellationToken);
                        asset.Tags = tagList;
                    }
                }

                return new InsertOneOutcome(asset, false);
            }
            finally
            {
                TryDeleteIngestTemp(ingestPath);
            }
        }

        private static void TryDeleteIngestTemp(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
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

            var sql = new StringBuilder();
            sql.Append("SELECT ").Append(TAssets_AssetStorageKey).Append(", ")
                .Append(TAssets_ThumbnailStorageKey)
                .Append(" FROM ").Append(TAssets).Append(" WHERE ");
            SqliteHelper.AppendInClause(sql, read.Parameters, TAssets_Id, ids);
            read.CommandText = sql.ToString();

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
            var deletes = new List<Task>();
            foreach (var (assetKey, thumbnailKey) in storageKeys)
            {
                deletes.Add(TryDeleteSeaweedKeyAsync(assetKey, cancellationToken));
                deletes.Add(TryDeleteSeaweedKeyAsync(thumbnailKey, cancellationToken));
            }

            if (deletes.Count > 0)
            {
                await Task.WhenAll(deletes);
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

        /// <summary>
        /// Inserts the asset row. Concurrent same-hash inserts surface as <see cref="ErrorCode.DuplicateAsset"/>
        /// (ON CONFLICT DO NOTHING), not a generic save failure.
        /// </summary>
        internal async Task<long> SaveAssetToDatabaseAsync(AssetViewModel asset, CancellationToken cancellationToken)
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
            insert.Parameters.AddWithValue("$comment", SqliteHelper.DbNullIfWhiteSpace(asset.Comment));
            insert.Parameters.AddWithValue("$hash", asset.ContentHash);
            insert.Parameters.AddWithValue("$duration", SqliteHelper.DbNullIfNull(asset.Duration));
            insert.Parameters.AddWithValue("$fileType", asset.FileType);
            insert.Parameters.AddWithValue("$frameRate", SqliteHelper.DbNullIfNull(asset.FrameRate));
            insert.Parameters.AddWithValue("$isNSFW", asset.IsNSFW);
            insert.Parameters.AddWithValue("$megapixels", SqliteHelper.DbNullIfNull(asset.Megapixels));
            insert.Parameters.AddWithValue("$mimeType", asset.MIMEType);
            insert.Parameters.AddWithValue("$width", asset.PixelWidth);
            insert.Parameters.AddWithValue("$height", asset.PixelHeight);
            insert.Parameters.AddWithValue("$sizeBytes", asset.SizeBytes);
            insert.Parameters.AddWithValue("$thumbnailSK", asset.ThumbnailStorageKey);
            insert.Parameters.AddWithValue("$uploadDate", asset.UploadDate);
            insert.Parameters.AddWithValue("$hasWorkflow", asset.HasWorkflow ? 1 : 0);
            insert.Parameters.AddWithValue("$hasPrompt", asset.HasPrompt ? 1 : 0);

            await using var reader = await insert.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
            {
                await reader.CloseAsync();
                // Another insert won the ContentHash UNIQUE race (parallel batch ingest).
                var existingId = await FindDuplicateIdAsync(asset.ContentHash!, cancellationToken);
                if (existingId > 0)
                {
                    throw new ServerException(
                        ErrorCode.DuplicateAsset,
                        "Exactly the same asset already exists.",
                        StatusCodes.Status409Conflict);
                }

                throw new ServerException(
                    ErrorCode.FailedToSaveAssetToDatabase, "No rows inserted.", StatusCodes.Status400BadRequest);
            }

            var assetId = reader.GetInt64(0);
            await reader.CloseAsync();

            if (asset.ComfyUINodes is not null)
            {
                var nodes = asset.ComfyUINodes as IList<AssetNodeModel> ?? asset.ComfyUINodes.ToList();
                if (nodes.Count > 0)
                {
                    await using var insertNodes = connection.CreateCommand();

                    var nodeSql = new StringBuilder();
                    nodeSql.Append($"""
                        INSERT INTO {TAssetNodes} (
                            {TAssetNodes_AssetId},
                            {TAssetNodes_ClassType},
                            {TAssetNodes_ComfyUIId},
                            {TAssetNodes_Title},
                            {TAssetNodes_Inputs}
                        ) VALUES 
                        """);

                    insertNodes.Parameters.AddWithValue("$assetId", assetId);

                    for (var counter = 1; counter <= nodes.Count; counter++)
                    {
                        var node = nodes[counter - 1];
                        if (counter > 1)
                        {
                            nodeSql.Append(", ");
                        }

                        nodeSql.Append("($assetId, $classType_").Append(counter)
                            .Append(", $comfyUIId_").Append(counter)
                            .Append(", $title_").Append(counter)
                            .Append(", $inputs_").Append(counter).Append(')');

                        insertNodes.Parameters.AddWithValue($"$classType_{counter}", node.ClassType ?? string.Empty);
                        insertNodes.Parameters.AddWithValue($"$comfyUIId_{counter}", node.ComfyUIId ?? string.Empty);
                        insertNodes.Parameters.AddWithValue($"$title_{counter}", node.Title ?? string.Empty);
                        insertNodes.Parameters.AddWithValue(
                            $"$inputs_{counter}",
                            node.Inputs is { } inputs
                                ? inputs.GetRawText()
                                : DBNull.Value);
                    }

                    insertNodes.CommandText = nodeSql.ToString();
                    _ = await insertNodes.ExecuteNonQueryAsync(cancellationToken);
                }
            }

            return assetId;
        }

        private readonly record struct StorageKeyPair(string AssetKey, string ThumbnailKey);

        private async Task<StorageKeyPair> BuildStorageKeysAsync(CancellationToken cancellationToken)
        {
            await _storageDirLock.WaitAsync(cancellationToken);
            try
            {
                if (_cachedAssetCount < 0 || _cachedThumbnailCount < 0)
                {
                    await RefreshStorageDirCacheAsync(cancellationToken);
                }

                var assetActiveDir = _cachedAssetDir;
                var thumbnailActiveDir = _cachedThumbnailDir;
                var dirNamesChanged = false;

                if (_cachedAssetCount > MaxFilesPerDir)
                {
                    assetActiveDir = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    _cachedAssetDir = assetActiveDir;
                    _cachedAssetCount = 0;
                    dirNamesChanged = true;
                }

                if (_cachedThumbnailCount > MaxFilesPerDir)
                {
                    thumbnailActiveDir = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    _cachedThumbnailDir = thumbnailActiveDir;
                    _cachedThumbnailCount = 0;
                    dirNamesChanged = true;
                }

                if (dirNamesChanged)
                {
                    await PersistActiveDirectoriesAsync(assetActiveDir, thumbnailActiveDir, cancellationToken);
                }

                _cachedAssetCount++;
                _cachedThumbnailCount++;

                var unixTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
                var firstPart = unixTime.AsSpan(unixTime.Length - 3, 3);
                var secondPart = unixTime.AsSpan(unixTime.Length - 6, 3);
                // Unique suffix so sequential batch inserts in the same millisecond do not collide.
                var unique = Guid.NewGuid().ToString("N")[..8];

                var assetSK = $"{AssetDirName}/{assetActiveDir}/{firstPart}_a_{secondPart}_{unique}";
                var thumbnailSK = $"{ThumbnailDirName}/{thumbnailActiveDir}/{firstPart}_t_{secondPart}_{unique}";

                return new StorageKeyPair(assetSK, thumbnailSK);
            }
            finally
            {
                _storageDirLock.Release();
            }
        }

        private async Task RefreshStorageDirCacheAsync(CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TSeaweedFS_ActiveAssetDirectory}, {TSeaweedFS_ActiveThumbnailDirectory}
                FROM {TSeaweedFS}
                WHERE {TSeaweedFS_Id} = 1
                """;

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(
                    ErrorCode.SeaweedFilerUnavailable,
                    "Seaweed directory state is missing.",
                    StatusCodes.Status503ServiceUnavailable);
            }

            var assetActiveDir = reader.GetInt64(0);
            var thumbnailActiveDir = reader.GetInt64(1);
            await reader.CloseAsync();

            // One-time filer listing when the process cache is cold.
            var assetCountTask = _seaweedFSClient.GetFileCountAsync(
                $"{AssetDirName}/{assetActiveDir}", cancellationToken);
            var thumbCountTask = _seaweedFSClient.GetFileCountAsync(
                $"{ThumbnailDirName}/{thumbnailActiveDir}", cancellationToken);
            var assetCount = await assetCountTask;
            var thumbCount = await thumbCountTask;

            _cachedAssetDir = assetActiveDir;
            _cachedThumbnailDir = thumbnailActiveDir;
            _cachedAssetCount = assetCount;
            _cachedThumbnailCount = thumbCount;
        }

        private async Task PersistActiveDirectoriesAsync(
            long assetActiveDir,
            long thumbnailActiveDir,
            CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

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
    }
}
