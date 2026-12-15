using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class ProjectCommands
    {
        private readonly string _connectionString;
        private readonly ProjectQueries _queries;
        private readonly Lazy<AssetCommands> _assetCommands;
        private readonly Lazy<WorkflowCommands> _workflowCommands;
        private readonly Lazy<PipelineCommands> _pipelineCommands;

        public ProjectCommands(
            ScribeDBOptions options,
            ProjectQueries queries,
            Lazy<AssetCommands> assetCommands,
            Lazy<WorkflowCommands> workflowCommands,
            Lazy<PipelineCommands> pipelineCommands)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);
            _queries = queries;
            _assetCommands = assetCommands;
            _workflowCommands = workflowCommands;
            _pipelineCommands = pipelineCommands;
        }

        public async Task<ProjectViewModel> CreateAsync(
            ProjectCreateRequest? request,
            CancellationToken cancellationToken)
        {
            if (request is null)
            {
                throw new ServerException(
                    ErrorCode.ProjectAddRequestBodyIsNull,
                    "Request body is null.",
                    StatusCodes.Status400BadRequest);
            }

            var name = ProjectNames.Validate(request.Name);
            var description = NormalizeDescription(request.Description);
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();
            insert.CommandText = $"""
                INSERT INTO {TProjects} (
                    {TProjects_Name},
                    {TProjects_Description},
                    {TProjects_IsFinished},
                    {TProjects_CreatedAt},
                    {TProjects_UpdatedAt}
                ) VALUES (
                    $name,
                    $description,
                    0,
                    $createdAt,
                    $updatedAt
                )
                RETURNING {TProjects_Id}
                """;
            insert.Parameters.AddWithValue("$name", name);
            insert.Parameters.AddWithValue(
                "$description",
                description is null ? DBNull.Value : description);
            insert.Parameters.AddWithValue("$createdAt", now);
            insert.Parameters.AddWithValue("$updatedAt", now);

            long id;
            try
            {
                var scalar = await insert.ExecuteScalarAsync(cancellationToken);
                id = Convert.ToInt64(scalar);
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                throw new ServerException(
                    ErrorCode.ProjectNameOccupied,
                    "A project with that name already exists.",
                    StatusCodes.Status409Conflict);
            }

            return await _queries.GetByIdAsync(id, cancellationToken);
        }

        public async Task UpdateAsync(
            long id,
            ProjectUpdateRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Project id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            if (request is null)
            {
                throw new ServerException(
                    ErrorCode.ProjectAddRequestBodyIsNull,
                    "Request body is null.",
                    StatusCodes.Status400BadRequest);
            }

            var name = request.Name is null ? null : ProjectNames.Validate(request.Name);
            // Description: null property means clear; present string is stored trimmed/nullable.
            var description = NormalizeDescription(request.Description);
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await EnsureExistsAsync(connection, id, cancellationToken);

            await using var update = connection.CreateCommand();
            if (name is null)
            {
                update.CommandText = $"""
                    UPDATE {TProjects} SET
                        {TProjects_Description} = $description,
                        {TProjects_UpdatedAt} = $updatedAt
                    WHERE {TProjects_Id} = $id
                    """;
            }
            else
            {
                update.CommandText = $"""
                    UPDATE {TProjects} SET
                        {TProjects_Name} = $name,
                        {TProjects_Description} = $description,
                        {TProjects_UpdatedAt} = $updatedAt
                    WHERE {TProjects_Id} = $id
                    """;
                update.Parameters.AddWithValue("$name", name);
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
                        ErrorCode.ProjectNotFound,
                        "Project is not found.",
                        StatusCodes.Status404NotFound);
                }
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                throw new ServerException(
                    ErrorCode.ProjectNameOccupied,
                    "A project with that name already exists.",
                    StatusCodes.Status409Conflict);
            }
        }

        public async Task<ProjectViewModel> FinishAsync(long id, CancellationToken cancellationToken)
        {
            await SetFinishedAsync(id, finished: true, cancellationToken);
            return await _queries.GetByIdAsync(id, cancellationToken);
        }

        public async Task<ProjectViewModel> UnfreezeAsync(long id, CancellationToken cancellationToken)
        {
            await SetFinishedAsync(id, finished: false, cancellationToken);
            return await _queries.GetByIdAsync(id, cancellationToken);
        }

        public async Task DeleteAsync(
            long id,
            ProjectDeleteRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Project id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            request ??= new ProjectDeleteRequest();

            long[] sourceAssetIds = [];
            long[] outputAssetIds = [];
            long[] workflowIds = [];
            long[] pipelineIds = [];

            await using (var connection = new SqliteConnection(_connectionString))
            {
                await connection.OpenAsync(cancellationToken);
                await EnsureExistsAsync(connection, id, cancellationToken);

                if (request.DeleteSourceAssets == true)
                {
                    sourceAssetIds = await ReadLinkedAssetIdsAsync(
                        connection, id, ProjectAssetRole_Source, cancellationToken);
                }

                if (request.DeleteOutputAssets == true)
                {
                    outputAssetIds = await ReadLinkedAssetIdsAsync(
                        connection, id, ProjectAssetRole_Output, cancellationToken);
                }

                if (request.DeleteWorkflows == true)
                {
                    workflowIds = await ReadLinkedWorkflowIdsAsync(connection, id, cancellationToken);
                }

                if (request.DeletePipelines == true)
                {
                    pipelineIds = await ReadLinkedPipelineIdsAsync(connection, id, cancellationToken);
                }

                await using var delete = connection.CreateCommand();
                delete.CommandText = $"""
                    DELETE FROM {TProjects}
                    WHERE {TProjects_Id} = $id
                    """;
                delete.Parameters.AddWithValue("$id", id);
                var rows = await delete.ExecuteNonQueryAsync(cancellationToken);
                if (rows == 0)
                {
                    throw new ServerException(
                        ErrorCode.ProjectNotFound,
                        "Project is not found.",
                        StatusCodes.Status404NotFound);
                }
            }

            // Optional member deletes after project (and junctions) are gone — never Jobs.
            var assetIds = sourceAssetIds
                .Concat(outputAssetIds)
                .Distinct()
                .ToArray();
            if (assetIds.Length > 0)
            {
                try
                {
                    await _assetCommands.Value.DeleteBatchAssetAsync(assetIds, cancellationToken);
                }
                catch (ServerException ex) when (ex.Code == ErrorCode.AssetNotFound)
                {
                    // Already removed elsewhere — fine.
                }
            }

            if (workflowIds.Length > 0)
            {
                try
                {
                    await _workflowCommands.Value.DeleteBatchAsync(workflowIds, cancellationToken);
                }
                catch (ServerException ex) when (ex.Code == ErrorCode.WorkflowNotFound)
                {
                    // Already removed elsewhere — fine.
                }
            }

            if (pipelineIds.Length > 0)
            {
                try
                {
                    await _pipelineCommands.Value.DeleteBatchAsync(pipelineIds, cancellationToken);
                }
                catch (ServerException ex) when (ex.Code == ErrorCode.PipelineNotFound)
                {
                    // Already removed elsewhere — fine.
                }
            }
        }

        public async Task LinkAssetAsync(
            long projectId,
            ProjectLinkAssetRequest? request,
            CancellationToken cancellationToken)
        {
            if (request is null || request.AssetId <= 0)
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Asset id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            var role = ProjectNames.NormalizeRole(
                string.IsNullOrWhiteSpace(request.Role) ? ProjectAssetRole_Source : request.Role);

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await EnsureActiveAsync(connection, projectId, cancellationToken);
            await EnsureAssetExistsAsync(connection, request.AssetId, cancellationToken);

            await using var insert = connection.CreateCommand();
            insert.CommandText = $"""
                INSERT OR IGNORE INTO {TProjectAssets} (
                    {TProjectAssets_ProjectId},
                    {TProjectAssets_AssetId},
                    {TProjectAssets_Role}
                ) VALUES ($projectId, $assetId, $role)
                """;
            insert.Parameters.AddWithValue("$projectId", projectId);
            insert.Parameters.AddWithValue("$assetId", request.AssetId);
            insert.Parameters.AddWithValue("$role", role);
            await insert.ExecuteNonQueryAsync(cancellationToken);
            await TouchAsync(connection, projectId, cancellationToken);
        }

        /// <summary>
        /// Link many assets in one transaction (Add multi-file Project Mode auto-link).
        /// Missing asset ids are skipped; duplicates are ignored.
        /// </summary>
        public async Task LinkAssetsBatchAsync(
            long projectId,
            ProjectLinkAssetsBatchRequest? request,
            CancellationToken cancellationToken)
        {
            var ids = (request?.AssetIds ?? [])
                .Where(id => id > 0)
                .Distinct()
                .ToArray();

            if (ids.Length == 0)
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Asset id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            var role = ProjectNames.NormalizeRole(
                string.IsNullOrWhiteSpace(request?.Role) ? ProjectAssetRole_Source : request!.Role);

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await EnsureActiveAsync(connection, projectId, cancellationToken);

            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            try
            {
                foreach (var assetId in ids)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    // Soft-skip missing assets so one bad id does not undo the Add.
                    if (!await AssetExistsAsync(connection, transaction, assetId, cancellationToken))
                    {
                        continue;
                    }

                    await using var insert = connection.CreateCommand();
                    insert.Transaction = transaction;
                    insert.CommandText = $"""
                        INSERT OR IGNORE INTO {TProjectAssets} (
                            {TProjectAssets_ProjectId},
                            {TProjectAssets_AssetId},
                            {TProjectAssets_Role}
                        ) VALUES ($projectId, $assetId, $role)
                        """;
                    insert.Parameters.AddWithValue("$projectId", projectId);
                    insert.Parameters.AddWithValue("$assetId", assetId);
                    insert.Parameters.AddWithValue("$role", role);
                    await insert.ExecuteNonQueryAsync(cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }

            await TouchAsync(connection, projectId, cancellationToken);
        }

        public async Task UnlinkAssetAsync(
            long projectId,
            long assetId,
            string? role,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(projectId) || assetId <= 0)
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Project or asset id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await EnsureExistsAsync(connection, projectId, cancellationToken);

            await using var delete = connection.CreateCommand();
            if (string.IsNullOrWhiteSpace(role))
            {
                delete.CommandText = $"""
                    DELETE FROM {TProjectAssets}
                    WHERE {TProjectAssets_ProjectId} = $projectId
                      AND {TProjectAssets_AssetId} = $assetId
                    """;
            }
            else
            {
                var normalized = ProjectNames.NormalizeRole(role);
                delete.CommandText = $"""
                    DELETE FROM {TProjectAssets}
                    WHERE {TProjectAssets_ProjectId} = $projectId
                      AND {TProjectAssets_AssetId} = $assetId
                      AND {TProjectAssets_Role} = $role
                    """;
                delete.Parameters.AddWithValue("$role", normalized);
            }

            delete.Parameters.AddWithValue("$projectId", projectId);
            delete.Parameters.AddWithValue("$assetId", assetId);
            var rows = await delete.ExecuteNonQueryAsync(cancellationToken);
            if (rows == 0)
            {
                throw new ServerException(
                    ErrorCode.ProjectMemberNotFound,
                    "Asset is not linked to this project.",
                    StatusCodes.Status404NotFound);
            }

            await TouchAsync(connection, projectId, cancellationToken);
        }

        public async Task LinkWorkflowAsync(
            long projectId,
            ProjectLinkWorkflowRequest? request,
            CancellationToken cancellationToken)
        {
            if (request is null || request.WorkflowId <= 0)
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Workflow id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await EnsureActiveAsync(connection, projectId, cancellationToken);
            await EnsureWorkflowExistsAsync(connection, request.WorkflowId, cancellationToken);

            await using var insert = connection.CreateCommand();
            insert.CommandText = $"""
                INSERT OR IGNORE INTO {TProjectWorkflows} (
                    {TProjectWorkflows_ProjectId},
                    {TProjectWorkflows_WorkflowId}
                ) VALUES ($projectId, $workflowId)
                """;
            insert.Parameters.AddWithValue("$projectId", projectId);
            insert.Parameters.AddWithValue("$workflowId", request.WorkflowId);
            await insert.ExecuteNonQueryAsync(cancellationToken);
            await TouchAsync(connection, projectId, cancellationToken);
        }

        public async Task UnlinkWorkflowAsync(
            long projectId,
            long workflowId,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(projectId) || workflowId <= 0)
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Project or workflow id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await EnsureExistsAsync(connection, projectId, cancellationToken);

            await using var delete = connection.CreateCommand();
            delete.CommandText = $"""
                DELETE FROM {TProjectWorkflows}
                WHERE {TProjectWorkflows_ProjectId} = $projectId
                  AND {TProjectWorkflows_WorkflowId} = $workflowId
                """;
            delete.Parameters.AddWithValue("$projectId", projectId);
            delete.Parameters.AddWithValue("$workflowId", workflowId);
            var rows = await delete.ExecuteNonQueryAsync(cancellationToken);
            if (rows == 0)
            {
                throw new ServerException(
                    ErrorCode.ProjectMemberNotFound,
                    "Workflow is not linked to this project.",
                    StatusCodes.Status404NotFound);
            }

            await TouchAsync(connection, projectId, cancellationToken);
        }

        public async Task LinkPipelineAsync(
            long projectId,
            ProjectLinkPipelineRequest? request,
            CancellationToken cancellationToken)
        {
            if (request is null || request.PipelineId <= 0)
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Pipeline id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await EnsureActiveAsync(connection, projectId, cancellationToken);
            await EnsurePipelineExistsAsync(connection, request.PipelineId, cancellationToken);

            await using var insert = connection.CreateCommand();
            insert.CommandText = $"""
                INSERT OR IGNORE INTO {TProjectPipelines} (
                    {TProjectPipelines_ProjectId},
                    {TProjectPipelines_PipelineId}
                ) VALUES ($projectId, $pipelineId)
                """;
            insert.Parameters.AddWithValue("$projectId", projectId);
            insert.Parameters.AddWithValue("$pipelineId", request.PipelineId);
            await insert.ExecuteNonQueryAsync(cancellationToken);
            await TouchAsync(connection, projectId, cancellationToken);
        }

        public async Task UnlinkPipelineAsync(
            long projectId,
            long pipelineId,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(projectId) || pipelineId <= 0)
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Project or pipeline id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await EnsureExistsAsync(connection, projectId, cancellationToken);

            await using var delete = connection.CreateCommand();
            delete.CommandText = $"""
                DELETE FROM {TProjectPipelines}
                WHERE {TProjectPipelines_ProjectId} = $projectId
                  AND {TProjectPipelines_PipelineId} = $pipelineId
                """;
            delete.Parameters.AddWithValue("$projectId", projectId);
            delete.Parameters.AddWithValue("$pipelineId", pipelineId);
            var rows = await delete.ExecuteNonQueryAsync(cancellationToken);
            if (rows == 0)
            {
                throw new ServerException(
                    ErrorCode.ProjectMemberNotFound,
                    "Pipeline is not linked to this project.",
                    StatusCodes.Status404NotFound);
            }

            await TouchAsync(connection, projectId, cancellationToken);
        }

        /// <summary>
        /// Attach a pipeline stage job to unfinished projects that already contain the pipeline,
        /// and pin to explicit unfinished Project Mode when requested (links only).
        /// </summary>
        public async Task AutoAttachJobFromPipelineAsync(
            long jobId,
            long pipelineId,
            CancellationToken cancellationToken,
            long? projectId = null)
        {
            if (jobId <= 0 || pipelineId <= 0)
            {
                return;
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var insert = connection.CreateCommand();
            insert.CommandText = $"""
                INSERT OR IGNORE INTO {TProjectJobs} (
                    {TProjectJobs_ProjectId},
                    {TProjectJobs_JobId}
                )
                SELECT pp.{TProjectPipelines_ProjectId}, $jobId
                FROM {TProjectPipelines} AS pp
                JOIN {TProjects} AS p ON p.{TProjects_Id} = pp.{TProjectPipelines_ProjectId}
                WHERE pp.{TProjectPipelines_PipelineId} = $pipelineId
                  AND p.{TProjects_IsFinished} = 0
                """;
            insert.Parameters.AddWithValue("$jobId", jobId);
            insert.Parameters.AddWithValue("$pipelineId", pipelineId);
            await insert.ExecuteNonQueryAsync(cancellationToken);

            if (projectId is > 0)
            {
                await using var pin = connection.CreateCommand();
                pin.CommandText = $"""
                    INSERT OR IGNORE INTO {TProjectJobs} (
                        {TProjectJobs_ProjectId},
                        {TProjectJobs_JobId}
                    )
                    SELECT p.{TProjects_Id}, $jobId
                    FROM {TProjects} AS p
                    WHERE p.{TProjects_Id} = $projectId
                      AND p.{TProjects_IsFinished} = 0
                    """;
                pin.Parameters.AddWithValue("$projectId", projectId.Value);
                pin.Parameters.AddWithValue("$jobId", jobId);
                await pin.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        /// <summary>
        /// Indexed join: attach a new job to unfinished projects that already contain
        /// the source workflow or source asset. When <paramref name="projectId"/> is set
        /// (unfinished Project Mode), also pin the job to that project (link only).
        /// </summary>
        public async Task AutoAttachJobAsync(
            long jobId,
            long? sourceAssetId,
            long? sourceWorkflowId,
            CancellationToken cancellationToken,
            long? projectId = null)
        {
            if (jobId <= 0)
            {
                return;
            }

            var hasSource = sourceAssetId is > 0 || sourceWorkflowId is > 0;
            var hasProject = projectId is > 0;
            if (!hasSource && !hasProject)
            {
                return;
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            if (hasSource)
            {
                await using var insert = connection.CreateCommand();
                if (sourceWorkflowId is > 0 && sourceAssetId is > 0)
                {
                    insert.CommandText = $"""
                        INSERT OR IGNORE INTO {TProjectJobs} (
                            {TProjectJobs_ProjectId},
                            {TProjectJobs_JobId}
                        )
                        SELECT DISTINCT p.{TProjects_Id}, $jobId
                        FROM {TProjects} AS p
                        WHERE p.{TProjects_IsFinished} = 0
                          AND (
                            EXISTS (
                                SELECT 1 FROM {TProjectWorkflows} AS pw
                                WHERE pw.{TProjectWorkflows_ProjectId} = p.{TProjects_Id}
                                  AND pw.{TProjectWorkflows_WorkflowId} = $workflowId)
                            OR EXISTS (
                                SELECT 1 FROM {TProjectAssets} AS pa
                                WHERE pa.{TProjectAssets_ProjectId} = p.{TProjects_Id}
                                  AND pa.{TProjectAssets_AssetId} = $assetId)
                          )
                        """;
                    insert.Parameters.AddWithValue("$workflowId", sourceWorkflowId.Value);
                    insert.Parameters.AddWithValue("$assetId", sourceAssetId.Value);
                }
                else if (sourceWorkflowId is > 0)
                {
                    insert.CommandText = $"""
                        INSERT OR IGNORE INTO {TProjectJobs} (
                            {TProjectJobs_ProjectId},
                            {TProjectJobs_JobId}
                        )
                        SELECT pw.{TProjectWorkflows_ProjectId}, $jobId
                        FROM {TProjectWorkflows} AS pw
                        JOIN {TProjects} AS p ON p.{TProjects_Id} = pw.{TProjectWorkflows_ProjectId}
                        WHERE pw.{TProjectWorkflows_WorkflowId} = $workflowId
                          AND p.{TProjects_IsFinished} = 0
                        """;
                    insert.Parameters.AddWithValue("$workflowId", sourceWorkflowId.Value);
                }
                else
                {
                    insert.CommandText = $"""
                        INSERT OR IGNORE INTO {TProjectJobs} (
                            {TProjectJobs_ProjectId},
                            {TProjectJobs_JobId}
                        )
                        SELECT pa.{TProjectAssets_ProjectId}, $jobId
                        FROM {TProjectAssets} AS pa
                        JOIN {TProjects} AS p ON p.{TProjects_Id} = pa.{TProjectAssets_ProjectId}
                        WHERE pa.{TProjectAssets_AssetId} = $assetId
                          AND p.{TProjects_IsFinished} = 0
                        """;
                    insert.Parameters.AddWithValue("$assetId", sourceAssetId!.Value);
                }

                insert.Parameters.AddWithValue("$jobId", jobId);
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }

            if (hasProject)
            {
                // Explicit unfinished Project Mode pin (junction only).
                await using var pin = connection.CreateCommand();
                pin.CommandText = $"""
                    INSERT OR IGNORE INTO {TProjectJobs} (
                        {TProjectJobs_ProjectId},
                        {TProjectJobs_JobId}
                    )
                    SELECT p.{TProjects_Id}, $jobId
                    FROM {TProjects} AS p
                    WHERE p.{TProjects_Id} = $projectId
                      AND p.{TProjects_IsFinished} = 0
                    """;
                pin.Parameters.AddWithValue("$projectId", projectId!.Value);
                pin.Parameters.AddWithValue("$jobId", jobId);
                await pin.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        /// <summary>
        /// Attach saved job outputs as Role=Output to unfinished projects that already
        /// contain this job (via auto-attach at start). When <paramref name="projectId"/>
        /// is set (unfinished Project Mode), also pin outputs there (links only).
        /// </summary>
        public async Task AutoAttachOutputAssetsAsync(
            long jobId,
            IReadOnlyList<long> assetIds,
            CancellationToken cancellationToken,
            long? projectId = null)
        {
            if (jobId <= 0 || assetIds is null || assetIds.Count == 0)
            {
                return;
            }

            var ids = assetIds.Where(id => id > 0).Distinct().ToArray();
            if (ids.Length == 0)
            {
                return;
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            foreach (var assetId in ids)
            {
                await using var insert = connection.CreateCommand();
                insert.CommandText = $"""
                    INSERT OR IGNORE INTO {TProjectAssets} (
                        {TProjectAssets_ProjectId},
                        {TProjectAssets_AssetId},
                        {TProjectAssets_Role}
                    )
                    SELECT pj.{TProjectJobs_ProjectId}, $assetId, $role
                    FROM {TProjectJobs} AS pj
                    JOIN {TProjects} AS p ON p.{TProjects_Id} = pj.{TProjectJobs_ProjectId}
                    WHERE pj.{TProjectJobs_JobId} = $jobId
                      AND p.{TProjects_IsFinished} = 0
                    """;
                insert.Parameters.AddWithValue("$assetId", assetId);
                insert.Parameters.AddWithValue("$role", ProjectAssetRole_Output);
                insert.Parameters.AddWithValue("$jobId", jobId);
                await insert.ExecuteNonQueryAsync(cancellationToken);

                if (projectId is > 0)
                {
                    await using var pin = connection.CreateCommand();
                    pin.CommandText = $"""
                        INSERT OR IGNORE INTO {TProjectAssets} (
                            {TProjectAssets_ProjectId},
                            {TProjectAssets_AssetId},
                            {TProjectAssets_Role}
                        )
                        SELECT p.{TProjects_Id}, $assetId, $role
                        FROM {TProjects} AS p
                        WHERE p.{TProjects_Id} = $projectId
                          AND p.{TProjects_IsFinished} = 0
                        """;
                    pin.Parameters.AddWithValue("$assetId", assetId);
                    pin.Parameters.AddWithValue("$role", ProjectAssetRole_Output);
                    pin.Parameters.AddWithValue("$projectId", projectId.Value);
                    await pin.ExecuteNonQueryAsync(cancellationToken);
                }
            }
        }

        private async Task SetFinishedAsync(long id, bool finished, CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Project id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var update = connection.CreateCommand();
            update.CommandText = $"""
                UPDATE {TProjects} SET
                    {TProjects_IsFinished} = $finished,
                    {TProjects_UpdatedAt} = $updatedAt
                WHERE {TProjects_Id} = $id
                """;
            update.Parameters.AddWithValue("$id", id);
            update.Parameters.AddWithValue("$finished", finished ? 1 : 0);
            update.Parameters.AddWithValue("$updatedAt", now);
            var rows = await update.ExecuteNonQueryAsync(cancellationToken);
            if (rows == 0)
            {
                throw new ServerException(
                    ErrorCode.ProjectNotFound,
                    "Project is not found.",
                    StatusCodes.Status404NotFound);
            }
        }

        private static async Task EnsureExistsAsync(
            SqliteConnection connection,
            long id,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT 1 FROM {TProjects} WHERE {TProjects_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);
            var found = await read.ExecuteScalarAsync(cancellationToken);
            if (found is null || found is DBNull)
            {
                throw new ServerException(
                    ErrorCode.ProjectNotFound,
                    "Project is not found.",
                    StatusCodes.Status404NotFound);
            }
        }

        private static async Task EnsureActiveAsync(
            SqliteConnection connection,
            long id,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "Project id is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TProjects_IsFinished}
                FROM {TProjects}
                WHERE {TProjects_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);
            var scalar = await read.ExecuteScalarAsync(cancellationToken);
            if (scalar is null || scalar is DBNull)
            {
                throw new ServerException(
                    ErrorCode.ProjectNotFound,
                    "Project is not found.",
                    StatusCodes.Status404NotFound);
            }

            if (Convert.ToInt32(scalar) > 0)
            {
                throw new ServerException(
                    ErrorCode.ProjectFinished,
                    "Finished projects cannot accept new members. Unfreeze first.",
                    StatusCodes.Status409Conflict);
            }
        }

        private static async Task EnsureAssetExistsAsync(
            SqliteConnection connection,
            long assetId,
            CancellationToken cancellationToken)
        {
            if (!await AssetExistsAsync(connection, transaction: null, assetId, cancellationToken))
            {
                throw new ServerException(
                    ErrorCode.AssetNotFound,
                    "Asset is not found.",
                    StatusCodes.Status404NotFound);
            }
        }

        private static async Task<bool> AssetExistsAsync(
            SqliteConnection connection,
            SqliteTransaction? transaction,
            long assetId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            if (transaction is not null)
            {
                read.Transaction = transaction;
            }

            read.CommandText = $"""
                SELECT 1 FROM {TAssets} WHERE {TAssets_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", assetId);
            var found = await read.ExecuteScalarAsync(cancellationToken);
            return found is not null && found is not DBNull;
        }

        private static async Task EnsureWorkflowExistsAsync(
            SqliteConnection connection,
            long workflowId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT 1 FROM {TWorkflows} WHERE {TWorkflows_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", workflowId);
            var found = await read.ExecuteScalarAsync(cancellationToken);
            if (found is null || found is DBNull)
            {
                throw new ServerException(
                    ErrorCode.WorkflowNotFound,
                    "Workflow is not found.",
                    StatusCodes.Status404NotFound);
            }
        }

        private static async Task EnsurePipelineExistsAsync(
            SqliteConnection connection,
            long pipelineId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT 1 FROM {TPipelines} WHERE {TPipelines_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", pipelineId);
            var found = await read.ExecuteScalarAsync(cancellationToken);
            if (found is null || found is DBNull)
            {
                throw new ServerException(
                    ErrorCode.PipelineNotFound,
                    "Pipeline is not found.",
                    StatusCodes.Status404NotFound);
            }
        }

        private static async Task TouchAsync(
            SqliteConnection connection,
            long id,
            CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            await using var update = connection.CreateCommand();
            update.CommandText = $"""
                UPDATE {TProjects} SET {TProjects_UpdatedAt} = $updatedAt
                WHERE {TProjects_Id} = $id
                """;
            update.Parameters.AddWithValue("$id", id);
            update.Parameters.AddWithValue("$updatedAt", now);
            await update.ExecuteNonQueryAsync(cancellationToken);
        }

        private static async Task<long[]> ReadLinkedAssetIdsAsync(
            SqliteConnection connection,
            long projectId,
            string role,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TProjectAssets_AssetId}
                FROM {TProjectAssets}
                WHERE {TProjectAssets_ProjectId} = $projectId
                  AND {TProjectAssets_Role} = $role
                """;
            read.Parameters.AddWithValue("$projectId", projectId);
            read.Parameters.AddWithValue("$role", role);

            var ids = new List<long>();
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                ids.Add(reader.GetInt64(0));
            }

            return ids.ToArray();
        }

        private static async Task<long[]> ReadLinkedWorkflowIdsAsync(
            SqliteConnection connection,
            long projectId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TProjectWorkflows_WorkflowId}
                FROM {TProjectWorkflows}
                WHERE {TProjectWorkflows_ProjectId} = $projectId
                """;
            read.Parameters.AddWithValue("$projectId", projectId);

            var ids = new List<long>();
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                ids.Add(reader.GetInt64(0));
            }

            return ids.ToArray();
        }

        private static async Task<long[]> ReadLinkedPipelineIdsAsync(
            SqliteConnection connection,
            long projectId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TProjectPipelines_PipelineId}
                FROM {TProjectPipelines}
                WHERE {TProjectPipelines_ProjectId} = $projectId
                """;
            read.Parameters.AddWithValue("$projectId", projectId);

            var ids = new List<long>();
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                ids.Add(reader.GetInt64(0));
            }

            return ids.ToArray();
        }

        private static string? NormalizeDescription(string? description)
        {
            if (description is null)
            {
                return null;
            }

            var trimmed = description.Trim();
            return string.IsNullOrEmpty(trimmed) ? null : trimmed;
        }
    }
}
