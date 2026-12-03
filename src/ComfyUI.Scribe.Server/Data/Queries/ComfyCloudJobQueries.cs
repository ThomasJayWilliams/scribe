using System.Text.Json;
using Microsoft.Data.Sqlite;
using static ComfyUI.Scribe.Server.DataConstants;

namespace ComfyUI.Scribe.Server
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
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = options.DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true
            }.ConnectionString;
        }

        public async Task<ComfyCloudJobViewModel> GetByIdAsync(long id, CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TComfyCloudJobs_Id},
                    {TComfyCloudJobs_CloudJobId},
                    {TComfyCloudJobs_SourceAssetId},
                    {TComfyCloudJobs_Status},
                    {TComfyCloudJobs_Progress},
                    {TComfyCloudJobs_ProgressMessage},
                    {TComfyCloudJobs_ErrorMessage},
                    {TComfyCloudJobs_CreatedAt},
                    {TComfyCloudJobs_UpdatedAt},
                    {TComfyCloudJobs_IngestedAssetIds},
                    {TComfyCloudJobs_OutputsJson}
                FROM {TComfyCloudJobs}
                WHERE {TComfyCloudJobs_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudJobNotFound,
                    "Cloud job is not found.",
                    StatusCodes.Status404NotFound);
            }

            return Map(reader);
        }

        private static ComfyCloudJobViewModel Map(SqliteDataReader reader)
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

            return new ComfyCloudJobViewModel
            {
                Id = reader.GetInt64(0),
                CloudJobId = reader.GetString(1),
                SourceAssetId = reader.GetInt64(2),
                Status = reader.GetString(3),
                Progress = reader.IsDBNull(4) ? null : reader.GetDouble(4),
                ProgressMessage = reader.IsDBNull(5) ? null : reader.GetString(5),
                ErrorMessage = reader.IsDBNull(6) ? null : reader.GetString(6),
                CreatedAt = reader.GetInt64(7),
                UpdatedAt = reader.GetInt64(8),
                IngestedAssetIds = ingested,
                Outputs = outputs
            };
        }
    }
}
