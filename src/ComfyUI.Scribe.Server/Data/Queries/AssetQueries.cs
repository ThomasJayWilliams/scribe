using System.Text.Json;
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

        public async Task<AssetViewModel> GetAssetByIdAsync(long id, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();

            read.CommandText = $"""
                SELECT a.*,
                    n.{TAssetNodes_ComfyUIId},
                    n.{TAssetNodes_Title},
                    n.{TAssetNodes_ClassType},
                    n.{TAssetNodes_Inputs},
                    t.{TTags_Name},
                    t.{TTags_Color}
                FROM {TAssets} AS a
                LEFT JOIN {TAssetNodes} AS n
                ON n.{TAssetNodes_AssetId} = $id
                LEFT JOIN {TAssetTags} AS at
                ON at.{TAssetTags_AssetId} = a.Id
                LEFT JOIN {TTags} AS t
                ON t.{TTags_Id} = at.{TAssetTags_TagId}
                WHERE a.{TAssets_Id} = $id
            """;
            read.Parameters.AddWithValue("$id", id);

            using var reader = await read.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(ErrorCode.AssetNotFound,
                    "Asset is not found.", StatusCodes.Status404NotFound);
            }

            var result = new AssetViewModel
            {
                Id = reader.GetInt64(0),
                FileName = reader.GetString(1),
                FileType = reader.GetString(2),
                MIMEType = reader.GetString(3),
                ContentHash = reader.GetString(4),
                IsNSFW = reader.GetInt16(5) > 0,
                SizeBytes = reader.GetInt64(6),
                Comment = reader.IsDBNull(7)
                    ? null
                    : reader.GetString(7),
                AssetStorageKey = reader.GetString(8),
                ThumbnailStorageKey = reader.GetString(9),
                PixelWidth = reader.GetInt32(10),
                PixelHeight = reader.GetInt32(11),
                Duration = reader.IsDBNull(12)
                    ? null
                    : reader.GetDouble(12),
                Megapixels = reader.IsDBNull(13)
                    ? null
                    : reader.GetDouble(13),
                FrameRate = reader.IsDBNull(14)
                    ? null
                    : reader.GetDouble(14),
                UploadDate = reader.GetInt64(15)
            };

            var nodes = new List<AssetNodeModel>();
            var tags = new List<TagViewModel>();

            do
            {
                if (!await reader.IsDBNullAsync(16, cancellationToken))
                {
                    nodes.Add(new AssetNodeModel
                    {
                        ComfyUIId = reader.GetString(16),
                        Title = reader.GetString(17),
                        ClassType = reader.GetString(18),
                        Inputs = JsonDocument.Parse(reader.GetString(19))
                    });
                }

                if (!await reader.IsDBNullAsync(20, cancellationToken))
                {
                    tags.Add(new TagViewModel
                    {
                        Name = reader.GetString(20),
                        Color = reader.GetString(21)
                    });
                }
            } while (await reader.ReadAsync(cancellationToken));

            result.ComfyUINodes = nodes;
            result.Tags = tags;

            return result;
        }

        public async Task<PagedResponse<AssetShortViewModel>> GetShortAssetsAsync(
            AssetShortGetRequest request, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();

            read.CommandText = $"""
                WITH Base AS (
                SELECT DISTINCT *
                FROM {TAssets})
            """;

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                read.CommandText = $"""
                    WITH
                    FilteredByAssetFTS AS (
                        SELECT DISTINCT a.*
                        FROM {TAssets} AS a
                        JOIN (SELECT {TFTSAssets_RowId} FROM {TFTSAssets} WHERE {TFTSAssets} MATCH $search) AS afts
                        ON afts.{TFTSAssets_RowId} = a.{TAssets_Id}),
                    FilteredByAssetNodeFTS AS (
                        SELECT DISTINCT a.*
                        FROM {TAssets} AS a
                        JOIN {TAssetNodes} AS an
                        ON a.{TAssets_Id} = an.{TAssetNodes_AssetId}
                        JOIN (SELECT {TFTSAssetNodes_RowId} FROM {TFTSAssetNodes} WHERE {TFTSAssetNodes} MATCH $search) AS anfts
                        ON anfts.{TFTSAssetNodes_RowId} = an.{TAssetNodes_Id}),
                    FilteredByTag AS (
                        SELECT DISTINCT a.*
                        FROM {TAssets} AS a
                        JOIN {TAssetTags} AS at
                        ON at.{TAssetTags_AssetId} = a.{TAssets_Id}
                        JOIN {TTags} AS t
                        ON t.{TTags_Id} = at.{TAssetTags_TagId} 
                        WHERE t.{TTags_Name} LIKE $likeSearch OR t.{TTags_Name} IS NULL),
                    Base AS (
                        SELECT DISTINCT * FROM FilteredByAssetFTS
                        UNION
                        SELECT DISTINCT * FROM FilteredByAssetNodeFTS
                        UNION
                        SELECT DISTINCT * FROM FilteredByTag)
                """;

                read.Parameters.AddWithValue("$likeSearch", $"%{request.Search}%");
                read.Parameters.AddWithValue("$search", "\"" + request.Search.Replace("\"", "\"\"") + "\"");
            }

            if (request.Filter is not null)
            {
                read.CommandText += $"""
                    , Filtered AS (
                        SELECT * FROM Base
                        WHERE 
                """;

                var firstClause = true;

                if (request.Filter.HideNSFW)
                {
                    read.CommandText += $"""{TAssets_IsNSFW} = 0 """;
                    firstClause = false;
                }

                if (request.Filter.MediaKind.HasValue &&
                    request.Filter.MediaKind.Value != MediaKind.Unknown)
                {
                    if (!firstClause)
                    {
                        read.CommandText += "AND ";
                    }

                    if (request.Filter.MediaKind.Value == MediaKind.Video)
                    {
                        read.CommandText += $"""{TAssets_Duration} IS NOT NULL AND {TAssets_Duration} > 0 """;
                    }

                    else
                    {
                        read.CommandText += $"""{TAssets_Duration} IS NULL OR {TAssets_Duration} = 0 """;
                    }

                    firstClause = false;
                }

                if (request.Filter.TagId.HasValue)
                {
                    if (!firstClause)
                    {
                        read.CommandText += "AND ";
                    }

                    read.CommandText += $"""{TTags_Id} = $tagId """;
                    read.Parameters.AddWithValue("$tagId", request.Filter.TagId.Value);

                    firstClause = false;
                }

                if (request.Filter.From.HasValue)
                {
                    if (!firstClause)
                    {
                        read.CommandText += "AND ";
                    }

                    read.CommandText += $"""{TAssets_UploadDate} >= $from """;
                    read.Parameters.AddWithValue("$from", request.Filter.From.Value);

                    firstClause = false;
                }

                if (request.Filter.To.HasValue)
                {
                    if (!firstClause)
                    {
                        read.CommandText += "AND ";
                    }

                    read.CommandText += $"""{TAssets_UploadDate} <= $to """;
                    read.Parameters.AddWithValue("$from", request.Filter.To.Value);

                    firstClause = false;
                }

                read.CommandText += ") ";
            }

            var unionToSelectFrom = request.Filter is null
                ? "Base"
                : "Filtered";

            read.CommandText += $"""
                SELECT DISTINCT {TAssets_Id},
                    {TAssets_IsNSFW},
                    {TAssets_ThumbnailStorageKey},
                    {TAssets_AssetStorageKey},
                    {TAssets_UploadDate},
                    {TAssets_Duration} IS NOT NULL AND
                        {TAssets_Duration} > 0 AS IsVideo, 
                    COUNT(*) OVER() AS TotalCount
                FROM {unionToSelectFrom}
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
                    totalCount = reader.GetInt32(6);
                }

                items.Add(new AssetShortViewModel
                {
                    Id = reader.GetInt64(0),
                    IsNSFW = reader.GetInt16(1) > 0,
                    ThumbnailStorageKey = reader.GetString(2),
                    AssetStorageKey = reader.GetString(3),
                    IsVideo = reader.GetInt16(5) > 0
                });
            }

            result.Items = items;
            result.TotalCount = totalCount ?? 0;

            return result;
        }
    }
}
