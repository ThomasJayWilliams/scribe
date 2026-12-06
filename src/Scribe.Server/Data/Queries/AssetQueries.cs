using System.Text.Json;
using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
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
            _connectionString = SqliteHelper.BuildConnectionString(scribeDBOptions.DatabasePath);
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

            // Prefer Exif Workflow (UI); fall back to Prompt. Never wrap in a Scribe envelope.
            string? exported;
            try
            {
                exported = await _exiftoolWrapper.ReadWorkflowAsync(content, cancellationToken);
                if (string.IsNullOrWhiteSpace(exported))
                {
                    exported = await _exiftoolWrapper.ReadPromptAsync(content, cancellationToken);
                }
            }
            catch (InvalidOperationException)
            {
                throw new ServerException(ErrorCode.AssetWorkflowFailed,
                    "The workflow could not be exported.", StatusCodes.Status500InternalServerError);
            }

            if (string.IsNullOrWhiteSpace(exported))
            {
                throw new ServerException(ErrorCode.AssetHasNoWorkflow,
                    "This asset has no workflow or prompt.", StatusCodes.Status404NotFound);
            }

            return new AssetWorkflowResult(exported, WorkflowDownloadName(fileName));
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
        /// Export Workflow JSON from an unsaved preview upload (Cloud Preview → Export WF).
        /// </summary>
        public async Task<AssetWorkflowResult> ExportPreviewWorkflowAsync(
            IFormFile file,
            CancellationToken cancellationToken)
        {
            if (file is null || file.Length <= 0)
            {
                throw new ServerException(
                    ErrorCode.FailedToExtractMetadata,
                    "Asset file is required.",
                    StatusCodes.Status400BadRequest);
            }

            var content = await FormFileBytes.ReadAllAsync(file, cancellationToken);

            // Prefer Exif Workflow (UI); fall back to Prompt. Never wrap in a Scribe envelope.
            string? exported;
            try
            {
                exported = await _exiftoolWrapper.ReadWorkflowAsync(content, cancellationToken);
                if (string.IsNullOrWhiteSpace(exported))
                {
                    exported = await _exiftoolWrapper.ReadPromptAsync(content, cancellationToken);
                }
            }
            catch (InvalidOperationException)
            {
                throw new ServerException(
                    ErrorCode.AssetWorkflowFailed,
                    "The workflow could not be exported.",
                    StatusCodes.Status500InternalServerError);
            }

            if (string.IsNullOrWhiteSpace(exported))
            {
                throw new ServerException(
                    ErrorCode.AssetHasNoWorkflow,
                    "This asset has no workflow or prompt.",
                    StatusCodes.Status404NotFound);
            }

            return new AssetWorkflowResult(exported, WorkflowDownloadName(file.FileName));
        }

        /// <summary>
        /// Strip metadata from an unsaved preview upload (Cloud output Preview → Publish).
        /// </summary>
        public async Task<AssetPublishResult> PublishPreviewAsync(
            IFormFile file,
            CancellationToken cancellationToken)
        {
            if (file is null || file.Length <= 0)
            {
                throw new ServerException(
                    ErrorCode.FailedToExtractMetadata,
                    "Asset file is required.",
                    StatusCodes.Status400BadRequest);
            }

            var content = await FormFileBytes.ReadAllAsync(file, cancellationToken);

            var mimeType = string.IsNullOrWhiteSpace(file.ContentType)
                ? "application/octet-stream"
                : file.ContentType;
            var fileName = string.IsNullOrWhiteSpace(file.FileName)
                ? "published" + ExiftoolWrapper.ExtensionFor(mimeType)
                : Path.GetFileName(file.FileName);

            try
            {
                var cleaned = await _exiftoolWrapper.StripAllAsync(content, mimeType, cancellationToken);
                return new AssetPublishResult(cleaned, mimeType, fileName);
            }
            catch (InvalidOperationException)
            {
                throw new ServerException(
                    ErrorCode.AssetPublishFailed,
                    "The asset could not be published.",
                    StatusCodes.Status500InternalServerError);
            }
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

            // Separate queries avoid the nodes×tags cartesian product from a triple JOIN.
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TAssets_Id},
                    {TAssets_FileName},
                    {TAssets_FileType},
                    {TAssets_MIMEType},
                    {TAssets_ContentHash},
                    {TAssets_IsNSFW},
                    {TAssets_SizeBytes},
                    {TAssets_Comment},
                    {TAssets_AssetStorageKey},
                    {TAssets_ThumbnailStorageKey},
                    {TAssets_PixelWidth},
                    {TAssets_PixelHeight},
                    {TAssets_Duration},
                    {TAssets_Megapixels},
                    {TAssets_FrameRate},
                    {TAssets_UploadDate},
                    {TAssets_HasWorkflow},
                    {TAssets_HasPrompt}
                FROM {TAssets}
                WHERE {TAssets_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            AssetViewModel result;
            await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new ServerException(ErrorCode.AssetNotFound,
                        "Asset is not found.", StatusCodes.Status404NotFound);
                }

                result = new AssetViewModel
                {
                    Id = reader.GetInt64(0),
                    FileName = reader.GetString(1),
                    FileType = reader.GetString(2),
                    MIMEType = reader.GetString(3),
                    ContentHash = reader.GetString(4),
                    IsNSFW = reader.GetInt16(5) > 0,
                    SizeBytes = reader.GetInt64(6),
                    Comment = reader.IsDBNull(7) ? null : reader.GetString(7),
                    AssetStorageKey = reader.GetString(8),
                    ThumbnailStorageKey = reader.GetString(9),
                    PixelWidth = reader.GetInt32(10),
                    PixelHeight = reader.GetInt32(11),
                    Duration = reader.IsDBNull(12) ? null : reader.GetDouble(12),
                    Megapixels = reader.IsDBNull(13) ? null : reader.GetDouble(13),
                    FrameRate = reader.IsDBNull(14) ? null : reader.GetDouble(14),
                    UploadDate = reader.GetInt64(15),
                    HasWorkflow = reader.GetInt16(16) > 0,
                    HasPrompt = reader.GetInt16(17) > 0
                };
            }

            var nodes = await ReadNodesAsync(connection, id, cancellationToken);
            var tags = await ReadTagsAsync(connection, id, cancellationToken);

            result.ComfyUINodes = nodes;
            result.Tags = tags;

            return result;
        }

        /// <summary>
        /// Nodes-only payload for Compare (skips tags and asset metadata).
        /// </summary>
        public async Task<IReadOnlyList<AssetNodeModel>> GetAssetNodesAsync(
            long id,
            CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var exists = connection.CreateCommand();
            exists.CommandText = $"""
                SELECT 1 FROM {TAssets} WHERE {TAssets_Id} = $id
                """;
            exists.Parameters.AddWithValue("$id", id);
            var found = await exists.ExecuteScalarAsync(cancellationToken);
            if (found is null || found is DBNull)
            {
                throw new ServerException(ErrorCode.AssetNotFound,
                    "Asset is not found.", StatusCodes.Status404NotFound);
            }

            return await ReadNodesAsync(connection, id, cancellationToken);
        }

        /// <summary>
        /// Lightweight fields for Cloud run / output tagging / input upload — skips nodes and tags.
        /// </summary>
        public async Task<(string FileName, string StorageKey, string MimeType, bool HasPrompt)> GetCloudFieldsAsync(
            long id,
            CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TAssets_FileName},
                    {TAssets_AssetStorageKey},
                    {TAssets_MIMEType},
                    {TAssets_HasPrompt}
                FROM {TAssets}
                WHERE {TAssets_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(ErrorCode.AssetNotFound,
                    "Asset is not found.", StatusCodes.Status404NotFound);
            }

            var fileName = reader.IsDBNull(0) ? "asset" : reader.GetString(0);
            var storageKey = reader.GetString(1);
            var mimeType = reader.IsDBNull(2) ? "application/octet-stream" : reader.GetString(2);
            var hasPrompt = reader.GetInt16(3) > 0;

            if (string.IsNullOrWhiteSpace(storageKey))
            {
                throw new ServerException(ErrorCode.AssetNotFound,
                    "Asset is not found.", StatusCodes.Status404NotFound);
            }

            return (
                string.IsNullOrWhiteSpace(fileName) ? "asset" : fileName,
                storageKey,
                string.IsNullOrWhiteSpace(mimeType) ? "application/octet-stream" : mimeType,
                hasPrompt);
        }

        private static async Task<List<AssetNodeModel>> ReadNodesAsync(
            SqliteConnection connection,
            long assetId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TAssetNodes_ComfyUIId},
                    {TAssetNodes_Title},
                    {TAssetNodes_ClassType},
                    {TAssetNodes_Inputs}
                FROM {TAssetNodes}
                WHERE {TAssetNodes_AssetId} = $id
                """;
            read.Parameters.AddWithValue("$id", assetId);

            var nodes = new List<AssetNodeModel>();
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                JsonElement? inputs = null;
                if (!reader.IsDBNull(3))
                {
                    var inputsJson = reader.GetString(3);
                    if (!string.IsNullOrWhiteSpace(inputsJson))
                    {
                        // Parse + clone + dispose so Compare/sidebar loads do not retain JsonDocuments.
                        using var document = JsonDocument.Parse(inputsJson);
                        inputs = document.RootElement.Clone();
                    }
                }

                nodes.Add(new AssetNodeModel
                {
                    ComfyUIId = reader.GetString(0),
                    Title = reader.GetString(1),
                    ClassType = reader.GetString(2),
                    Inputs = inputs
                });
            }

            return nodes;
        }

        private static async Task<List<TagViewModel>> ReadTagsAsync(
            SqliteConnection connection,
            long assetId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT t.{TTags_Id}, t.{TTags_Name}, t.{TTags_Color}
                FROM {TAssetTags} AS at
                JOIN {TTags} AS t ON t.{TTags_Id} = at.{TAssetTags_TagId}
                WHERE at.{TAssetTags_AssetId} = $id
                """;
            read.Parameters.AddWithValue("$id", assetId);

            var tags = new List<TagViewModel>();
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                tags.Add(new TagViewModel
                {
                    Id = reader.GetInt64(0),
                    Name = reader.GetString(1),
                    Color = reader.GetString(2)
                });
            }

            return tags;
        }

        public async Task<PagedResponse<AssetShortViewModel>> GetShortAssetsAsync(
            AssetShortGetRequest request, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            var source = ApplyAssetListSource(read, request);

            read.CommandText += $"""
                SELECT {TAssets_Id},
                    {TAssets_IsNSFW},
                    {TAssets_ThumbnailStorageKey},
                    {TAssets_AssetStorageKey},
                    {TAssets_UploadDate},
                    {TAssets_FileName},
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
                    totalCount = reader.GetInt32(7);
                }

                items.Add(new AssetShortViewModel
                {
                    Id = reader.GetInt64(0),
                    IsNSFW = reader.GetInt16(1) > 0,
                    ThumbnailStorageKey = reader.GetString(2),
                    AssetStorageKey = reader.GetString(3),
                    FileName = reader.IsDBNull(5) ? null : reader.GetString(5),
                    IsVideo = reader.GetInt16(6) > 0
                });
            }

            result.Items = items;
            result.TotalCount = totalCount ?? 0;

            return result;
        }

        // Columns required by the short gallery list — avoid SELECT * materialization.
        private const string ShortListColumns = $"""
            {TAssets_Id},
            {TAssets_IsNSFW},
            {TAssets_ThumbnailStorageKey},
            {TAssets_AssetStorageKey},
            {TAssets_UploadDate},
            {TAssets_Duration},
            {TAssets_FileName}
            """;

        /// <summary>
        /// Builds the shared Base / Filtered CTE used by the short list and place endpoints.
        /// Returns the CTE alias to SELECT FROM (Base or Filtered).
        /// </summary>
        private static string ApplyAssetListSource(SqliteCommand read, AssetShortGetRequest request)
        {
            read.CommandText = $"""
                WITH Base AS (
                SELECT {ShortListColumns}
                FROM {TAssets})
            """;

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                read.CommandText = $"""
                    WITH
                    FilteredByAssetFTS AS (
                        SELECT a.{TAssets_Id}, a.{TAssets_IsNSFW}, a.{TAssets_ThumbnailStorageKey},
                            a.{TAssets_AssetStorageKey}, a.{TAssets_UploadDate}, a.{TAssets_Duration},
                            a.{TAssets_FileName}
                        FROM {TAssets} AS a
                        JOIN (SELECT {TFTSAssets_RowId} FROM {TFTSAssets} WHERE {TFTSAssets} MATCH $search) AS afts
                        ON afts.{TFTSAssets_RowId} = a.{TAssets_Id}),
                    FilteredByAssetNodeFTS AS (
                        SELECT DISTINCT a.{TAssets_Id}, a.{TAssets_IsNSFW}, a.{TAssets_ThumbnailStorageKey},
                            a.{TAssets_AssetStorageKey}, a.{TAssets_UploadDate}, a.{TAssets_Duration},
                            a.{TAssets_FileName}
                        FROM {TAssets} AS a
                        JOIN {TAssetNodes} AS an
                        ON a.{TAssets_Id} = an.{TAssetNodes_AssetId}
                        JOIN (SELECT {TFTSAssetNodes_RowId} FROM {TFTSAssetNodes} WHERE {TFTSAssetNodes} MATCH $search) AS anfts
                        ON anfts.{TFTSAssetNodes_RowId} = an.{TAssetNodes_Id}),
                    FilteredByTag AS (
                        SELECT DISTINCT a.{TAssets_Id}, a.{TAssets_IsNSFW}, a.{TAssets_ThumbnailStorageKey},
                            a.{TAssets_AssetStorageKey}, a.{TAssets_UploadDate}, a.{TAssets_Duration},
                            a.{TAssets_FileName}
                        FROM {TAssets} AS a
                        JOIN {TAssetTags} AS at
                        ON at.{TAssetTags_AssetId} = a.{TAssets_Id}
                        JOIN {TTags} AS t
                        ON t.{TTags_Id} = at.{TAssetTags_TagId} 
                        WHERE t.{TTags_Name} LIKE $likeSearch OR t.{TTags_Name} IS NULL),
                    Base AS (
                        SELECT * FROM FilteredByAssetFTS
                        UNION
                        SELECT * FROM FilteredByAssetNodeFTS
                        UNION
                        SELECT * FROM FilteredByTag)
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

                if (request.Filter.ProjectId is > 0)
                {
                    if (!string.IsNullOrWhiteSpace(request.Filter.ProjectAssetRole))
                    {
                        var role = ProjectNames.NormalizeRole(request.Filter.ProjectAssetRole);
                        filterClauses.Add($"""
                            EXISTS (
                                SELECT 1 FROM {TProjectAssets} AS pa
                                WHERE pa.{TProjectAssets_AssetId} = Base.{TAssets_Id}
                                  AND pa.{TProjectAssets_ProjectId} = $projectId
                                  AND pa.{TProjectAssets_Role} = $projectAssetRole)
                            """);
                        read.Parameters.AddWithValue("$projectAssetRole", role);
                    }
                    else
                    {
                        filterClauses.Add($"""
                            EXISTS (
                                SELECT 1 FROM {TProjectAssets} AS pa
                                WHERE pa.{TProjectAssets_AssetId} = Base.{TAssets_Id}
                                  AND pa.{TProjectAssets_ProjectId} = $projectId)
                            """);
                    }

                    read.Parameters.AddWithValue("$projectId", request.Filter.ProjectId.Value);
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

    }
}
