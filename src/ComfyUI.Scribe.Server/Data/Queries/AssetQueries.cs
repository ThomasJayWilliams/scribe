using Microsoft.Data.Sqlite;
using static ComfyUI.Scribe.Server.DataConstants;

namespace ComfyUI.Scribe.Server
{
    public sealed class AssetQueries
    {
        private readonly ExiftoolWrapper _exiftoolWrapper;
        private readonly string _connectionString;

        public AssetQueries(ExiftoolWrapper exiftoolWrapper,
            ScribeDBOptions scribeDBOptions)
        {
            _exiftoolWrapper = exiftoolWrapper;
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = scribeDBOptions.DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true
            }.ConnectionString;
        }

        public Task<AssetViewModel> PreviewAssetAsync(IFormFile file, CancellationToken cancellationToken)
        {
            return _exiftoolWrapper.PreviewAssetAsync(file, cancellationToken);
        }

        public async Task<PagedResponse<AssetShortViewModel>> GetShortAssetsAsync(
            AssetShortGetRequest request, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();

            read.CommandText = $"""
                WITH FilteredAssets AS (
                SELECT DISTINCT a.{TAssets_Id}, a.{TAssets_IsNSFW},
                    a.{TAssets_ThumbnailStorageKey},
                    a.{TAssets_Duration} IS NOT NULL AND
                        a.{TAssets_Duration} > 0 AS IsVideo,
                    a.{TAssets_UploadDate}
                FROM {TAssets} AS a
                LEFT JOIN {TAssetTags} AS at
                ON at.{TAssetTags_AssetId} = a.{TAssets_Id}
                LEFT JOIN {TTags} AS t
                ON t.{TTags_Id} = at.{TAssetTags_TagId} 
            """;

            var whereClauseAdded = false;

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                read.CommandText += $"""
                    JOIN (SELECT {TFTSAssets_RowId} FROM {TFTSAssets} WHERE {TFTSAssets} MATCH $search) AS afts
                    ON afts.{TFTSAssets_RowId} = a.{TAssets_Id}
                    LEFT JOIN {TAssetNodes} AS an
                    ON a.{TAssets_Id} = an.{TAssetNodes_AssetId}
                    LEFT JOIN (SELECT {TFTSAssetNodes_RowId} FROM {TFTSAssetNodes} WHERE {TFTSAssetNodes} MATCH $search) AS anfts
                    ON anfts.{TFTSAssetNodes_RowId} = an.{TAssetNodes_Id}
                    WHERE t.{TTags_Name} LIKE $likeSearch OR t.{TTags_Name} IS NULL 
                """;

                read.Parameters.AddWithValue("$likeSearch", $"%{request.Search}%");
                read.Parameters.AddWithValue("$search", "\"" + request.Search.Replace("\"", "\"\"") + "\"");
                whereClauseAdded = true;
            }

            if (request.HideNSFW)
            {
                read.CommandText += whereClauseAdded ? "ADD " : "WHERE ";
                read.CommandText += $"""
                    a.{TAssets_IsNSFW} = 0 
                """;
            }

            if (request.MediaKind.HasValue &&
                request.MediaKind.Value != MediaKind.Unknown)
            {
                read.CommandText += whereClauseAdded ? "ADD " : "WHERE ";
                read.CommandText += $"""
                    IsVideo = $isVideo 
                """;

                if (request.MediaKind.Value == MediaKind.Video)
                {
                    read.Parameters.AddWithValue("$isVideo", 1);
                }

                else
                {
                    read.Parameters.AddWithValue("$isVideo", 0);
                }
            }

            if (request.TagId.HasValue)
            {
                read.CommandText += whereClauseAdded ? "ADD " : "WHERE ";
                read.CommandText += $"""
                    t.{TTags_Id} = $tagId 
                """;

                read.Parameters.AddWithValue("$tagId", request.TagId.Value);
            }

            if (request.From.HasValue)
            {
                read.CommandText += whereClauseAdded ? "ADD " : "WHERE ";
                read.CommandText += $"""
                    a.{TAssets_UploadDate} >= $from 
                """;

                read.Parameters.AddWithValue("$from", request.From.Value);
            }

            if (request.To.HasValue)
            {
                read.CommandText += whereClauseAdded ? "ADD " : "WHERE ";
                read.CommandText += $"""
                    a.{TAssets_UploadDate} <= $to 
                """;

                read.Parameters.AddWithValue("$from", request.To.Value);
            }

            read.CommandText += $"""
                )
                SELECT *, COUNT(*) OVER() AS TotalCount
                FROM FilteredAssets
                ORDER BY {TAssets_UploadDate} DESC
                LIMIT $pageSize
                OFFSET $offset
            """;

            read.Parameters.AddWithValue("$pageSize", request.PageSize);
            read.Parameters.AddWithValue("$offset", request.PageSize * (request.PageNumber - 1));

            using var reader = await read.ExecuteReaderAsync(cancellationToken);

            var items = new List<AssetShortViewModel>();
            var result = new PagedResponse<AssetShortViewModel>();
            int? totalCount = null;

            while (await reader.ReadAsync(cancellationToken))
            {
                if (!totalCount.HasValue)
                {
                    totalCount = reader.GetInt32(5);
                }

                items.Add(new AssetShortViewModel
                {
                    Id = reader.GetInt64(0),
                    IsNSFW = reader.GetInt16(1) > 0,
                    ThumbnailStorageKey = reader.GetString(2),
                    IsVideo = reader.GetInt16(3) > 0
                });
            }

            result.Items = items;
            result.TotalCount = totalCount ?? 0;

            return result;
        }
    }
}
