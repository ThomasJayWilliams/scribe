using System.Text.Json;
using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class PipelineCommands
    {
        private readonly string _connectionString;
        private readonly PipelineQueries _queries;

        public PipelineCommands(ScribeDBOptions options, PipelineQueries queries)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);
            _queries = queries;
        }

        public async Task<PipelineViewModel> CreateAsync(
            PipelineCreateRequest? request,
            CancellationToken cancellationToken)
        {
            if (request is null)
            {
                throw new ServerException(
                    ErrorCode.PipelineAddRequestBodyIsNull,
                    "Request body is null.",
                    StatusCodes.Status400BadRequest);
            }

            var name = PipelineNames.Validate(request.Name);
            var description = NormalizeDescription(request.Description);
            var stages = NormalizeStages(request.Stages, requireAtLeastOne: true);
            await ValidateStageWorkflowsAndHandoffsAsync(stages, cancellationToken);

            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var tx = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

            long id;
            try
            {
                await using var insert = connection.CreateCommand();
                insert.Transaction = tx;
                insert.CommandText = $"""
                    INSERT INTO {TPipelines} (
                        {TPipelines_Name},
                        {TPipelines_Description},
                        {TPipelines_PauseAfterEachStage},
                        {TPipelines_CreatedAt},
                        {TPipelines_UpdatedAt}
                    ) VALUES (
                        $name,
                        $description,
                        $pause,
                        $createdAt,
                        $updatedAt
                    )
                    RETURNING {TPipelines_Id}
                    """;
                insert.Parameters.AddWithValue("$name", name);
                insert.Parameters.AddWithValue(
                    "$description",
                    description is null ? DBNull.Value : description);
                insert.Parameters.AddWithValue("$pause", request.PauseAfterEachStage ? 1 : 0);
                insert.Parameters.AddWithValue("$createdAt", now);
                insert.Parameters.AddWithValue("$updatedAt", now);

                var scalar = await insert.ExecuteScalarAsync(cancellationToken);
                id = Convert.ToInt64(scalar);
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                throw new ServerException(
                    ErrorCode.PipelineNameOccupied,
                    "A pipeline with that name already exists.",
                    StatusCodes.Status409Conflict);
            }

            await ReplaceStagesAsync(connection, tx, id, stages, cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return await _queries.GetByIdAsync(id, cancellationToken);
        }

        public async Task UpdateAsync(
            long id,
            PipelineUpdateRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Pipeline id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            if (request is null)
            {
                throw new ServerException(
                    ErrorCode.PipelineAddRequestBodyIsNull,
                    "Request body is null.",
                    StatusCodes.Status400BadRequest);
            }

            var name = request.Name is null ? null : PipelineNames.Validate(request.Name);
            var description = NormalizeDescription(request.Description);
            IReadOnlyList<(long WorkflowId, IReadOnlyList<PipelineHandoffPin> Pins)>? stages = null;
            if (request.Stages is not null)
            {
                stages = NormalizeStages(request.Stages, requireAtLeastOne: true);
                await ValidateStageWorkflowsAndHandoffsAsync(stages, cancellationToken);
            }

            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var tx = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

            await EnsureExistsAsync(connection, tx, id, cancellationToken);

            await using var update = connection.CreateCommand();
            update.Transaction = tx;
            if (name is null && request.PauseAfterEachStage is null)
            {
                update.CommandText = $"""
                    UPDATE {TPipelines} SET
                        {TPipelines_Description} = $description,
                        {TPipelines_UpdatedAt} = $updatedAt
                    WHERE {TPipelines_Id} = $id
                    """;
            }
            else if (name is null)
            {
                update.CommandText = $"""
                    UPDATE {TPipelines} SET
                        {TPipelines_Description} = $description,
                        {TPipelines_PauseAfterEachStage} = $pause,
                        {TPipelines_UpdatedAt} = $updatedAt
                    WHERE {TPipelines_Id} = $id
                    """;
                update.Parameters.AddWithValue("$pause", request.PauseAfterEachStage!.Value ? 1 : 0);
            }
            else if (request.PauseAfterEachStage is null)
            {
                update.CommandText = $"""
                    UPDATE {TPipelines} SET
                        {TPipelines_Name} = $name,
                        {TPipelines_Description} = $description,
                        {TPipelines_UpdatedAt} = $updatedAt
                    WHERE {TPipelines_Id} = $id
                    """;
                update.Parameters.AddWithValue("$name", name);
            }
            else
            {
                update.CommandText = $"""
                    UPDATE {TPipelines} SET
                        {TPipelines_Name} = $name,
                        {TPipelines_Description} = $description,
                        {TPipelines_PauseAfterEachStage} = $pause,
                        {TPipelines_UpdatedAt} = $updatedAt
                    WHERE {TPipelines_Id} = $id
                    """;
                update.Parameters.AddWithValue("$name", name);
                update.Parameters.AddWithValue("$pause", request.PauseAfterEachStage.Value ? 1 : 0);
            }

            update.Parameters.AddWithValue("$id", id);
            update.Parameters.AddWithValue(
                "$description",
                description is null ? DBNull.Value : description);
            update.Parameters.AddWithValue("$updatedAt", now);

            try
            {
                var rows = await update.ExecuteNonQueryAsync(cancellationToken);
                if (rows == 0)
                {
                    throw new ServerException(
                        ErrorCode.PipelineNotFound,
                        "Pipeline is not found.",
                        StatusCodes.Status404NotFound);
                }
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                throw new ServerException(
                    ErrorCode.PipelineNameOccupied,
                    "A pipeline with that name already exists.",
                    StatusCodes.Status409Conflict);
            }

            if (stages is not null)
            {
                await ReplaceStagesAsync(connection, tx, id, stages, cancellationToken);
            }

            await tx.CommitAsync(cancellationToken);
        }

        public async Task DeleteAsync(long id, CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Pipeline id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            // Delete pipeline = drop stage links only (CASCADE). Jobs keep PipelineId NULL via SET NULL.
            await using var delete = connection.CreateCommand();
            delete.CommandText = $"""
                DELETE FROM {TPipelines}
                WHERE {TPipelines_Id} = $id
                """;
            delete.Parameters.AddWithValue("$id", id);
            var rows = await delete.ExecuteNonQueryAsync(cancellationToken);
            if (rows == 0)
            {
                throw new ServerException(
                    ErrorCode.PipelineNotFound,
                    "Pipeline is not found.",
                    StatusCodes.Status404NotFound);
            }
        }

        public async Task DeleteBatchAsync(IReadOnlyList<long> ids, CancellationToken cancellationToken)
        {
            var unique = (ids ?? [])
                .Where(CommonValidator.IsIdValid)
                .Distinct()
                .ToArray();
            if (unique.Length == 0)
            {
                return;
            }

            foreach (var id in unique)
            {
                try
                {
                    await DeleteAsync(id, cancellationToken);
                }
                catch (ServerException ex) when (ex.Code == ErrorCode.PipelineNotFound)
                {
                    // Already gone.
                }
            }
        }

        /// <summary>
        /// Dry-run pin validation for an existing pipeline (or proposed stages on create/edit).
        /// </summary>
        public async Task<PipelineValidateResult> ValidateAsync(
            long? pipelineId,
            IReadOnlyList<PipelineStageWriteModel>? stagesOverride,
            CancellationToken cancellationToken)
        {
            var errors = new List<string>();
            try
            {
                IReadOnlyList<(long WorkflowId, IReadOnlyList<PipelineHandoffPin> Pins)> stages;
                if (stagesOverride is not null)
                {
                    stages = NormalizeStages(stagesOverride, requireAtLeastOne: true);
                }
                else if (pipelineId is > 0)
                {
                    var existing = await _queries.GetByIdAsync(pipelineId.Value, cancellationToken);
                    stages = existing.Stages
                        .Select(s => (s.WorkflowId, s.HandoffPins))
                        .ToList();
                }
                else
                {
                    throw new ServerException(
                        ErrorCode.PipelineStagesInvalid,
                        "Provide pipeline id or stages to validate.",
                        StatusCodes.Status400BadRequest);
                }

                await ValidateStageWorkflowsAndHandoffsAsync(stages, cancellationToken);
            }
            catch (ServerException ex)
            {
                errors.Add(ex.Message);
            }

            return new PipelineValidateResult
            {
                Ok = errors.Count == 0,
                Errors = errors
            };
        }

        private async Task ValidateStageWorkflowsAndHandoffsAsync(
            IReadOnlyList<(long WorkflowId, IReadOnlyList<PipelineHandoffPin> Pins)> stages,
            CancellationToken cancellationToken)
        {
            JsonElement? previousPrompt = null;

            for (var i = 0; i < stages.Count; i++)
            {
                var (workflowId, pins) = stages[i];
                var promptJson = await _queries.GetWorkflowPromptJsonAsync(workflowId, cancellationToken);
                if (string.IsNullOrWhiteSpace(promptJson))
                {
                    throw new ServerException(
                        ErrorCode.PipelineStagesInvalid,
                        $"Stage {i}: workflow {workflowId} has no Prompt.",
                        StatusCodes.Status400BadRequest);
                }

                JsonElement prompt;
                try
                {
                    using var doc = JsonDocument.Parse(promptJson);
                    prompt = doc.RootElement.Clone();
                }
                catch (JsonException)
                {
                    throw new ServerException(
                        ErrorCode.PipelineStagesInvalid,
                        $"Stage {i}: workflow {workflowId} Prompt is invalid JSON.",
                        StatusCodes.Status400BadRequest);
                }

                if (!WorkflowJson.IsApiPrompt(prompt))
                {
                    throw new ServerException(
                        ErrorCode.PipelineStagesInvalid,
                        $"Stage {i}: workflow {workflowId} Prompt must be API-format.",
                        StatusCodes.Status400BadRequest);
                }

                if (i == 0)
                {
                    if (pins.Count > 0)
                    {
                        throw new ServerException(
                            ErrorCode.PipelineHandoffInvalid,
                            "Stage 0 cannot have handoff pins (no previous stage).",
                            StatusCodes.Status400BadRequest);
                    }
                }
                else
                {
                    // Between stages, at least one pin is required (no silent guessing).
                    if (pins.Count == 0)
                    {
                        throw new ServerException(
                            ErrorCode.PipelineHandoffInvalid,
                            $"Stage {i}: pin at least one output→input handoff from the previous stage.",
                            StatusCodes.Status400BadRequest);
                    }

                    PipelineHandoff.ValidateAgainstPrompts(
                        pins,
                        previousPrompt!.Value,
                        prompt,
                        i);
                }

                previousPrompt = prompt;
            }
        }

        private static IReadOnlyList<(long WorkflowId, IReadOnlyList<PipelineHandoffPin> Pins)> NormalizeStages(
            IReadOnlyList<PipelineStageWriteModel>? stages,
            bool requireAtLeastOne)
        {
            if (stages is null || stages.Count == 0)
            {
                if (requireAtLeastOne)
                {
                    throw new ServerException(
                        ErrorCode.PipelineStagesInvalid,
                        "Pipeline needs at least one stage.",
                        StatusCodes.Status400BadRequest);
                }

                return [];
            }

            if (stages.Count > 32)
            {
                throw new ServerException(
                    ErrorCode.PipelineStagesInvalid,
                    "Pipeline supports at most 32 stages.",
                    StatusCodes.Status400BadRequest);
            }

            var result = new List<(long, IReadOnlyList<PipelineHandoffPin>)>(stages.Count);
            for (var i = 0; i < stages.Count; i++)
            {
                var stage = stages[i]
                    ?? throw new ServerException(
                        ErrorCode.PipelineStagesInvalid,
                        $"Stage {i} is null.",
                        StatusCodes.Status400BadRequest);

                if (stage.WorkflowId <= 0)
                {
                    throw new ServerException(
                        ErrorCode.PipelineStagesInvalid,
                        $"Stage {i}: workflow id is invalid.",
                        StatusCodes.Status400BadRequest);
                }

                var pins = PipelineHandoff.Normalize(stage.HandoffPins);
                result.Add((stage.WorkflowId, pins));
            }

            return result;
        }

        private static async Task ReplaceStagesAsync(
            SqliteConnection connection,
            SqliteTransaction tx,
            long pipelineId,
            IReadOnlyList<(long WorkflowId, IReadOnlyList<PipelineHandoffPin> Pins)> stages,
            CancellationToken cancellationToken)
        {
            await using (var clear = connection.CreateCommand())
            {
                clear.Transaction = tx;
                clear.CommandText = $"""
                    DELETE FROM {TPipelineStages}
                    WHERE {TPipelineStages_PipelineId} = $pipelineId
                    """;
                clear.Parameters.AddWithValue("$pipelineId", pipelineId);
                await clear.ExecuteNonQueryAsync(cancellationToken);
            }

            for (var i = 0; i < stages.Count; i++)
            {
                var (workflowId, pins) = stages[i];
                // Persist pins as HandoffJson on the stage row (not a junction table).
                var handoffJson = PipelineHandoff.Serialize(pins);

                await using var insert = connection.CreateCommand();
                insert.Transaction = tx;
                insert.CommandText = $"""
                    INSERT INTO {TPipelineStages} (
                        {TPipelineStages_PipelineId},
                        {TPipelineStages_StageOrder},
                        {TPipelineStages_WorkflowId},
                        {TPipelineStages_HandoffJson}
                    ) VALUES (
                        $pipelineId,
                        $order,
                        $workflowId,
                        $handoff
                    )
                    """;
                insert.Parameters.AddWithValue("$pipelineId", pipelineId);
                insert.Parameters.AddWithValue("$order", i);
                insert.Parameters.AddWithValue("$workflowId", workflowId);
                insert.Parameters.AddWithValue(
                    "$handoff",
                    handoffJson is null ? DBNull.Value : handoffJson);
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        private static async Task EnsureExistsAsync(
            SqliteConnection connection,
            SqliteTransaction? tx,
            long id,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            if (tx is not null)
            {
                read.Transaction = tx;
            }

            read.CommandText = $"""
                SELECT 1 FROM {TPipelines}
                WHERE {TPipelines_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);
            var scalar = await read.ExecuteScalarAsync(cancellationToken);
            if (scalar is null or DBNull)
            {
                throw new ServerException(
                    ErrorCode.PipelineNotFound,
                    "Pipeline is not found.",
                    StatusCodes.Status404NotFound);
            }
        }

        private static string? NormalizeDescription(string? description)
        {
            if (description is null)
            {
                return null;
            }

            var trimmed = description.Trim();
            if (trimmed.Length == 0)
            {
                return null;
            }

            if (trimmed.Length > 500)
            {
                throw new ServerException(
                    ErrorCode.PipelineNameInvalid,
                    "Pipeline description must be at most 500 characters.",
                    StatusCodes.Status400BadRequest);
            }

            return trimmed;
        }
    }
}
