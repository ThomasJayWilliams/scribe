using System;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class ComfyCloudJobQueries
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly string _connectionString;

        public ComfyCloudJobQueries(ScribeDBOptions options)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);
        }

        // Keep FROM/JOIN in one fragment — never concatenate so "…SourceAssetIdWHERE" cannot glue.
        private static readonly string JobFromClause = $"""
            FROM {TComfyCloudJobs} AS j
            LEFT JOIN {TAssets} AS a ON a.{TAssets_Id} = j.{TComfyCloudJobs_SourceAssetId}
            LEFT JOIN {TWorkflows} AS w ON w.{TWorkflows_Id} = j.{TComfyCloudJobs_SourceWorkflowId}
            """;

        public async Task<ComfyCloudJobViewModel> GetByIdAsync(long id, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            // Column/FROM fragments are DataConstants only; values are bound parameters.
            var sql = new StringBuilder();
            sql.Append("SELECT ").Append(JobDetailSelectColumns).AppendLine()
                .Append(JobFromClause).AppendLine()
                .Append("WHERE j.").Append(TComfyCloudJobs_Id).Append(" = $id");
            read.CommandText = sql.ToString();
            read.Parameters.AddWithValue("$id", id);

            using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudJobNotFound,
                    "Cloud job is not found.",
                    StatusCodes.Status404NotFound);
            }

            return MapDetail(reader);
        }

        public async Task<IReadOnlyList<ComfyCloudJobViewModel>> ListRecentAsync(
            int limit,
            CancellationToken cancellationToken,
            long? projectId = null)
        {
            var take = Math.Clamp(limit, 1, 200);

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            // Slim list: skip OutputsJson / IngestMeta (open job fetches full detail).
            var sql = new StringBuilder();
            sql.Append("SELECT ").Append(JobListSelectColumns).AppendLine()
                .Append(JobFromClause);
            if (projectId is > 0)
            {
                sql.Append(" WHERE EXISTS (SELECT 1 FROM ").Append(TProjectJobs)
                    .Append(" AS pj WHERE pj.").Append(TProjectJobs_JobId)
                    .Append(" = j.").Append(TComfyCloudJobs_Id)
                    .Append(" AND pj.").Append(TProjectJobs_ProjectId)
                    .Append(" = $projectId)");
                read.Parameters.AddWithValue("$projectId", projectId.Value);
            }

            sql.Append(" ORDER BY j.").Append(TComfyCloudJobs_CreatedAt)
                .Append(" DESC LIMIT $limit");
            read.CommandText = sql.ToString();
            read.Parameters.AddWithValue("$limit", take);

            var jobs = new List<ComfyCloudJobViewModel>();
            using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                jobs.Add(MapList(reader));
            }

            return jobs;
        }

        /// <summary>
        /// Latest job for a pipeline stage order (Continue idempotency).
        /// When <paramref name="createdAtMin"/> is set, only jobs in the same run window
        /// (CreatedAt &gt;= prior stage) are considered — never a prior run’s stage.
        /// </summary>
        public async Task<ComfyCloudJobViewModel?> FindLatestForPipelineStageAsync(
            long pipelineId,
            int stageOrder,
            CancellationToken cancellationToken,
            long? createdAtMin = null)
        {
            if (pipelineId <= 0 || stageOrder < 0)
            {
                return null;
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            var sql = new StringBuilder();
            sql.Append("SELECT ").Append(JobDetailSelectColumns).AppendLine()
                .Append(JobFromClause).AppendLine()
                .Append("WHERE j.").Append(TComfyCloudJobs_PipelineId).Append(" = $pipelineId")
                .Append(" AND j.").Append(TComfyCloudJobs_PipelineStageOrder)
                .Append(" = $stageOrder");
            if (createdAtMin is > 0)
            {
                sql.Append(" AND j.").Append(TComfyCloudJobs_CreatedAt)
                    .Append(" >= $createdAtMin");
                read.Parameters.AddWithValue("$createdAtMin", createdAtMin.Value);
            }

            sql.Append(" ORDER BY j.").Append(TComfyCloudJobs_CreatedAt)
                .Append(" DESC, j.").Append(TComfyCloudJobs_Id)
                .Append(" DESC LIMIT 1");
            read.CommandText = sql.ToString();
            read.Parameters.AddWithValue("$pipelineId", pipelineId);
            read.Parameters.AddWithValue("$stageOrder", stageOrder);

            using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            return MapDetail(reader);
        }

        /// <summary>
        /// Latest stored Cloud job linked to a library asset as source or ingested output.
        /// </summary>
        public async Task<ComfyCloudJobViewModel?> FindLatestForAssetAsync(
            long assetId,
            CancellationToken cancellationToken)
        {
            if (assetId <= 0)
            {
                return null;
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            var sql = new StringBuilder();
            sql.Append("SELECT ").Append(JobDetailSelectColumns).AppendLine()
                .Append(JobFromClause).AppendLine()
                .Append("WHERE j.").Append(TComfyCloudJobs_SourceAssetId).Append(" = $assetId")
                .Append(" OR (j.").Append(TComfyCloudJobs_IngestedAssetIds).Append(" IS NOT NULL")
                .Append(" AND EXISTS (SELECT 1 FROM json_each(j.")
                .Append(TComfyCloudJobs_IngestedAssetIds)
                .Append(") AS ingested WHERE ingested.value = $assetId))")
                .Append(" ORDER BY j.").Append(TComfyCloudJobs_CreatedAt)
                .Append(" DESC LIMIT 1");
            read.CommandText = sql.ToString();
            read.Parameters.AddWithValue("$assetId", assetId);

            using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            return MapDetail(reader);
        }

        /// <summary>
        /// List columns — no OutputsJson / IngestMeta (large JSON).
        /// </summary>
        private static readonly string JobListSelectColumns = $"""
            j.{TComfyCloudJobs_Id},
            j.{TComfyCloudJobs_CloudJobId},
            j.{TComfyCloudJobs_SourceAssetId},
            j.{TComfyCloudJobs_Status},
            j.{TComfyCloudJobs_Progress},
            j.{TComfyCloudJobs_ProgressMessage},
            j.{TComfyCloudJobs_ErrorMessage},
            j.{TComfyCloudJobs_CreatedAt},
            j.{TComfyCloudJobs_UpdatedAt},
            j.{TComfyCloudJobs_IngestedAssetIds},
            CASE
                WHEN j.{TComfyCloudJobs_PromptJson} IS NOT NULL
                    AND length(trim(j.{TComfyCloudJobs_PromptJson})) > 0
                THEN 1 ELSE 0
            END,
            a.{TAssets_FileName},
            a.{TAssets_ThumbnailStorageKey},
            a.{TAssets_IsNSFW},
            j.{TComfyCloudJobs_CreditsUsed},
            a.{TAssets_AssetStorageKey},
            a.{TAssets_MIMEType},
            a.{TAssets_FileType},
            j.{TComfyCloudJobs_SourceWorkflowId},
            w.{TWorkflows_Name},
            j.{TComfyCloudJobs_PipelineId},
            j.{TComfyCloudJobs_PipelineStageOrder},
            j.{TComfyCloudJobs_PipelinePauseAfterEachStage}
            """;

        /// <summary>
        /// Full detail columns including OutputsJson + IngestMeta.
        /// </summary>
        private static readonly string JobDetailSelectColumns = $"""
            j.{TComfyCloudJobs_Id},
            j.{TComfyCloudJobs_CloudJobId},
            j.{TComfyCloudJobs_SourceAssetId},
            j.{TComfyCloudJobs_Status},
            j.{TComfyCloudJobs_Progress},
            j.{TComfyCloudJobs_ProgressMessage},
            j.{TComfyCloudJobs_ErrorMessage},
            j.{TComfyCloudJobs_CreatedAt},
            j.{TComfyCloudJobs_UpdatedAt},
            j.{TComfyCloudJobs_IngestedAssetIds},
            j.{TComfyCloudJobs_OutputsJson},
            j.{TComfyCloudJobs_IngestMeta},
            CASE
                WHEN j.{TComfyCloudJobs_PromptJson} IS NOT NULL
                    AND length(trim(j.{TComfyCloudJobs_PromptJson})) > 0
                THEN 1 ELSE 0
            END,
            a.{TAssets_FileName},
            a.{TAssets_ThumbnailStorageKey},
            a.{TAssets_IsNSFW},
            j.{TComfyCloudJobs_CreditsUsed},
            a.{TAssets_AssetStorageKey},
            a.{TAssets_MIMEType},
            a.{TAssets_FileType},
            j.{TComfyCloudJobs_SourceWorkflowId},
            w.{TWorkflows_Name},
            j.{TComfyCloudJobs_PipelineId},
            j.{TComfyCloudJobs_PipelineStageOrder},
            j.{TComfyCloudJobs_PipelinePauseAfterEachStage}
            """;

        private static ComfyCloudJobViewModel MapList(SqliteDataReader reader)
        {
            IReadOnlyList<long>? ingested = null;
            if (!reader.IsDBNull(9))
            {
                var raw = reader.GetString(9);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    ingested = JsonSerializer.Deserialize<List<long>>(raw) ?? [];
                }
            }

            return new ComfyCloudJobViewModel
            {
                Id = reader.GetInt64(0),
                CloudJobId = reader.GetString(1),
                SourceAssetId = reader.IsDBNull(2) ? null : reader.GetInt64(2),
                Status = reader.GetString(3),
                Progress = reader.IsDBNull(4) ? null : reader.GetDouble(4),
                ProgressMessage = reader.IsDBNull(5) ? null : reader.GetString(5),
                ErrorMessage = reader.IsDBNull(6) ? null : reader.GetString(6),
                CreatedAt = reader.GetInt64(7),
                UpdatedAt = reader.GetInt64(8),
                IngestedAssetIds = ingested,
                Outputs = null,
                IngestMeta = null,
                HasPrompt = reader.GetInt64(10) != 0,
                SourceFileName = reader.IsDBNull(11) ? null : reader.GetString(11),
                SourceThumbnailStorageKey = reader.IsDBNull(12) ? null : reader.GetString(12),
                SourceIsNsfw = !reader.IsDBNull(13) && reader.GetInt16(13) > 0,
                CreditsUsed = reader.IsDBNull(14) ? null : reader.GetDouble(14),
                SourceAssetStorageKey = reader.IsDBNull(15) ? null : reader.GetString(15),
                SourceMimeType = reader.IsDBNull(16) ? null : reader.GetString(16),
                SourceFileType = reader.IsDBNull(17) ? null : reader.GetString(17),
                SourceWorkflowId = reader.IsDBNull(18) ? null : reader.GetInt64(18),
                SourceWorkflowName = reader.IsDBNull(19) ? null : reader.GetString(19),
                PipelineId = reader.IsDBNull(20) ? null : reader.GetInt64(20),
                PipelineStageOrder = reader.IsDBNull(21) ? null : reader.GetInt32(21),
                PipelinePauseAfterEachStage = reader.IsDBNull(22)
                    ? null
                    : Convert.ToInt64(reader.GetValue(22)) > 0
            };
        }

        private static ComfyCloudJobViewModel MapDetail(SqliteDataReader reader)
        {
            IReadOnlyList<long>? ingested = null;
            if (!reader.IsDBNull(9))
            {
                var raw = reader.GetString(9);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    ingested = JsonSerializer.Deserialize<List<long>>(raw) ?? [];
                }
            }

            IReadOnlyList<ComfyCloudOutputViewModel>? outputs = null;
            if (!reader.IsDBNull(10))
            {
                var raw = reader.GetString(10);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    outputs = JsonSerializer.Deserialize<List<ComfyCloudOutputViewModel>>(raw, JsonOptions)
                        ?? [];
                }
            }

            ComfyCloudIngestMeta? ingestMeta = null;
            if (!reader.IsDBNull(11))
            {
                var raw = reader.GetString(11);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    ingestMeta = JsonSerializer.Deserialize<ComfyCloudIngestMeta>(raw, JsonOptions);
                }
            }

            return new ComfyCloudJobViewModel
            {
                Id = reader.GetInt64(0),
                CloudJobId = reader.GetString(1),
                SourceAssetId = reader.IsDBNull(2) ? null : reader.GetInt64(2),
                Status = reader.GetString(3),
                Progress = reader.IsDBNull(4) ? null : reader.GetDouble(4),
                ProgressMessage = reader.IsDBNull(5) ? null : reader.GetString(5),
                ErrorMessage = reader.IsDBNull(6) ? null : reader.GetString(6),
                CreatedAt = reader.GetInt64(7),
                UpdatedAt = reader.GetInt64(8),
                IngestedAssetIds = ingested,
                Outputs = outputs,
                IngestMeta = ingestMeta,
                HasPrompt = reader.GetInt64(12) != 0,
                SourceFileName = reader.IsDBNull(13) ? null : reader.GetString(13),
                SourceThumbnailStorageKey = reader.IsDBNull(14) ? null : reader.GetString(14),
                SourceIsNsfw = !reader.IsDBNull(15) && reader.GetInt16(15) > 0,
                CreditsUsed = reader.IsDBNull(16) ? null : reader.GetDouble(16),
                SourceAssetStorageKey = reader.IsDBNull(17) ? null : reader.GetString(17),
                SourceMimeType = reader.IsDBNull(18) ? null : reader.GetString(18),
                SourceFileType = reader.IsDBNull(19) ? null : reader.GetString(19),
                SourceWorkflowId = reader.IsDBNull(20) ? null : reader.GetInt64(20),
                SourceWorkflowName = reader.IsDBNull(21) ? null : reader.GetString(21),
                PipelineId = reader.IsDBNull(22) ? null : reader.GetInt64(22),
                PipelineStageOrder = reader.IsDBNull(23) ? null : reader.GetInt32(23),
                PipelinePauseAfterEachStage = reader.IsDBNull(24)
                    ? null
                    : Convert.ToInt64(reader.GetValue(24)) > 0
            };
        }
    }
}
