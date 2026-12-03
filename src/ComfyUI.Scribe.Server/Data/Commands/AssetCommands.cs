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

        public AssetCommands(ScribeDBOptions options,
            ExiftoolWrapper exiftoolWrapper,
            SeaweedFSClient seaweedFSClient,
            ThumbnailGenerator thumbnailGenerator,
            TagCommands tagCommands)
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

                var result = await exists.ExecuteNonQueryAsync(cancellationToken);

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
                delete.Parameters.AddWithValue("$id_{i}", ids[i]);
            }

            var result = await delete.ExecuteNonQueryAsync(cancellationToken);

            if (result == 0)
            {
                throw new ServerException(ErrorCode.AssetNotFound, "Asset is not found.", StatusCodes.Status404NotFound);
            }
        }

        public async Task DeleteAssetAsync(long id, CancellationToken cancellationToken)
        {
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
        }

        public async Task<AssetViewModel> InsertAssetAsync(AssetAddRequest request, CancellationToken cancellationToken)
        {
            IEnumerable<TagViewModel>? tags = null;

            if (request.Tags is not null && request.Tags.Any())
            {
                tags = await _tagCommands.InsertManyTagsAsync(request.Tags, cancellationToken);
            }

            var contentHash = string.Empty;

            using (var fileStream = request.File.OpenReadStream())
            {
                contentHash = BitConverter.ToString(
                    await SHA256.HashDataAsync(fileStream, cancellationToken));

                if (await IsDuplicateAsync(contentHash, cancellationToken))
                {
                    throw new ServerException(ErrorCode.DuplicateAsset,
                        "Exactly the same asset already exists.", StatusCodes.Status409Conflict);
                }
            }
            var asset = await _exiftoolWrapper.PreviewAssetAsync(request.File, cancellationToken)
                ?? throw new ServerException(ErrorCode.FailedToExtractMetadata, string.Empty, StatusCodes.Status400BadRequest);

            if (!GeneralConstants.SupportedMediaTypes.Contains(
                asset.FileType, StringComparer.InvariantCultureIgnoreCase))
            {
                throw new ServerException(ErrorCode.UnsupportedMediaType,
                    "Media format is not supported.", StatusCodes.Status400BadRequest);
            }

            asset.IsNSFW = request.IsNSFW;
            asset.Comment = request.Comment;
            asset.ContentHash = contentHash;

            Stream thumbnail;

            if (asset.Duration > 0 && asset.FrameRate > 0)
            {
                thumbnail = await _thumbnailGenerator.GenerateThumbnailForVideoAsync(
                    request.File.OpenReadStream(), asset.PixelWidth, asset.PixelHeight, cancellationToken);
            }

            else
            {
                thumbnail = await _thumbnailGenerator.GenerateThumbnailForImageAsync(
                    request.File.OpenReadStream(), asset.PixelWidth, asset.PixelHeight, cancellationToken);
            }

            thumbnail.Position = 0;

            var storageKeys = await BuildStorageKeysAsync(cancellationToken);

            asset.AssetStorageKey = storageKeys.Item1;
            asset.ThumbnailStorageKey = storageKeys.Item2;

            await _seaweedFSClient.UploadAsync(request.File.OpenReadStream(), asset.AssetStorageKey, cancellationToken);
            await _seaweedFSClient.UploadAsync(thumbnail, asset.ThumbnailStorageKey, cancellationToken);

            asset.UploadDate = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            var assetId = await SaveAssetToDatabaseAsync(asset, cancellationToken);

            if (tags is not null && tags.Any())
            {
                await _tagCommands.UpdateAssetTagsAsync(
                    assetId, tags.Select(t => t.Id).ToArray(), cancellationToken);

                asset.Tags = tags;
            }

            return asset;
        }

        private async Task<bool> IsDuplicateAsync(string contentHash, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();

            read.CommandText = $"""
                SELECT {TAssets_Id}
                FROM {TAssets}
                WHERE {TAssets_ContentHash} = $hash
            """;

            read.Parameters.AddWithValue("$hash", contentHash);

            using var reader = await read.ExecuteReaderAsync(cancellationToken);
            var isDuplicate = reader.HasRows;

            await connection.CloseAsync();

            return isDuplicate;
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
                    {TAssets_UploadDate}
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
                    $uploadDate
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
                    var inputsString = node.Inputs?.RootElement.ToString();

                    insertNodes.CommandText += $"""
                        ($assetId, $classType_{counter}, $comfyUIId_{counter}, $title_{counter}, $inputs_{counter}), 
                    """;

                    insertNodes.Parameters.AddWithValue($"$classType_{counter}", node.ClassType);
                    insertNodes.Parameters.AddWithValue($"$comfyUIId_{counter}", node.ComfyUIId);
                    insertNodes.Parameters.AddWithValue($"$title_{counter}", node.Title);
                    insertNodes.Parameters.AddWithValue($"$inputs_{counter}", node.Inputs?.RootElement.ToString());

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

            assetSK = $"{AssetDirName}/{assetActiveDir}/{firstPart}_a_{secondPart}";

            thumbnailSK = $"{ThumbnailDirName}/{thumbnailActiveDir}/{firstPart}_t_{secondPart}";

            return new Tuple<string, string>(assetSK, thumbnailSK);
        }
    }
}
