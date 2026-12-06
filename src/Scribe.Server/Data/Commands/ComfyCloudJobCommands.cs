using System.Text.Json;
using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class ComfyCloudJobCommands
    {
        private readonly string _connectionString;

        public ComfyCloudJobCommands(ScribeDBOptions options)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);
        }

        public async Task<long> InsertAsync(
            string cloudJobId,
            long? sourceAssetId,
            string status,
            string? ingestMetaJson,
            string? promptJson,
            CancellationToken cancellationToken,
            long? sourceWorkflowId = null,
            long? pipelineId = null,
            int? pipelineStageOrder = null,
            bool? pipelinePauseAfterEachStage = null)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();
            insert.CommandText = $"""
                INSERT INTO {TComfyCloudJobs} (
                    {TComfyCloudJobs_CloudJobId},
                    {TComfyCloudJobs_SourceAssetId},
                    {TComfyCloudJobs_SourceWorkflowId},
                    {TComfyCloudJobs_PipelineId},
                    {TComfyCloudJobs_PipelineStageOrder},
                    {TComfyCloudJobs_PipelinePauseAfterEachStage},
                    {TComfyCloudJobs_Status},
                    {TComfyCloudJobs_CreatedAt},
                    {TComfyCloudJobs_UpdatedAt},
                    {TComfyCloudJobs_IngestMeta},
                    {TComfyCloudJobs_PromptJson}
                ) VALUES (
                    $cloudJobId,
                    $sourceAssetId,
                    $sourceWorkflowId,
                    $pipelineId,
                    $pipelineStageOrder,
                    $pipelinePause,
                    $status,
                    $createdAt,
                    $updatedAt,
                    $ingestMeta,
                    $promptJson
                )
                RETURNING {TComfyCloudJobs_Id}
                """;
            insert.Parameters.AddWithValue("$cloudJobId", cloudJobId);
            insert.Parameters.AddWithValue(
                "$sourceAssetId",
                sourceAssetId is > 0 ? sourceAssetId.Value : DBNull.Value);
            insert.Parameters.AddWithValue(
                "$sourceWorkflowId",
                sourceWorkflowId is > 0 ? sourceWorkflowId.Value : DBNull.Value);
            insert.Parameters.AddWithValue(
                "$pipelineId",
                pipelineId is > 0 ? pipelineId.Value : DBNull.Value);
            insert.Parameters.AddWithValue(
                "$pipelineStageOrder",
                pipelineStageOrder is >= 0 ? pipelineStageOrder.Value : DBNull.Value);
            insert.Parameters.AddWithValue(
                "$pipelinePause",
                pipelineId is > 0
                    ? (pipelinePauseAfterEachStage == true ? 1 : 0)
                    : DBNull.Value);
            insert.Parameters.AddWithValue("$status", status);
            insert.Parameters.AddWithValue("$createdAt", now);
            insert.Parameters.AddWithValue("$updatedAt", now);
            insert.Parameters.AddWithValue(
                "$ingestMeta",
                string.IsNullOrWhiteSpace(ingestMetaJson) ? DBNull.Value : ingestMetaJson);
            insert.Parameters.AddWithValue(
                "$promptJson",
                string.IsNullOrWhiteSpace(promptJson) ? DBNull.Value : promptJson);

            var id = await insert.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt64(id);
        }

        public async Task<(string CloudJobId, long? SourceAssetId, string? PromptJson)> GetPromptLookupAsync(
            long id,
            CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TComfyCloudJobs_CloudJobId},
                    {TComfyCloudJobs_SourceAssetId},
                    {TComfyCloudJobs_PromptJson}
                FROM {TComfyCloudJobs}
                WHERE {TComfyCloudJobs_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudJobNotFound,
                    "Cloud job is not found.",
                    StatusCodes.Status404NotFound);
            }

            return (
                reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetInt64(1),
                reader.IsDBNull(2) ? null : reader.GetString(2));
        }

        public async Task SetPromptJsonAsync(
            long id,
            string promptJson,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(promptJson))
            {
                return;
            }

            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var update = connection.CreateCommand();
            update.CommandText = $"""
                UPDATE {TComfyCloudJobs} SET
                    {TComfyCloudJobs_PromptJson} = COALESCE({TComfyCloudJobs_PromptJson}, $promptJson),
                    {TComfyCloudJobs_UpdatedAt} = $updatedAt
                WHERE {TComfyCloudJobs_Id} = $id
                """;
            update.Parameters.AddWithValue("$id", id);
            update.Parameters.AddWithValue("$promptJson", promptJson);
            update.Parameters.AddWithValue("$updatedAt", now);
            _ = await update.ExecuteNonQueryAsync(cancellationToken);
        }

        public async Task UpdateStatusAsync(
            long id,
            string status,
            double? progress,
            string? progressMessage,
            string? errorMessage,
            IReadOnlyList<long>? ingestedAssetIds,
            CancellationToken cancellationToken,
            string? outputsJson = null,
            double? creditsUsed = null)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var ingestedJson = ingestedAssetIds is null
                ? null
                : JsonSerializer.Serialize(ingestedAssetIds);

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var update = connection.CreateCommand();
            update.CommandText = $"""
                UPDATE {TComfyCloudJobs} SET
                    {TComfyCloudJobs_Status} = $status,
                    {TComfyCloudJobs_Progress} = $progress,
                    {TComfyCloudJobs_ProgressMessage} = $progressMessage,
                    {TComfyCloudJobs_ErrorMessage} = $errorMessage,
                    {TComfyCloudJobs_UpdatedAt} = $updatedAt,
                    {TComfyCloudJobs_IngestedAssetIds} = COALESCE($ingested, {TComfyCloudJobs_IngestedAssetIds}),
                    {TComfyCloudJobs_OutputsJson} = COALESCE($outputs, {TComfyCloudJobs_OutputsJson}),
                    {TComfyCloudJobs_CreditsUsed} = COALESCE($creditsUsed, {TComfyCloudJobs_CreditsUsed})
                WHERE {TComfyCloudJobs_Id} = $id
                """;
            update.Parameters.AddWithValue("$id", id);
            update.Parameters.AddWithValue("$status", status);
            update.Parameters.AddWithValue("$progress", progress is null ? DBNull.Value : progress.Value);
            update.Parameters.AddWithValue(
                "$progressMessage",
                string.IsNullOrWhiteSpace(progressMessage) ? DBNull.Value : progressMessage);
            update.Parameters.AddWithValue(
                "$errorMessage",
                string.IsNullOrWhiteSpace(errorMessage) ? DBNull.Value : errorMessage);
            update.Parameters.AddWithValue("$updatedAt", now);
            update.Parameters.AddWithValue(
                "$ingested",
                string.IsNullOrWhiteSpace(ingestedJson) ? DBNull.Value : ingestedJson);
            update.Parameters.AddWithValue(
                "$outputs",
                string.IsNullOrWhiteSpace(outputsJson) ? DBNull.Value : outputsJson);
            update.Parameters.AddWithValue(
                "$creditsUsed",
                creditsUsed is null ? DBNull.Value : creditsUsed.Value);

            var rows = await update.ExecuteNonQueryAsync(cancellationToken);
            if (rows == 0)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudJobNotFound,
                    "Cloud job is not found.",
                    StatusCodes.Status404NotFound);
            }
        }

        public async Task SetCreditsUsedAsync(
            long id,
            double creditsUsed,
            CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var update = connection.CreateCommand();
            update.CommandText = $"""
                UPDATE {TComfyCloudJobs} SET
                    {TComfyCloudJobs_CreditsUsed} = $creditsUsed,
                    {TComfyCloudJobs_UpdatedAt} = $updatedAt
                WHERE {TComfyCloudJobs_Id} = $id
                """;
            update.Parameters.AddWithValue("$id", id);
            update.Parameters.AddWithValue("$creditsUsed", creditsUsed);
            update.Parameters.AddWithValue("$updatedAt", now);

            var rows = await update.ExecuteNonQueryAsync(cancellationToken);
            if (rows == 0)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudJobNotFound,
                    "Cloud job is not found.",
                    StatusCodes.Status404NotFound);
            }
        }

        public async Task MarkIngestedAsync(
            long id,
            IReadOnlyList<long> assetIds,
            CancellationToken cancellationToken)
        {
            if (assetIds is null || assetIds.Count == 0)
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "At least one library asset id is required.",
                    StatusCodes.Status400BadRequest);
            }

            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var tx = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.Transaction = tx;
            read.CommandText = $"""
                SELECT {TComfyCloudJobs_IngestedAssetIds}
                FROM {TComfyCloudJobs}
                WHERE {TComfyCloudJobs_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            var existingRaw = await read.ExecuteScalarAsync(cancellationToken);
            if (existingRaw is null)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudJobNotFound,
                    "Cloud job is not found.",
                    StatusCodes.Status404NotFound);
            }

            IEnumerable<long> existing = [];
            if (existingRaw is not DBNull)
            {
                var text = Convert.ToString(existingRaw);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    existing = JsonSerializer.Deserialize<List<long>>(text) ?? [];
                }
            }

            var merged = ComfyCloudJobLogic.MergeIngestedIds(existing, assetIds);
            var ingestedJson = JsonSerializer.Serialize(merged);

            await using var update = connection.CreateCommand();
            update.Transaction = tx;
            update.CommandText = $"""
                UPDATE {TComfyCloudJobs} SET
                    {TComfyCloudJobs_IngestedAssetIds} = $ingested,
                    {TComfyCloudJobs_UpdatedAt} = $updatedAt
                WHERE {TComfyCloudJobs_Id} = $id
                """;
            update.Parameters.AddWithValue("$id", id);
            update.Parameters.AddWithValue("$ingested", ingestedJson);
            update.Parameters.AddWithValue("$updatedAt", now);

            var rows = await update.ExecuteNonQueryAsync(cancellationToken);
            if (rows == 0)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudJobNotFound,
                    "Cloud job is not found.",
                    StatusCodes.Status404NotFound);
            }

            await tx.CommitAsync(cancellationToken);
        }

        public async Task<(string CloudJobId, long? SourceAssetId, string? OutputsJson)> GetOutputLookupAsync(
            long id,
            CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TComfyCloudJobs_CloudJobId},
                    {TComfyCloudJobs_SourceAssetId},
                    {TComfyCloudJobs_OutputsJson}
                FROM {TComfyCloudJobs}
                WHERE {TComfyCloudJobs_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudJobNotFound,
                    "Cloud job is not found.",
                    StatusCodes.Status404NotFound);
            }

            return (
                reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetInt64(1),
                reader.IsDBNull(2) ? null : reader.GetString(2));
        }
    }
}
