using System.Text.Json;
using Microsoft.Data.Sqlite;
using static ComfyUI.Scribe.Server.DataConstants;

namespace ComfyUI.Scribe.Server
{
    public sealed class AssetQueries
    {
        private readonly ExiftoolWrapper _exiftoolWrapper;
        private readonly SeaweedFSClient _seaweedFSClient;
        private readonly string _connectionString;

        public AssetQueries(ExiftoolWrapper exiftoolWrapper,
            SeaweedFSClient seaweedFSClient,
            ScribeDBOptions scribeDBOptions)
        {
            _exiftoolWrapper = exiftoolWrapper;
            _seaweedFSClient = seaweedFSClient;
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

        /// <summary>
        /// Loads asset bytes from Seaweed, extracts the ExifTool Workflow tag, and returns that JSON
        /// for download (v1 GET /api/files/{id}/workflow intent). Does not rebuild from AssetNodes.
        /// </summary>
        public async Task<AssetWorkflowResult> ExportWorkflowAsync(long id, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TAssets_FileName},
                    {TAssets_AssetStorageKey}
                FROM {TAssets}
                WHERE {TAssets_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(ErrorCode.AssetNotFound,
                    "Asset is not found.", StatusCodes.Status404NotFound);
            }

            var fileName = reader.GetString(0);
            var storageKey = reader.GetString(1);

            byte[] content;
            try
            {
                content = await _seaweedFSClient.ReadAsync(storageKey, cancellationToken);
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException)
            {
                throw new ServerException(ErrorCode.AssetWorkflowFailed,
                    "The workflow could not be exported.", StatusCodes.Status500InternalServerError);
            }

            string? workflow;
            try
            {
                workflow = await _exiftoolWrapper.ReadWorkflowAsync(content, cancellationToken);
            }
            catch (InvalidOperationException)
            {
                throw new ServerException(ErrorCode.AssetWorkflowFailed,
                    "The workflow could not be exported.", StatusCodes.Status500InternalServerError);
            }

            if (string.IsNullOrWhiteSpace(workflow))
            {
                throw new ServerException(ErrorCode.AssetHasNoWorkflow,
                    "This asset has no workflow.", StatusCodes.Status404NotFound);
            }

            return new AssetWorkflowResult(workflow, WorkflowDownloadName(fileName));
        }

        private static string WorkflowDownloadName(string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return "workflow.json";
            }

            var stem = Path.GetFileNameWithoutExtension(fileName.Trim());
            if (string.IsNullOrWhiteSpace(stem))
            {
                return "workflow.json";
            }

            return stem + ".json";
        }

        /// <summary>
        /// Loads the asset from Seaweed and returns bytes with metadata stripped via ExifTool
        /// (same intent as v1 GET /api/files/{id}/publish). Returns file content, not a storage key.
        /// </summary>
        public async Task<AssetPublishResult> PublishAssetAsync(long id, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TAssets_FileName},
                    {TAssets_MIMEType},
                    {TAssets_AssetStorageKey}
                FROM {TAssets}
                WHERE {TAssets_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(ErrorCode.AssetNotFound,
                    "Asset is not found.", StatusCodes.Status404NotFound);
            }

            var fileName = reader.GetString(0);
            var mimeType = reader.GetString(1);
            var storageKey = reader.GetString(2);

            byte[] content;
            try
            {
                content = await _seaweedFSClient.ReadAsync(storageKey, cancellationToken);
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException)
            {
                throw new ServerException(ErrorCode.AssetPublishFailed,
                    "The asset could not be published.", StatusCodes.Status500InternalServerError);
            }

