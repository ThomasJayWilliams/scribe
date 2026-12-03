using System.Text.Json;
using Microsoft.Data.Sqlite;
using static ComfyUI.Scribe.Server.DataConstants;

namespace ComfyUI.Scribe.Server
{
    public sealed class ComfyCloudJobCommands
    {
        private readonly string _connectionString;

        public ComfyCloudJobCommands(ScribeDBOptions options)
        {
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = options.DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true
            }.ConnectionString;
        }

        public async Task<long> InsertAsync(
            string cloudJobId,
            long sourceAssetId,
            string status,
            CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();
            insert.CommandText = $"""
                INSERT INTO {TComfyCloudJobs} (
                    {TComfyCloudJobs_CloudJobId},
                    {TComfyCloudJobs_SourceAssetId},
                    {TComfyCloudJobs_Status},
                    {TComfyCloudJobs_CreatedAt},
                    {TComfyCloudJobs_UpdatedAt}
                ) VALUES (
                    $cloudJobId,
                    $sourceAssetId,
                    $status,
                    $createdAt,
                    $updatedAt
                )
                RETURNING {TComfyCloudJobs_Id}
                """;
            insert.Parameters.AddWithValue("$cloudJobId", cloudJobId);
            insert.Parameters.AddWithValue("$sourceAssetId", sourceAssetId);
            insert.Parameters.AddWithValue("$status", status);
            insert.Parameters.AddWithValue("$createdAt", now);
            insert.Parameters.AddWithValue("$updatedAt", now);

            var id = await insert.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt64(id);
        }

        public async Task UpdateStatusAsync(
            long id,
            string status,
            double? progress,
            string? progressMessage,
            string? errorMessage,
            IReadOnlyList<long>? ingestedAssetIds,
            CancellationToken cancellationToken)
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
                    {TComfyCloudJobs_IngestedAssetIds} = $ingested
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

            var rows = await update.ExecuteNonQueryAsync(cancellationToken);
            if (rows == 0)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudJobNotFound,
                    "Cloud job is not found.",
                    StatusCodes.Status404NotFound);
            }
        }
    }
}
