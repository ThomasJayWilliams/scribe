using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class WorkflowQueries
    {
        private readonly string _connectionString;

        public WorkflowQueries(ScribeDBOptions options)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);
        }

        public async Task<PagedResponse<WorkflowShortViewModel>> ListAsync(
            WorkflowListRequest request,
            CancellationToken cancellationToken)
        {
            var pageSize = request.PageSize <= 0 ? 50 : Math.Clamp(request.PageSize, 1, 200);
            var pageNumber = request.PageNumber <= 0 ? 1 : request.PageNumber;
            var offset = pageSize * (pageNumber - 1);

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            var sql = new StringBuilder();
            sql.Append($"""
                SELECT w.{TWorkflows_Id},
                    w.{TWorkflows_Name},
                    w.{TWorkflows_PromptJson},
                    w.{TWorkflows_WorkflowJson},
                    w.{TWorkflows_SourceAssetId},
                    w.{TWorkflows_CreatedAt},
                    w.{TWorkflows_UpdatedAt},
                    COUNT(*) OVER() AS TotalCount
                FROM {TWorkflows} AS w
                """);

            var where = new List<string>();
            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                sql.Append($"""
                     JOIN (
                        SELECT {TFTSWorkflows_RowId} AS RowId
                        FROM {TFTSWorkflows}
                        WHERE {TFTSWorkflows} MATCH $search
                    ) AS fts ON fts.RowId = w.{TWorkflows_Id}
                    """);
                // Quote so hyphens/spaces are not FTS5 operators (e.g. "alpha-search").
                read.Parameters.AddWithValue("$search", QuoteFtsQuery(request.Search.Trim()));
            }

            if (request.TagId is > 0)
            {
                where.Add($"""
                    EXISTS (
                        SELECT 1 FROM {TWorkflowTags} AS wt
                        WHERE wt.{TWorkflowTags_WorkflowId} = w.{TWorkflows_Id}
                          AND wt.{TWorkflowTags_TagId} = $tagId)
                    """);
                read.Parameters.AddWithValue("$tagId", request.TagId.Value);
            }

            if (where.Count > 0)
            {
                sql.Append(" WHERE ").Append(string.Join(" AND ", where));
            }

            sql.Append($"""
                 ORDER BY w.{TWorkflows_CreatedAt} DESC, w.{TWorkflows_Id} DESC
                LIMIT $pageSize OFFSET $offset
                """);
            read.Parameters.AddWithValue("$pageSize", pageSize);
            read.Parameters.AddWithValue("$offset", offset);
            read.CommandText = sql.ToString();

            var rows = new List<(WorkflowShortViewModel Item, long Id)>();
            var totalCount = 0;
            await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    var id = reader.GetInt64(0);
                    var prompt = reader.IsDBNull(2) ? null : reader.GetString(2);
                    var workflow = reader.IsDBNull(3) ? null : reader.GetString(3);
                    rows.Add((new WorkflowShortViewModel
                    {
                        Id = id,
                        Name = reader.GetString(1),
                        HasPrompt = !string.IsNullOrWhiteSpace(prompt),
                        HasWorkflow = !string.IsNullOrWhiteSpace(workflow),
                        SourceAssetId = reader.IsDBNull(4) ? null : reader.GetInt64(4),
                        CreatedAt = reader.GetInt64(5),
                        UpdatedAt = reader.GetInt64(6),
                        Tags = []
                    }, id));
                    totalCount = reader.GetInt32(7);
                }
            }

            if (rows.Count > 0)
            {
                var tagsByWorkflow = await ReadTagsForIdsAsync(
                    connection,
                    rows.Select(r => r.Id).ToArray(),
                    cancellationToken);
                foreach (var (item, id) in rows)
                {
                    item.Tags = tagsByWorkflow.TryGetValue(id, out var tags) ? tags : [];
                }
            }

            return new PagedResponse<WorkflowShortViewModel>
            {
                Items = rows.Select(r => r.Item).ToList(),
                TotalCount = totalCount
            };
        }

        /// <summary>
        /// Latest workflow saved from a library asset (Links tab), or null when none.
        /// </summary>
        public async Task<WorkflowShortViewModel?> FindLatestBySourceAssetIdAsync(
            long sourceAssetId,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(sourceAssetId))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Asset id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT w.{TWorkflows_Id},
                    w.{TWorkflows_Name},
                    w.{TWorkflows_PromptJson},
                    w.{TWorkflows_WorkflowJson},
                    w.{TWorkflows_SourceAssetId},
                    w.{TWorkflows_CreatedAt},
                    w.{TWorkflows_UpdatedAt}
                FROM {TWorkflows} AS w
                WHERE w.{TWorkflows_SourceAssetId} = $sourceAssetId
                ORDER BY w.{TWorkflows_UpdatedAt} DESC, w.{TWorkflows_Id} DESC
                LIMIT 1
                """;
            read.Parameters.AddWithValue("$sourceAssetId", sourceAssetId);

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            var id = reader.GetInt64(0);
            var prompt = reader.IsDBNull(2) ? null : reader.GetString(2);
            var workflow = reader.IsDBNull(3) ? null : reader.GetString(3);
            var item = new WorkflowShortViewModel
            {
                Id = id,
                Name = reader.GetString(1),
                HasPrompt = !string.IsNullOrWhiteSpace(prompt),
                HasWorkflow = !string.IsNullOrWhiteSpace(workflow),
                SourceAssetId = reader.IsDBNull(4) ? null : reader.GetInt64(4),
                CreatedAt = reader.GetInt64(5),
                UpdatedAt = reader.GetInt64(6),
                Tags = []
            };
            var tagMap = await ReadTagsForIdsAsync(connection, [id], cancellationToken);
            item.Tags = tagMap.TryGetValue(id, out var tags) ? tags : [];
            return item;
        }

        public async Task<WorkflowViewModel> GetByIdAsync(long id, CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Workflow id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TWorkflows_Id},
                    {TWorkflows_Name},
                    {TWorkflows_PromptJson},
                    {TWorkflows_WorkflowJson},
                    {TWorkflows_SourceAssetId},
                    {TWorkflows_CreatedAt},
                    {TWorkflows_UpdatedAt}
                FROM {TWorkflows}
                WHERE {TWorkflows_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            WorkflowViewModel result;
            await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new ServerException(
                        ErrorCode.WorkflowNotFound,
                        "Workflow is not found.",
                        StatusCodes.Status404NotFound);
                }

                var prompt = reader.IsDBNull(2) ? null : reader.GetString(2);
                var workflow = reader.IsDBNull(3) ? null : reader.GetString(3);
                result = new WorkflowViewModel
                {
                    Id = reader.GetInt64(0),
                    Name = reader.GetString(1),
                    Prompt = prompt,
                    Workflow = workflow,
                    HasPrompt = !string.IsNullOrWhiteSpace(prompt),
                    HasWorkflow = !string.IsNullOrWhiteSpace(workflow),
                    SourceAssetId = reader.IsDBNull(4) ? null : reader.GetInt64(4),
                    CreatedAt = reader.GetInt64(5),
                    UpdatedAt = reader.GetInt64(6)
                };
            }

            var tagMap = await ReadTagsForIdsAsync(connection, [id], cancellationToken);
            result.Tags = tagMap.TryGetValue(id, out var tags) ? tags : [];
            return result;
        }

        public async Task<WorkflowPromptViewModel> GetPromptAsync(
            long id,
            CancellationToken cancellationToken)
        {
            var promptJson = await GetPromptJsonAsync(id, cancellationToken);
            using var doc = JsonDocument.Parse(promptJson);
            return new WorkflowPromptViewModel
            {
                WorkflowId = id,
                Prompt = doc.RootElement.Clone()
            };
        }

        public async Task<string> GetPromptJsonAsync(long id, CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Workflow id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TWorkflows_PromptJson}
                FROM {TWorkflows}
                WHERE {TWorkflows_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            var value = await read.ExecuteScalarAsync(cancellationToken);
            if (value is null || value is DBNull)
            {
                // Distinguish missing row vs empty prompt.
                await using var exists = connection.CreateCommand();
                exists.CommandText = $"SELECT 1 FROM {TWorkflows} WHERE {TWorkflows_Id} = $id";
                exists.Parameters.AddWithValue("$id", id);
                var found = await exists.ExecuteScalarAsync(cancellationToken);
                if (found is null || found is DBNull)
                {
                    throw new ServerException(
                        ErrorCode.WorkflowNotFound,
                        "Workflow is not found.",
                        StatusCodes.Status404NotFound);
                }

                throw new ServerException(
                    ErrorCode.WorkflowHasNoPrompt,
                    "This workflow has no Prompt for Cloud run.",
                    StatusCodes.Status400BadRequest);
            }

            var promptJson = Convert.ToString(value);
            if (string.IsNullOrWhiteSpace(promptJson))
            {
                throw new ServerException(
                    ErrorCode.WorkflowHasNoPrompt,
                    "This workflow has no Prompt for Cloud run.",
                    StatusCodes.Status400BadRequest);
            }

            return promptJson;
        }

        public async Task<(string Json, string FileName)> ExportScribeEnvelopeAsync(
            long id,
            CancellationToken cancellationToken)
        {
            var detail = await GetByIdAsync(id, cancellationToken);
            if (!detail.HasPrompt && !detail.HasWorkflow)
            {
                throw new ServerException(
                    ErrorCode.WorkflowJsonInvalid,
                    "Nothing to export.",
                    StatusCodes.Status400BadRequest);
            }

            var envelope = WorkflowJson.BuildEnvelope(detail.Prompt, detail.Workflow);
            var stem = SanitizeFileStem(detail.Name);
            return (envelope, stem + ".json");
        }

        private static async Task<Dictionary<long, List<TagViewModel>>> ReadTagsForIdsAsync(
            SqliteConnection connection,
            long[] ids,
            CancellationToken cancellationToken)
        {
            var map = ids.ToDictionary(id => id, _ => new List<TagViewModel>());
            if (ids.Length == 0)
            {
                return map;
            }

            await using var read = connection.CreateCommand();
            var sql = new StringBuilder();
            sql.Append($"""
                SELECT wt.{TWorkflowTags_WorkflowId}, t.{TTags_Id}, t.{TTags_Name}, t.{TTags_Color}
                FROM {TWorkflowTags} AS wt
                JOIN {TTags} AS t ON t.{TTags_Id} = wt.{TWorkflowTags_TagId}
                WHERE wt.{TWorkflowTags_WorkflowId} IN (
                """);
            for (var i = 0; i < ids.Length; i++)
            {
                if (i > 0)
                {
                    sql.Append(", ");
                }

                sql.Append("$id_").Append(i);
                read.Parameters.AddWithValue($"$id_{i}", ids[i]);
            }

            sql.Append($") ORDER BY t.{TTags_Name} COLLATE NOCASE");
            read.CommandText = sql.ToString();

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var workflowId = reader.GetInt64(0);
                if (!map.TryGetValue(workflowId, out var list))
                {
                    continue;
                }

                list.Add(new TagViewModel
                {
                    Id = reader.GetInt64(1),
                    Name = reader.GetString(2),
                    Color = reader.GetString(3)
                });
            }

            return map;
        }

        private static string SanitizeFileStem(string name)
        {
            var trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length == 0)
            {
                return "workflow";
            }

            var invalid = Path.GetInvalidFileNameChars();
            var chars = trimmed.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray();
            var stem = new string(chars).Trim('.', ' ');
            return string.IsNullOrWhiteSpace(stem) ? "workflow" : stem;
        }

        private static string QuoteFtsQuery(string raw)
        {
            return "\"" + raw.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }
    }
}
