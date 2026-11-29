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

        public AssetCommands(ScribeDBOptions options,
            ExiftoolWrapper exiftoolWrapper,
            SeaweedFSClient seaweedFSClient,
            ThumbnailGenerator thumbnailGenerator)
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
        }

        public async Task<AssetViewModel> InsertAssetAsync(AssetAddRequest request, CancellationToken cancellationToken)
        {
            var asset = await _exiftoolWrapper.PreviewAssetAsync(request.File, cancellationToken)
                ?? throw new ServerException(ErrorCode.FailedToExtractMetadata, string.Empty, StatusCodes.Status400BadRequest);

            if (!GeneralConstants.SupportedMediaTypes.Contains(
                asset.FileType, StringComparer.InvariantCultureIgnoreCase))
            {
                throw new ServerException(ErrorCode.UnsupportedMediaType, string.Empty, StatusCodes.Status400BadRequest);
            }

            asset.UploadDate = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            asset.IsNSFW = request.IsNSFW;
            asset.Comment = request.Comment;

            using (var fileStream = request.File.OpenReadStream())
            {
                asset.ContentHash = (await SHA256.HashDataAsync(fileStream, cancellationToken)).ToString();
            }

            Stream thumbnail;

            if (asset.Duration > 0 && asset.FrameRate > 0)
            {
                thumbnail = await _thumbnailGenerator.GenerateThumbnailForVideoAsync(
                    request.File.OpenReadStream(), asset.PixelWidth, asset.PixelHeight, cancellationToken);

                var ms = new MemoryStream();

                await thumbnail.CopyToAsync(ms, cancellationToken);

                asset.Thumbnail = ms.ToArray();
            }

            else
            {
                thumbnail = await _thumbnailGenerator.GenerateThumbnailForImageAsync(
                    request.File.OpenReadStream(), asset.PixelWidth, asset.PixelHeight, cancellationToken);

                var ms = new MemoryStream();

                await thumbnail.CopyToAsync(ms, cancellationToken);

                asset.Thumbnail = ms.ToArray();
            }

            thumbnail.Position = 0;

            var storageKeys = await BuildStorageKeysAsync(cancellationToken);

            asset.AssetStorageKey = storageKeys.Item1;
            asset.ThumbnailStorageKey = storageKeys.Item2;

            await _seaweedFSClient.UploadAsync(request.File.OpenReadStream(), asset.AssetStorageKey, cancellationToken);
            await _seaweedFSClient.UploadAsync(thumbnail, asset.ThumbnailStorageKey, cancellationToken);

            return asset;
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

            var assetUT = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
            var assetSKFirstPart = assetUT.Substring(assetUT.Length - 3, 3);
            var assetSKSecondPart = assetUT.Substring(assetUT.Length - 6, 3);

            assetSK = $"{AssetDirName}/{assetActiveDir}/{assetSKFirstPart}_a_{assetSKSecondPart}";

            var thumbnailUT = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
            var thumbnailSKFirstPart = thumbnailUT.Substring(thumbnailUT.Length - 3, 3);
            var thumbnailSKSecondPart = thumbnailUT.Substring(thumbnailUT.Length - 6, 3);

            thumbnailSK = $"{ThumbnailDirName}/{thumbnailActiveDir}/{thumbnailSKFirstPart}_t_{thumbnailSKSecondPart}";

            return new Tuple<string, string>(assetSK, thumbnailSK);
        }
    }
}
