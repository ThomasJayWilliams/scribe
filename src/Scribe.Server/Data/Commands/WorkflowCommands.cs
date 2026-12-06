using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class WorkflowCommands
    {
        private readonly string _connectionString;
        private readonly TagCommands _tagCommands;
        // Lazy: Create/list paths must not require ExifTool/Seaweed (Linux e2e / missing tools).
        private readonly Lazy<ExiftoolWrapper> _exiftool;
        private readonly Lazy<SeaweedFSClient> _seaweed;
        private readonly Lazy<AssetQueries> _assetQueries;

        public WorkflowCommands(
            ScribeDBOptions options,
            TagCommands tagCommands,
            Lazy<ExiftoolWrapper> exiftool,
            Lazy<SeaweedFSClient> seaweed,
            Lazy<AssetQueries> assetQueries)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);
            _tagCommands = tagCommands;
            _exiftool = exiftool;
            _seaweed = seaweed;
            _assetQueries = assetQueries;
        }

        public async Task<WorkflowViewModel> CreateAsync(
            WorkflowCreateRequest? request,
            CancellationToken cancellationToken)
        {
            if (request is null)
            {
                throw new ServerException(
                    ErrorCode.WorkflowAddRequestBodyIsNull,
                    "Request body is null.",
                    StatusCodes.Status400BadRequest);
            }

            var (promptJson, workflowJson) = ResolveCreateJson(request);
            var name = string.IsNullOrWhiteSpace(request.Name)
                ? WorkflowJson.RandomName()
                : WorkflowJson.ValidateName(request.Name);

            var id = await InsertRowAsync(
                name,
                promptJson,
                workflowJson,
                sourceAssetId: null,
                cancellationToken);

            await AttachTagsAsync(id, request.Tags, cancellationToken);
            return await LoadByIdAsync(id, cancellationToken);
        }

        public async Task<WorkflowBatchUploadResult> CreateBatchAsync(
            WorkflowBatchAddRequest? request,
            CancellationToken cancellationToken)
        {
            if (request is null || request.Files is null || request.Files.Count == 0)
            {
                throw new ServerException(
                    ErrorCode.BatchUploadEmpty,
                    "At least one workflow JSON file is required.",
                    StatusCodes.Status400BadRequest);
            }

            if (request.Files.Count > GeneralConstants.MaxBatchUploadFiles)
            {
                throw new ServerException(
                    ErrorCode.BatchUploadTooManyFiles,
                    $"Batch is limited to {GeneralConstants.MaxBatchUploadFiles} files.",
                    StatusCodes.Status400BadRequest);
            }

            var items = new List<WorkflowShortViewModel>();
            var errors = new List<WorkflowBatchItemError>();

            foreach (var file in request.Files)
            {
                var fileName = string.IsNullOrWhiteSpace(file.FileName) ? "workflow.json" : file.FileName;
                try
                {
                    var bytes = await FormFileBytes.ReadAllAsync(file, cancellationToken);
                    var text = Encoding.UTF8.GetString(bytes);
                    var (promptJson, workflowJson) = WorkflowJson.ParseIntake(text);
                    var name = WorkflowJson.RandomName();
                    var id = await InsertRowAsync(
                        name,
                        promptJson,
                        workflowJson,
                        sourceAssetId: null,
                        cancellationToken);
                    await AttachTagsAsync(id, request.Tags, cancellationToken);
                    var detail = await LoadByIdAsync(id, cancellationToken);
                    items.Add(ToShort(detail));
                }
                catch (ServerException ex)
                {
                    errors.Add(new WorkflowBatchItemError
                    {
                        FileName = fileName,
                        Code = ex.Code ?? ErrorCode.Unknown,
                        Message = ex.Message
                    });
                }
                catch (Exception ex)
                {
                    errors.Add(new WorkflowBatchItemError
                    {
                        FileName = fileName,
                        Code = ErrorCode.WorkflowJsonInvalid,
                        Message = ex.Message
                    });
                }
            }

            return new WorkflowBatchUploadResult
            {
                Items = items,
                Errors = errors
            };
        }

        public async Task UpdateAsync(
            long id,
            WorkflowUpdateRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Workflow id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            if (request is null)
            {
                throw new ServerException(
                    ErrorCode.WorkflowAddRequestBodyIsNull,
                    "Request body is null.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            string? existingPrompt;
            string? existingWorkflow;
            await using (var read = connection.CreateCommand())
            {
                read.CommandText = $"""
                    SELECT {TWorkflows_PromptJson}, {TWorkflows_WorkflowJson}
                    FROM {TWorkflows}
                    WHERE {TWorkflows_Id} = $id
                    """;
                read.Parameters.AddWithValue("$id", id);
                await using var reader = await read.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new ServerException(
                        ErrorCode.WorkflowNotFound,
                        "Workflow is not found.",
                        StatusCodes.Status404NotFound);
                }

                existingPrompt = reader.IsDBNull(0) ? null : reader.GetString(0);
                existingWorkflow = reader.IsDBNull(1) ? null : reader.GetString(1);
            }

            var name = request.Name is null ? null : WorkflowJson.ValidateName(request.Name);
            var promptJson = existingPrompt;
            var workflowJson = existingWorkflow;
            var touchPrompt = false;
            var touchWorkflow = false;

            if (request.Prompt.ValueKind is not JsonValueKind.Undefined)
            {
                touchPrompt = true;
                if (request.Prompt.ValueKind is JsonValueKind.Null)
                {
                    promptJson = null;
                }
                else if (WorkflowJson.IsApiPrompt(request.Prompt))
                {
                    promptJson = request.Prompt.GetRawText();
                }
                else
                {
                    throw new ServerException(
                        ErrorCode.WorkflowJsonInvalid,
                        "Prompt must be an API-format prompt object.",
                        StatusCodes.Status400BadRequest);
                }
            }

            if (request.Workflow.ValueKind is not JsonValueKind.Undefined)
            {
                touchWorkflow = true;
                if (request.Workflow.ValueKind is JsonValueKind.Null)
                {
                    workflowJson = null;
                }
                else if (WorkflowJson.IsUiWorkflow(request.Workflow))
                {
                    workflowJson = request.Workflow.GetRawText();
                }
                else
                {
                    throw new ServerException(
                        ErrorCode.WorkflowJsonInvalid,
                        "Workflow must be a UI workflow (nodes + links).",
                        StatusCodes.Status400BadRequest);
                }
            }

            if (string.IsNullOrWhiteSpace(promptJson) && string.IsNullOrWhiteSpace(workflowJson))
            {
                throw new ServerException(
                    ErrorCode.WorkflowJsonInvalid,
                    "Workflow must keep a Prompt and/or Workflow JSON.",
                    StatusCodes.Status400BadRequest);
            }

            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await using (var update = connection.CreateCommand())
            {
                var sets = new List<string>
                {
                    $"{TWorkflows_UpdatedAt} = $updatedAt"
                };
                update.Parameters.AddWithValue("$id", id);
                update.Parameters.AddWithValue("$updatedAt", now);

                if (name is not null)
                {
                    sets.Add($"{TWorkflows_Name} = $name");
                    update.Parameters.AddWithValue("$name", name);
                }

                if (touchPrompt)
                {
                    sets.Add($"{TWorkflows_PromptJson} = $promptJson");
                    update.Parameters.AddWithValue(
                        "$promptJson",
                        string.IsNullOrWhiteSpace(promptJson) ? DBNull.Value : promptJson);
                }

                if (touchWorkflow)
                {
                    sets.Add($"{TWorkflows_WorkflowJson} = $workflowJson");
                    update.Parameters.AddWithValue(
                        "$workflowJson",
                        string.IsNullOrWhiteSpace(workflowJson) ? DBNull.Value : workflowJson);
                }

                update.CommandText = $"""
                    UPDATE {TWorkflows}
                    SET {string.Join(", ", sets)}
                    WHERE {TWorkflows_Id} = $id
                    """;

                try
                {
                    var rows = await update.ExecuteNonQueryAsync(cancellationToken);
                    if (rows == 0)
                    {
                        throw new ServerException(
                            ErrorCode.WorkflowNotFound,
                            "Workflow is not found.",
                            StatusCodes.Status404NotFound);
                    }
                }
                catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
                {
                    throw new ServerException(
                        ErrorCode.WorkflowNameOccupied,
                        "Workflow name is already occupied.",
                        StatusCodes.Status409Conflict);
                }
            }

            // Tags omitted → clear (same clearing semantics as assets).
            await AttachTagsAsync(id, request.Tags, cancellationToken);
        }

        public async Task DeleteAsync(long id, CancellationToken cancellationToken)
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

            await using var delete = connection.CreateCommand();
            delete.CommandText = $"""
                DELETE FROM {TWorkflows}
                WHERE {TWorkflows_Id} = $id
                """;
            delete.Parameters.AddWithValue("$id", id);

            var rows = await delete.ExecuteNonQueryAsync(cancellationToken);
            if (rows == 0)
            {
                throw new ServerException(
                    ErrorCode.WorkflowNotFound,
                    "Workflow is not found.",
                    StatusCodes.Status404NotFound);
            }
        }

        public async Task<WorkflowViewModel> SaveFromAssetAsync(
            long assetId,
            WorkflowSaveFromAssetRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(assetId))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Asset id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            var name = string.IsNullOrWhiteSpace(request?.Name)
                ? WorkflowJson.RandomName()
                : WorkflowJson.ValidateName(request!.Name);

            var (fileName, storageKey, _, _) = await _assetQueries.Value.GetCloudFieldsAsync(
                assetId, cancellationToken);

            byte[] content;
            try
            {
                content = await _seaweed.Value.ReadAsync(storageKey, cancellationToken);
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException)
            {
                throw new ServerException(
                    ErrorCode.AssetWorkflowFailed,
                    "Could not read this asset to save a workflow.",
                    StatusCodes.Status500InternalServerError);
            }

            string? promptJson;
            string? workflowJson;
            try
            {
                promptJson = await _exiftool.Value.ReadPromptAsync(content, cancellationToken);
                workflowJson = await _exiftool.Value.ReadWorkflowAsync(content, cancellationToken);
            }
            catch (InvalidOperationException)
            {
                throw new ServerException(
                    ErrorCode.AssetWorkflowFailed,
                    "Could not read Prompt/Workflow from this asset.",
                    StatusCodes.Status500InternalServerError);
            }

            if (string.IsNullOrWhiteSpace(promptJson))
            {
                throw new ServerException(
                    ErrorCode.WorkflowHasNoPrompt,
                    "This asset has no Prompt metadata to save as a workflow.",
                    StatusCodes.Status400BadRequest);
            }

            // Validate Prompt is API-format; Workflow optional UI JSON.
            try
            {
                using var promptDoc = JsonDocument.Parse(promptJson);
                if (!WorkflowJson.IsApiPrompt(promptDoc.RootElement))
                {
                    throw new ServerException(
                        ErrorCode.WorkflowJsonInvalid,
                        "Asset Prompt is not API-format.",
                        StatusCodes.Status400BadRequest);
                }
            }
            catch (JsonException)
            {
                throw new ServerException(
                    ErrorCode.WorkflowJsonInvalid,
                    "Asset Prompt is not valid JSON.",
                    StatusCodes.Status400BadRequest);
            }

            if (!string.IsNullOrWhiteSpace(workflowJson))
            {
                try
                {
                    using var workflowDoc = JsonDocument.Parse(workflowJson);
                    if (!WorkflowJson.IsUiWorkflow(workflowDoc.RootElement))
                    {
                        // Keep Prompt-only rather than rejecting a weird Workflow tag.
                        workflowJson = null;
                    }
                }
                catch (JsonException)
                {
                    workflowJson = null;
                }
            }
            else
            {
                workflowJson = null;
            }

            _ = fileName;
            // Fire-and-forget: copy Prompt/Workflow JSON only — no SourceAssetId /
            // thumb / runtime FK back to the library asset.
            var id = await InsertRowAsync(
                name,
                promptJson,
                workflowJson,
                sourceAssetId: null,
                cancellationToken);

            return await LoadByIdAsync(id, cancellationToken);
        }

        public async Task DeleteBatchAsync(long[] ids, CancellationToken cancellationToken)
        {
            if (ids is null || ids.Length == 0)
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "At least one workflow id is required.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var delete = connection.CreateCommand();
            var sql = new StringBuilder();
            sql.Append("DELETE FROM ").Append(TWorkflows).Append(" WHERE ");
            if (!SqliteHelper.AppendInClause(sql, delete.Parameters, TWorkflows_Id, ids))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "At least one workflow id is required.",
                    StatusCodes.Status400BadRequest);
            }

            delete.CommandText = sql.ToString();
            var result = await delete.ExecuteNonQueryAsync(cancellationToken);
            if (result == 0)
            {
                throw new ServerException(
                    ErrorCode.WorkflowNotFound,
                    "Workflow is not found.",
                    StatusCodes.Status404NotFound);
            }
        }

        private async Task<long> InsertRowAsync(
            string name,
            string? promptJson,
            string? workflowJson,
            long? sourceAssetId,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(promptJson) && string.IsNullOrWhiteSpace(workflowJson))
            {
                throw new ServerException(
                    ErrorCode.WorkflowJsonInvalid,
                    "Workflow must include a Prompt and/or Workflow JSON.",
                    StatusCodes.Status400BadRequest);
            }

            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();
            insert.CommandText = $"""
                INSERT INTO {TWorkflows} (
                    {TWorkflows_Name},
                    {TWorkflows_PromptJson},
                    {TWorkflows_WorkflowJson},
                    {TWorkflows_SourceAssetId},
                    {TWorkflows_CreatedAt},
                    {TWorkflows_UpdatedAt}
                ) VALUES (
                    $name,
                    $promptJson,
                    $workflowJson,
                    $sourceAssetId,
                    $createdAt,
                    $updatedAt
                )
                RETURNING {TWorkflows_Id}
                """;
            insert.Parameters.AddWithValue("$name", name);
            insert.Parameters.AddWithValue(
                "$promptJson",
                string.IsNullOrWhiteSpace(promptJson) ? DBNull.Value : promptJson);
            insert.Parameters.AddWithValue(
                "$workflowJson",
                string.IsNullOrWhiteSpace(workflowJson) ? DBNull.Value : workflowJson);
            insert.Parameters.AddWithValue(
                "$sourceAssetId",
                sourceAssetId is > 0 ? sourceAssetId.Value : DBNull.Value);
            insert.Parameters.AddWithValue("$createdAt", now);
            insert.Parameters.AddWithValue("$updatedAt", now);

            try
            {
                var id = await insert.ExecuteScalarAsync(cancellationToken);
                return Convert.ToInt64(id);
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                throw new ServerException(
                    ErrorCode.WorkflowNameOccupied,
                    "Workflow name is already occupied.",
                    StatusCodes.Status409Conflict);
            }
        }

        private async Task AttachTagsAsync(
            long workflowId,
            string[]? tags,
            CancellationToken cancellationToken)
        {
            long[]? ids = null;
            if (tags is { Length: > 0 })
            {
                var created = await _tagCommands.InsertManyTagsAsync(tags, cancellationToken);
                ids = created.Select(t => t.Id).ToArray();
            }

            await _tagCommands.UpdateWorkflowTagsAsync(workflowId, ids, cancellationToken);
        }

        private async Task<WorkflowViewModel> LoadByIdAsync(long id, CancellationToken cancellationToken)
        {
            // Local read avoids a Queries circular DI; keep columns aligned with WorkflowQueries.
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

            result.Tags = await ReadTagsAsync(connection, id, cancellationToken);
            return result;
        }

        private static async Task<IReadOnlyList<TagViewModel>> ReadTagsAsync(
            SqliteConnection connection,
            long workflowId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT t.{TTags_Id}, t.{TTags_Name}, t.{TTags_Color}
                FROM {TWorkflowTags} AS wt
                JOIN {TTags} AS t ON t.{TTags_Id} = wt.{TWorkflowTags_TagId}
                WHERE wt.{TWorkflowTags_WorkflowId} = $id
                ORDER BY t.{TTags_Name} COLLATE NOCASE
                """;
            read.Parameters.AddWithValue("$id", workflowId);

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

        private static (string? PromptJson, string? WorkflowJson) ResolveCreateJson(
            WorkflowCreateRequest request)
        {
            string? promptJson = null;
            string? workflowJson = null;

            if (request.Prompt.ValueKind is not JsonValueKind.Undefined and not JsonValueKind.Null)
            {
                if (!WorkflowJson.IsApiPrompt(request.Prompt))
                {
                    throw new ServerException(
                        ErrorCode.WorkflowJsonInvalid,
                        "Prompt must be an API-format prompt object.",
                        StatusCodes.Status400BadRequest);
                }

                promptJson = request.Prompt.GetRawText();
            }

            if (request.Workflow.ValueKind is not JsonValueKind.Undefined and not JsonValueKind.Null)
            {
                if (!WorkflowJson.IsUiWorkflow(request.Workflow))
                {
                    throw new ServerException(
                        ErrorCode.WorkflowJsonInvalid,
                        "Workflow must be a UI workflow (nodes + links).",
                        StatusCodes.Status400BadRequest);
                }

                workflowJson = request.Workflow.GetRawText();
            }

            if (promptJson is null && workflowJson is null)
            {
                throw new ServerException(
                    ErrorCode.WorkflowJsonInvalid,
                    "Provide a Prompt and/or Workflow JSON.",
                    StatusCodes.Status400BadRequest);
            }

            return (promptJson, workflowJson);
        }

        private static WorkflowShortViewModel ToShort(WorkflowViewModel detail) => new()
        {
            Id = detail.Id,
            Name = detail.Name,
            Tags = detail.Tags,
            HasPrompt = detail.HasPrompt,
            HasWorkflow = detail.HasWorkflow,
            SourceAssetId = detail.SourceAssetId,
            CreatedAt = detail.CreatedAt,
            UpdatedAt = detail.UpdatedAt
        };
    }
}
