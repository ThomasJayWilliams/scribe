using System.Text;
using Microsoft.Data.Sqlite;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class PipelineQueries
    {
        private readonly string _connectionString;

        public PipelineQueries(ScribeDBOptions options)
        {
            _connectionString = SqliteHelper.BuildConnectionString(options.DatabasePath);
        }

        public async Task<PagedResponse<PipelineShortViewModel>> ListAsync(
            PipelineListRequest request,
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
                SELECT p.{TPipelines_Id},
                    p.{TPipelines_Name},
                    p.{TPipelines_Description},
                    p.{TPipelines_CreatedAt},
                    p.{TPipelines_UpdatedAt},
                    (SELECT COUNT(*) FROM {TPipelineStages} AS s
                        WHERE s.{TPipelineStages_PipelineId} = p.{TPipelines_Id}) AS StageCount,
                    (SELECT GROUP_CONCAT(stageNames.WorkflowName, char(31))
                        FROM (
                            SELECT IFNULL(w.{TWorkflows_Name}, '') AS WorkflowName
                            FROM {TPipelineStages} AS s
                            LEFT JOIN {TWorkflows} AS w
                                ON w.{TWorkflows_Id} = s.{TPipelineStages_WorkflowId}
                            WHERE s.{TPipelineStages_PipelineId} = p.{TPipelines_Id}
                            ORDER BY s.{TPipelineStages_StageOrder} ASC
                        ) AS stageNames) AS StageWorkflowNames,
                    COUNT(*) OVER() AS TotalCount
                FROM {TPipelines} AS p
                """);

            var where = new List<string>();
            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                where.Add($"""
                    (p.{TPipelines_Name} LIKE $likeSearch
                     OR IFNULL(p.{TPipelines_Description}, '') LIKE $likeSearch)
                    """);
                read.Parameters.AddWithValue("$likeSearch", "%" + request.Search.Trim() + "%");
            }

            if (request.ProjectId is > 0)
            {
                where.Add($"""
                    EXISTS (
                        SELECT 1 FROM {TProjectPipelines} AS pp
                        WHERE pp.{TProjectPipelines_PipelineId} = p.{TPipelines_Id}
                          AND pp.{TProjectPipelines_ProjectId} = $projectId)
                    """);
                read.Parameters.AddWithValue("$projectId", request.ProjectId.Value);
            }

            if (where.Count > 0)
            {
                sql.Append(" WHERE ").Append(string.Join(" AND ", where));
            }

            sql.Append($"""
                 ORDER BY p.{TPipelines_CreatedAt} DESC, p.{TPipelines_Id} DESC
                LIMIT $pageSize OFFSET $offset
                """);
            read.Parameters.AddWithValue("$pageSize", pageSize);
            read.Parameters.AddWithValue("$offset", offset);
            read.CommandText = sql.ToString();

            var items = new List<PipelineShortViewModel>();
            var totalCount = 0;
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var namesCsv = reader.IsDBNull(6) ? null : reader.GetString(6);
                items.Add(new PipelineShortViewModel
                {
                    Id = reader.GetInt64(0),
                    Name = reader.GetString(1),
                    Description = reader.IsDBNull(2) ? null : reader.GetString(2),
                    CreatedAt = reader.GetInt64(3),
                    UpdatedAt = reader.GetInt64(4),
                    StageCount = reader.GetInt32(5),
                    StageWorkflowNames = SplitStageWorkflowNames(namesCsv)
                });
                totalCount = reader.GetInt32(7);
            }

            return new PagedResponse<PipelineShortViewModel>
            {
                Items = items,
                TotalCount = totalCount
            };
        }

        private static IReadOnlyList<string> SplitStageWorkflowNames(string? csv)
        {
            if (string.IsNullOrEmpty(csv))
            {
                return [];
            }

            return csv.Split('\u001f', StringSplitOptions.None);
        }

        public async Task<PipelineViewModel> GetByIdAsync(long id, CancellationToken cancellationToken)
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

            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT p.{TPipelines_Id},
                    p.{TPipelines_Name},
                    p.{TPipelines_Description},
                    p.{TPipelines_CreatedAt},
                    p.{TPipelines_UpdatedAt}
                FROM {TPipelines} AS p
                WHERE p.{TPipelines_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", id);

            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new ServerException(
                    ErrorCode.PipelineNotFound,
                    "Pipeline is not found.",
                    StatusCodes.Status404NotFound);
            }

            var model = new PipelineViewModel
            {
                Id = reader.GetInt64(0),
                Name = reader.GetString(1),
                Description = reader.IsDBNull(2) ? null : reader.GetString(2),
                CreatedAt = reader.GetInt64(3),
                UpdatedAt = reader.GetInt64(4)
            };
            await reader.CloseAsync();

            model.Stages = await LoadStagesAsync(connection, id, cancellationToken);
            return model;
        }

        public async Task<IReadOnlyList<PipelineStageViewModel>> GetStagesAsync(
            long pipelineId,
            CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            return await LoadStagesAsync(connection, pipelineId, cancellationToken);
        }

        /// <summary>
        /// Build chain progress from a pipeline stage job (confirmed schema: no PipelineRuns).
        /// Collects sibling jobs sharing PipelineId that form this chain via stage order.
        /// </summary>
        public async Task<PipelineRunViewModel> GetRunFromJobAsync(
            ComfyCloudJobViewModel currentJob,
            CancellationToken cancellationToken,
            Func<long, CancellationToken, Task<ComfyCloudJobViewModel>>? loadJob = null)
        {
            if (currentJob.PipelineId is not > 0 || currentJob.PipelineStageOrder is not >= 0)
            {
                throw new ServerException(
                    ErrorCode.PipelineRunNotActive,
                    "Job is not a pipeline stage.",
                    StatusCodes.Status400BadRequest);
            }

            var pipeline = await GetByIdAsync(currentJob.PipelineId.Value, cancellationToken);
            var jobByStage = await LoadPipelineJobsAroundAsync(
                connectionString: _connectionString,
                pipelineId: pipeline.Id,
                aroundJobId: currentJob.Id,
                cancellationToken);

            // Prefer the freshest loaded detail for the current stage.
            jobByStage[currentJob.PipelineStageOrder.Value] = currentJob;

            var stageStatuses = new List<PipelineRunStageStatus>(pipeline.Stages.Count);
            foreach (var stage in pipeline.Stages)
            {
                jobByStage.TryGetValue(stage.StageOrder, out var job);
                string status;
                if (job is null)
                {
                    status = stage.StageOrder < currentJob.PipelineStageOrder.Value ? "done" : "queued";
                }
                else if (string.Equals(job.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
                {
                    status = "done";
                }
                else if (ComfyCloudJobLogic.IsTerminal(job.Status))
                {
                    status = string.Equals(job.Status, "canceled", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(job.Status, "cancelled", StringComparison.OrdinalIgnoreCase)
                        ? "cancelled"
                        : "failed";
                }
                else
                {
                    status = "running";
                }

                stageStatuses.Add(new PipelineRunStageStatus
                {
                    StageOrder = stage.StageOrder,
                    WorkflowId = stage.WorkflowId,
                    WorkflowName = stage.WorkflowName,
                    Status = status,
                    JobId = job?.Id
                });
            }

            var currentOrder = currentJob.PipelineStageOrder.Value;
            var pauseAfterEachStage = currentJob.PipelinePauseAfterEachStage == true;
            var chainStatus = PipelineRunStatuses.Running;
            var canContinue = false;
            // Prefer an already-started next stage in this run window over a Continue gate.
            var hasNextInRun = jobByStage.TryGetValue(currentOrder + 1, out var nextInRun)
                && nextInRun is not null
                && nextInRun.Id > 0
                && nextInRun.Id != currentJob.Id;

            if (hasNextInRun)
            {
                canContinue = false;
                if (string.Equals(nextInRun!.Status, "succeeded", StringComparison.OrdinalIgnoreCase)
                    && currentOrder + 2 >= pipeline.Stages.Count)
                {
                    chainStatus = PipelineRunStatuses.Completed;
                }
                else if (ComfyCloudJobLogic.IsTerminal(nextInRun.Status)
                    && !string.Equals(nextInRun.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
                {
                    chainStatus = string.Equals(nextInRun.Status, "canceled", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(nextInRun.Status, "cancelled", StringComparison.OrdinalIgnoreCase)
                        ? PipelineRunStatuses.Cancelled
                        : PipelineRunStatuses.Failed;
                }
                else
                {
                    chainStatus = PipelineRunStatuses.Running;
                }
            }
            else if (string.Equals(currentJob.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
            {
                if (currentOrder + 1 >= pipeline.Stages.Count)
                {
                    chainStatus = PipelineRunStatuses.Completed;
                }
                else
                {
                    canContinue = true;
                    chainStatus = pauseAfterEachStage
                        ? PipelineRunStatuses.Paused
                        : PipelineRunStatuses.Running;
                }
            }
            else if (ComfyCloudJobLogic.IsTerminal(currentJob.Status))
            {
                chainStatus = string.Equals(currentJob.Status, "canceled", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(currentJob.Status, "cancelled", StringComparison.OrdinalIgnoreCase)
                    ? PipelineRunStatuses.Cancelled
                    : PipelineRunStatuses.Failed;
            }

            ComfyCloudJobViewModel? detail = currentJob;
            if (loadJob is not null)
            {
                detail = await loadJob(currentJob.Id, cancellationToken);
            }

            return new PipelineRunViewModel
            {
                PipelineId = pipeline.Id,
                PipelineName = pipeline.Name,
                PauseAfterEachStage = pauseAfterEachStage,
                StageCount = pipeline.Stages.Count,
                CurrentStageOrder = currentOrder,
                Status = chainStatus,
                CurrentJob = detail,
                Stages = stageStatuses,
                CanContinue = canContinue
            };
        }

        /// <summary>
        /// Load Prompt JSON for a workflow (for pin dry-run). Returns null when missing.
        /// </summary>
        public async Task<string?> GetWorkflowPromptJsonAsync(
            long workflowId,
            CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT {TWorkflows_PromptJson}
                FROM {TWorkflows}
                WHERE {TWorkflows_Id} = $id
                """;
            read.Parameters.AddWithValue("$id", workflowId);
            var scalar = await read.ExecuteScalarAsync(cancellationToken);
            if (scalar is null or DBNull)
            {
                return null;
            }

            var text = Convert.ToString(scalar);
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }

        private static async Task<IReadOnlyList<PipelineStageViewModel>> LoadStagesAsync(
            SqliteConnection connection,
            long pipelineId,
            CancellationToken cancellationToken)
        {
            await using var read = connection.CreateCommand();
            read.CommandText = $"""
                SELECT s.{TPipelineStages_StageOrder},
                    s.{TPipelineStages_WorkflowId},
                    s.{TPipelineStages_HandoffJson},
                    w.{TWorkflows_Name},
                    CASE
                        WHEN w.{TWorkflows_PromptJson} IS NOT NULL
                            AND length(trim(w.{TWorkflows_PromptJson})) > 0
                        THEN 1 ELSE 0
                    END
                FROM {TPipelineStages} AS s
                LEFT JOIN {TWorkflows} AS w ON w.{TWorkflows_Id} = s.{TPipelineStages_WorkflowId}
                WHERE s.{TPipelineStages_PipelineId} = $pipelineId
                ORDER BY s.{TPipelineStages_StageOrder} ASC
                """;
            read.Parameters.AddWithValue("$pipelineId", pipelineId);

            var stages = new List<PipelineStageViewModel>();
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var handoffJson = reader.IsDBNull(2) ? null : reader.GetString(2);
                stages.Add(new PipelineStageViewModel
                {
                    StageOrder = reader.GetInt32(0),
                    WorkflowId = reader.GetInt64(1),
                    HandoffPins = PipelineHandoff.Deserialize(handoffJson),
                    WorkflowName = reader.IsDBNull(3) ? null : reader.GetString(3),
                    WorkflowHasPrompt = reader.GetInt64(4) != 0
                });
            }

            return stages;
        }

        /// <summary>
        /// Jobs for the single run chain that contains <paramref name="aroundJobId"/>.
        /// Without PipelineRuns, a run is the stage-0 root at-or-before the anchor plus later
        /// stage jobs created at/after that root — older runs are excluded.
        /// </summary>
        private static async Task<Dictionary<int, ComfyCloudJobViewModel>> LoadPipelineJobsAroundAsync(
            string connectionString,
            long pipelineId,
            long aroundJobId,
            CancellationToken cancellationToken)
        {
            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(cancellationToken);

            long anchorId = aroundJobId;
            int anchorOrder = 0;
            long anchorCreated = 0;
            string anchorStatus = "unknown";

            await using (var anchorRead = connection.CreateCommand())
            {
                anchorRead.CommandText = $"""
                    SELECT {TComfyCloudJobs_Id},
                        {TComfyCloudJobs_PipelineStageOrder},
                        {TComfyCloudJobs_Status},
                        {TComfyCloudJobs_CreatedAt}
                    FROM {TComfyCloudJobs}
                    WHERE {TComfyCloudJobs_Id} = $id
                      AND {TComfyCloudJobs_PipelineId} = $pipelineId
                    """;
                anchorRead.Parameters.AddWithValue("$id", aroundJobId);
                anchorRead.Parameters.AddWithValue("$pipelineId", pipelineId);
                await using var anchorReader = await anchorRead.ExecuteReaderAsync(cancellationToken);
                if (!await anchorReader.ReadAsync(cancellationToken) || anchorReader.IsDBNull(1))
                {
                    return new Dictionary<int, ComfyCloudJobViewModel>();
                }

                anchorId = anchorReader.GetInt64(0);
                anchorOrder = anchorReader.GetInt32(1);
                anchorStatus = anchorReader.GetString(2);
                anchorCreated = anchorReader.GetInt64(3);
            }

            long rootId = anchorId;
            long rootCreated = anchorCreated;
            if (anchorOrder > 0)
            {
                await using var rootRead = connection.CreateCommand();
                rootRead.CommandText = $"""
                    SELECT {TComfyCloudJobs_Id}, {TComfyCloudJobs_CreatedAt}
                    FROM {TComfyCloudJobs}
                    WHERE {TComfyCloudJobs_PipelineId} = $pipelineId
                      AND {TComfyCloudJobs_PipelineStageOrder} = 0
                      AND (
                        {TComfyCloudJobs_CreatedAt} < $created
                        OR (
                          {TComfyCloudJobs_CreatedAt} = $created
                          AND {TComfyCloudJobs_Id} <= $id
                        )
                      )
                    ORDER BY {TComfyCloudJobs_CreatedAt} DESC, {TComfyCloudJobs_Id} DESC
                    LIMIT 1
                    """;
                rootRead.Parameters.AddWithValue("$pipelineId", pipelineId);
                rootRead.Parameters.AddWithValue("$created", anchorCreated);
                rootRead.Parameters.AddWithValue("$id", anchorId);
                await using var rootReader = await rootRead.ExecuteReaderAsync(cancellationToken);
                if (await rootReader.ReadAsync(cancellationToken))
                {
                    rootId = rootReader.GetInt64(0);
                    rootCreated = rootReader.GetInt64(1);
                }
            }

            await using var read = connection.CreateCommand();
            var sql = new StringBuilder();
            sql.Append("SELECT ").Append(TComfyCloudJobs_Id).Append(", ")
                .Append(TComfyCloudJobs_PipelineStageOrder).Append(", ")
                .Append(TComfyCloudJobs_Status)
                .Append(" FROM ").Append(TComfyCloudJobs)
                .Append(" WHERE ").Append(TComfyCloudJobs_PipelineId).Append(" = $pipelineId")
                .Append(" AND ").Append(TComfyCloudJobs_PipelineStageOrder).Append(" IS NOT NULL")
                .Append(" AND (")
                .Append(TComfyCloudJobs_CreatedAt).Append(" > $rootCreated OR (")
                .Append(TComfyCloudJobs_CreatedAt).Append(" = $rootCreated AND ")
                .Append(TComfyCloudJobs_Id).Append(" >= $rootId))")
                .Append(" ORDER BY ").Append(TComfyCloudJobs_PipelineStageOrder).Append(" ASC, ")
                .Append(TComfyCloudJobs_CreatedAt).Append(" ASC, ")
                .Append(TComfyCloudJobs_Id).Append(" ASC")
                .Append(" LIMIT $limit");
            read.CommandText = sql.ToString();
            read.Parameters.AddWithValue("$pipelineId", pipelineId);
            read.Parameters.AddWithValue("$rootCreated", rootCreated);
            read.Parameters.AddWithValue("$rootId", rootId);
            read.Parameters.AddWithValue("$limit", PipelineLimits.RunJobWindowLimit);

            var map = new Dictionary<int, ComfyCloudJobViewModel>();
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (reader.IsDBNull(1))
                {
                    continue;
                }

                var order = reader.GetInt32(1);
                // First (earliest) job per stage in this run window — skip older-run leakage.
                if (map.ContainsKey(order))
                {
                    continue;
                }

                map[order] = new ComfyCloudJobViewModel
                {
                    Id = reader.GetInt64(0),
                    Status = reader.GetString(2),
                    PipelineId = pipelineId,
                    PipelineStageOrder = order
                };
            }

            map[anchorOrder] = new ComfyCloudJobViewModel
            {
                Id = anchorId,
                Status = anchorStatus,
                PipelineId = pipelineId,
                PipelineStageOrder = anchorOrder
            };
            return map;
        }
    }
}