            try
            {
                var cleaned = await _exiftoolWrapper.StripAllAsync(content, mimeType, cancellationToken);
                return new AssetPublishResult(cleaned, mimeType, fileName);
            }
            catch (InvalidOperationException)
            {
                throw new ServerException(ErrorCode.AssetPublishFailed,
                    "The asset could not be published.", StatusCodes.Status500InternalServerError);
            }
        }

        public async Task<AssetViewModel> GetAssetByIdAsync(long id, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();

            read.CommandText = $"""
                SELECT a.{TAssets_Id},
                    a.{TAssets_FileName},
                    a.{TAssets_FileType},
                    a.{TAssets_MIMEType},
                    a.{TAssets_ContentHash},
                    a.{TAssets_IsNSFW},
                    a.{TAssets_SizeBytes},
                    a.{TAssets_Comment},
                    a.{TAssets_AssetStorageKey},
                    a.{TAssets_ThumbnailStorageKey},
                    a.{TAssets_PixelWidth},
                    a.{TAssets_PixelHeight},
                    a.{TAssets_Duration},
                    a.{TAssets_Megapixels},
                    a.{TAssets_FrameRate},
                    a.{TAssets_UploadDate},
                    a.{TAssets_HasWorkflow},
                    n.{TAssetNodes_ComfyUIId},
                    n.{TAssetNodes_Title},
                    n.{TAssetNodes_ClassType},
                    n.{TAssetNodes_Inputs},
                    t.{TTags_Id},
                    t.{TTags_Name},
                    t.{TTags_Color}
                FROM {TAssets} AS a
                LEFT JOIN {TAssetNodes} AS n
                ON n.{TAssetNodes_AssetId} = $id
                LEFT JOIN {TAssetTags} AS at
                ON at.{TAssetTags_AssetId} = a.{TAssets_Id}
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
                UploadDate = reader.GetInt64(15),
                HasWorkflow = reader.GetInt16(16) > 0
            };

            var nodes = new List<AssetNodeModel>();
            var tags = new List<TagViewModel>();
            var seenNodeIds = new HashSet<string>(StringComparer.Ordinal);
            var seenTagIds = new HashSet<long>();

            do
            {
                if (!await reader.IsDBNullAsync(17, cancellationToken))
                {
                    var comfyUIId = reader.GetString(17);

                    if (seenNodeIds.Add(comfyUIId))
                    {
                        JsonDocument? inputs = null;
                        if (!await reader.IsDBNullAsync(20, cancellationToken))
                        {
                            var inputsJson = reader.GetString(20);
                            if (!string.IsNullOrWhiteSpace(inputsJson))
                            {
                                inputs = JsonDocument.Parse(inputsJson);
                            }
                        }

                        nodes.Add(new AssetNodeModel
                        {
                            ComfyUIId = comfyUIId,
                            Title = reader.GetString(18),
                            ClassType = reader.GetString(19),
                            Inputs = inputs
                        });
                    }
                }

                if (!await reader.IsDBNullAsync(21, cancellationToken))
                {
                    var tagId = reader.GetInt64(21);

                    if (seenTagIds.Add(tagId))
                    {
                        tags.Add(new TagViewModel
                        {
                            Id = tagId,
                            Name = reader.GetString(22),
                            Color = reader.GetString(23)
                        });
                    }
                }
            } while (await reader.ReadAsync(cancellationToken));

            result.ComfyUINodes = nodes;
            result.Tags = tags;

            return result;
        }

        /// <summary>
        /// Gallery place for an asset under the same filters/search as the short list.
        /// Order matches the gallery: UploadDate DESC, Id DESC. Previous = newer neighbor;
        /// next = older neighbor. Index is null when the asset is outside the filtered set.
        /// </summary>
        public async Task<AssetPlaceViewModel> GetAssetPlaceAsync(
            long id,
            AssetShortGetRequest request,
            CancellationToken cancellationToken)
        {
            request ??= new AssetShortGetRequest();

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var exists = connection.CreateCommand();
            exists.CommandText = $"""
                SELECT {TAssets_UploadDate}
                FROM {TAssets}
                WHERE {TAssets_Id} = $id
                """;
            exists.Parameters.AddWithValue("$id", id);
            var uploadDateObj = await exists.ExecuteScalarAsync(cancellationToken);
            if (uploadDateObj is null or DBNull)
            {
                throw new ServerException(ErrorCode.AssetNotFound,
                    "Asset is not found.", StatusCodes.Status404NotFound);
            }

            var uploadDate = Convert.ToInt64(uploadDateObj);

            await using var place = connection.CreateCommand();
            var source = ApplyAssetListSource(place, request);

            // Sort keys: newer UploadDate first; Id DESC breaks ties (stable with list ORDER BY).
            const string beforeCurrent = $"""
                (s.{TAssets_UploadDate} > $uploadDate
                    OR (s.{TAssets_UploadDate} = $uploadDate AND s.{TAssets_Id} > $id))
                """;
            const string afterCurrent = $"""
                (s.{TAssets_UploadDate} < $uploadDate
                    OR (s.{TAssets_UploadDate} = $uploadDate AND s.{TAssets_Id} < $id))
                """;

            place.CommandText += $"""
                SELECT
                    (SELECT COUNT(*) FROM {source}) AS TotalCount,
                    (SELECT COUNT(*) FROM {source} AS s WHERE s.{TAssets_Id} = $id) AS IsMember,
                    (SELECT COUNT(*) FROM {source} AS s WHERE {beforeCurrent}) AS HigherCount,
                    (SELECT s.{TAssets_Id} FROM {source} AS s
                        WHERE {beforeCurrent}
                        ORDER BY s.{TAssets_UploadDate} ASC, s.{TAssets_Id} ASC
                        LIMIT 1) AS PreviousId,
                    (SELECT s.{TAssets_Id} FROM {source} AS s
                        WHERE {afterCurrent}
                        ORDER BY s.{TAssets_UploadDate} DESC, s.{TAssets_Id} DESC
                        LIMIT 1) AS NextId
                """;
            place.Parameters.AddWithValue("$id", id);
            place.Parameters.AddWithValue("$uploadDate", uploadDate);

            long total;
            long isMember;
            long higher;
            long? previousId;
            long? nextId;

            await using (var reader = await place.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    return new AssetPlaceViewModel { Index = null, Total = 0 };
                }

                total = reader.GetInt64(0);
                isMember = reader.GetInt64(1);
                higher = reader.GetInt64(2);
                previousId = reader.IsDBNull(3) ? null : reader.GetInt64(3);
                nextId = reader.IsDBNull(4) ? null : reader.GetInt64(4);
            }

            if (isMember == 0)
            {
                return new AssetPlaceViewModel { Index = null, Total = total };
            }

            return new AssetPlaceViewModel
            {
                Index = higher + 1,
                Total = total,
                Previous = previousId is long prev
                    ? await ReadShortAssetAsync(connection, prev, cancellationToken)
                    : null,
                Next = nextId is long next
                    ? await ReadShortAssetAsync(connection, next, cancellationToken)
                    : null
            };
        }

        public async Task<PagedResponse<AssetShortViewModel>> GetShortAssetsAsync(
            AssetShortGetRequest request, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            var source = ApplyAssetListSource(read, request);

            read.CommandText += $"""
                SELECT DISTINCT {TAssets_Id},
                    {TAssets_IsNSFW},
                    {TAssets_ThumbnailStorageKey},
                    {TAssets_AssetStorageKey},
                    {TAssets_UploadDate},
                    {TAssets_Duration} IS NOT NULL AND
                        {TAssets_Duration} > 0 AS IsVideo, 
                    COUNT(*) OVER() AS TotalCount
                FROM {source}
                ORDER BY {TAssets_UploadDate} DESC, {TAssets_Id} DESC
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

        /// <summary>
        /// Builds the shared Base / Filtered CTE used by the short list and place endpoints.
        /// Returns the CTE alias to SELECT FROM (Base or Filtered).
        /// </summary>
        private static string ApplyAssetListSource(SqliteCommand read, AssetShortGetRequest request)
        {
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

            var useFiltered = false;

            if (request.Filter is not null)
            {
                var filterClauses = new List<string>();

                if (request.Filter.HideNSFW)
                {
                    filterClauses.Add($"""{TAssets_IsNSFW} = 0""");
                }

                if (request.Filter.MediaKind.HasValue &&
                    request.Filter.MediaKind.Value != MediaKind.Unknown)
                {
                    if (request.Filter.MediaKind.Value == MediaKind.Video)
                    {
                        filterClauses.Add(
                            $"""({TAssets_Duration} IS NOT NULL AND {TAssets_Duration} > 0)""");
                    }
                    else
                    {
                        // Parentheses required so OR does not defeat AND NSFW / TagId / date clauses.
                        filterClauses.Add(
                            $"""({TAssets_Duration} IS NULL OR {TAssets_Duration} = 0)""");
                    }
                }

                if (request.Filter.TagId.HasValue)
                {
                    // Base is Assets-only; TTags_Id/"Id" would otherwise compare Assets.Id.
                    filterClauses.Add($"""
                        EXISTS (
                            SELECT 1 FROM {TAssetTags} AS at
                            WHERE at.{TAssetTags_AssetId} = Base.{TAssets_Id}
                              AND at.{TAssetTags_TagId} = $tagId)
                        """);
                    read.Parameters.AddWithValue("$tagId", request.Filter.TagId.Value);
                }

                if (request.Filter.From.HasValue)
                {
                    filterClauses.Add($"""{TAssets_UploadDate} >= $from""");
                    read.Parameters.AddWithValue("$from", request.Filter.From.Value);
                }

                if (request.Filter.To.HasValue)
                {
                    filterClauses.Add($"""{TAssets_UploadDate} <= $to""");
                    read.Parameters.AddWithValue("$to", request.Filter.To.Value);
                }

                // MediaKind=Unknown (and any Filter with no predicates) must not emit empty WHERE.
                if (filterClauses.Count > 0)
                {
                    useFiltered = true;
                    read.CommandText += $"""
                        , Filtered AS (
                            SELECT * FROM Base
                            WHERE {string.Join(" AND ", filterClauses)}) 
                        """;
                }
            }

            return useFiltered ? "Filtered" : "Base";
        }

        private static async Task<AssetShortViewModel?> ReadShortAssetAsync(
            SqliteConnection connection,
            long id,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TAssets_Id},
                    {TAssets_IsNSFW},
                    {TAssets_ThumbnailStorageKey},
                    {TAssets_AssetStorageKey},
                    {TAssets_Duration} IS NOT NULL AND
                        {TAssets_Duration} > 0 AS IsVideo
                FROM {TAssets}
                WHERE {TAssets_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            return new AssetShortViewModel
            {
                Id = reader.GetInt64(0),
                IsNSFW = reader.GetInt16(1) > 0,
                ThumbnailStorageKey = reader.GetString(2),
                AssetStorageKey = reader.GetString(3),
                IsVideo = reader.GetInt16(4) > 0
            };
        }
    }
}
