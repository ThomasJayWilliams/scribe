using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class ComfyCloudService
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };

        private readonly AppSettingsCommands _settingsCommands;
        private readonly AppSettingsQueries _settingsQueries;
        private readonly ComfyCloudClient _client;
        private readonly ComfyCloudOptions _options;
        private readonly ComfyCloudJobCommands _jobCommands;
        private readonly ComfyCloudJobQueries _jobQueries;
        private readonly AssetQueries _assetQueries;
        private readonly WorkflowQueries _workflowQueries;
        private readonly ProjectCommands _projectCommands;
        private readonly PipelineCommands _pipelineCommands;
        private readonly PipelineQueries _pipelineQueries;
        private readonly ExiftoolWrapper _exiftool;
        private readonly SeaweedFSClient _seaweed;
        private readonly ILogger<ComfyCloudService> _logger;

        public ComfyCloudService(
            AppSettingsCommands settingsCommands,
            AppSettingsQueries settingsQueries,
            ComfyCloudClient client,
            ComfyCloudOptions options,
            ComfyCloudJobCommands jobCommands,
            ComfyCloudJobQueries jobQueries,
            AssetQueries assetQueries,
            WorkflowQueries workflowQueries,
            ProjectCommands projectCommands,
            PipelineCommands pipelineCommands,
            PipelineQueries pipelineQueries,
            ExiftoolWrapper exiftool,
            SeaweedFSClient seaweed,
            ILogger<ComfyCloudService> logger)
        {
            _settingsCommands = settingsCommands;
            _settingsQueries = settingsQueries;
            _client = client;
            _options = options;
            _jobCommands = jobCommands;
            _jobQueries = jobQueries;
            _assetQueries = assetQueries;
            _workflowQueries = workflowQueries;
            _projectCommands = projectCommands;
            _pipelineCommands = pipelineCommands;
            _pipelineQueries = pipelineQueries;
            _exiftool = exiftool;
            _seaweed = seaweed;
            _logger = logger;
        }

        public async Task<ComfyCloudSettingsStatus> GetSettingsStatusAsync(CancellationToken cancellationToken)
        {
            var key = await _settingsQueries.GetAsync(AppSetting_ComfyCloudApiKey, cancellationToken);
            var (baseUrl, customBase) = await ResolveBaseUrlAsync(cancellationToken);
            var hasKey = !string.IsNullOrWhiteSpace(key);
            var configured = hasKey || ComfyEndpoint.IsLocalBase(baseUrl);

            return new ComfyCloudSettingsStatus
            {
                Configured = configured,
                MaskedKey = hasKey ? MaskApiKey(key!) : null,
                BaseUrl = baseUrl,
                CustomBaseUrl = customBase
            };
        }

        public async Task<ComfyCloudSettingsStatus> SetSettingsAsync(
            ComfyCloudApiKeyRequest? request,
            CancellationToken cancellationToken)
        {
            var updatedKey = false;
            var updatedBase = false;

            if (request?.BaseUrl is not null)
            {
                var raw = request.BaseUrl.Trim();
                if (string.IsNullOrWhiteSpace(raw))
                {
                    await _settingsCommands.DeleteAsync(AppSetting_ComfyCloudBaseUrl, cancellationToken);
                }
                else
                {
                    var normalized = ComfyEndpoint.NormalizeBaseUrl(
                        raw,
                        FallbackBaseUrl());
                    await _settingsCommands.SetAsync(
                        AppSetting_ComfyCloudBaseUrl,
                        normalized,
                        cancellationToken);
                }

                updatedBase = true;
            }

            if (request?.ApiKey is not null)
            {
                var trimmed = request.ApiKey.Trim();
                if (string.IsNullOrWhiteSpace(trimmed))
                {
                    throw new ServerException(
                        ErrorCode.ComfyCloudApiKeyInvalid,
                        "API key is required.",
                        StatusCodes.Status400BadRequest);
                }

                var (baseUrl, _) = await ResolveBaseUrlAsync(cancellationToken);
                ValidateApiKeyForBase(trimmed, baseUrl);
                await _settingsCommands.SetAsync(AppSetting_ComfyCloudApiKey, trimmed, cancellationToken);
                updatedKey = true;
            }

            if (!updatedKey && !updatedBase)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudApiKeyInvalid,
                    "Provide an API key and/or base URL to save.",
                    StatusCodes.Status400BadRequest);
            }

            return await GetSettingsStatusAsync(cancellationToken);
        }

        public async Task ClearApiKeyAsync(CancellationToken cancellationToken)
        {
            await _settingsCommands.DeleteAsync(AppSetting_ComfyCloudApiKey, cancellationToken);
        }

        public async Task<ComfyCloudConnectionTestResult> TestConnectionAsync(CancellationToken cancellationToken)
        {
            var (baseUrl, apiKey) = await ResolveEndpointAsync(requireReady: true, cancellationToken);
            try
            {
                await _client.TestConnectionAsync(baseUrl, apiKey, cancellationToken);
                double? credits = null;
                var label = ComfyEndpoint.IsCloudBase(baseUrl)
                    ? "Connected to Comfy Cloud."
                    : $"Connected to {baseUrl}.";
                if (ComfyEndpoint.IsCloudBase(baseUrl))
                {
                    try
                    {
                        var balance = await _client.GetCreditsBalanceAsync(
                            baseUrl, apiKey, cancellationToken);
                        if (balance is not null)
                        {
                            credits = balance.CreditsRemaining;
                            label = $"Connected to Comfy Cloud · {FormatCredits(credits.Value)} credits";
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogDebug(ex, "Connection ok but credits balance unavailable.");
                    }
                }

                return new ComfyCloudConnectionTestResult
                {
                    Ok = true,
                    Message = label,
                    BaseUrl = baseUrl,
                    CreditsRemaining = credits
                };
            }
            catch (ServerException ex)
            {
                return new ComfyCloudConnectionTestResult
                {
                    Ok = false,
                    Message = ex.Message,
                    BaseUrl = baseUrl
                };
            }
            catch (HttpRequestException ex)
            {
                return new ComfyCloudConnectionTestResult
                {
                    Ok = false,
                    Message = string.IsNullOrWhiteSpace(ex.Message)
                        ? $"Could not reach {baseUrl}."
                        : $"Could not reach {baseUrl}: {ex.Message}",
                    BaseUrl = baseUrl
                };
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new ComfyCloudConnectionTestResult
                {
                    Ok = false,
                    Message = $"Timed out reaching {baseUrl}.",
                    BaseUrl = baseUrl
                };
            }
        }

        /// <summary>
        /// Current Comfy Cloud credit balance. Local proxy returns <c>Available=false</c>.
        /// </summary>
        public async Task<ComfyCloudCreditsBalance> GetCreditsBalanceAsync(
            CancellationToken cancellationToken)
        {
            var (baseUrl, apiKey) = await ResolveEndpointAsync(requireReady: false, cancellationToken);
            if (!ComfyEndpoint.IsCloudBase(baseUrl))
            {
                return new ComfyCloudCreditsBalance
                {
                    Available = false,
                    Message = "Credits apply to Comfy Cloud only (local proxy has none).",
                    BaseUrl = baseUrl
                };
            }

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return new ComfyCloudCreditsBalance
                {
                    Available = false,
                    Message = "Add a Comfy Cloud API key in Settings first.",
                    BaseUrl = baseUrl
                };
            }

            try
            {
                var balance = await _client.GetCreditsBalanceAsync(baseUrl, apiKey, cancellationToken);
                if (balance is null)
                {
                    return new ComfyCloudCreditsBalance
                    {
                        Available = false,
                        Message = "Comfy Cloud did not return a credit balance.",
                        BaseUrl = baseUrl
                    };
                }

                return new ComfyCloudCreditsBalance
                {
                    Available = true,
                    CreditsRemaining = balance.CreditsRemaining,
                    PrepaidCredits = balance.PrepaidCredits,
                    SubscriptionCredits = balance.SubscriptionCredits,
                    Currency = balance.Currency,
                    BaseUrl = baseUrl
                };
            }
            catch (ServerException ex)
            {
                return new ComfyCloudCreditsBalance
                {
                    Available = false,
                    Message = ex.Message,
                    BaseUrl = baseUrl
                };
            }
            catch (HttpRequestException ex)
            {
                return new ComfyCloudCreditsBalance
                {
                    Available = false,
                    Message = string.IsNullOrWhiteSpace(ex.Message)
                        ? $"Could not reach {baseUrl}."
                        : ex.Message,
                    BaseUrl = baseUrl
                };
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new ComfyCloudCreditsBalance
                {
                    Available = false,
                    Message = $"Timed out reaching {baseUrl}.",
                    BaseUrl = baseUrl
                };
            }
        }

        public async Task<ComfyCloudPromptViewModel> GetPromptAsync(
            long assetId,
            CancellationToken cancellationToken)
        {
            var workflow = await LoadPromptWorkflowAsync(assetId, cancellationToken);
            return new ComfyCloudPromptViewModel
            {
                AssetId = assetId,
                Prompt = workflow
            };
        }

        /// <summary>
        /// Upload one library asset into Comfy Media Assets → Imported
        /// (<c>POST /api/assets</c> + <c>tags=["input"]</c>). Not v2 job assets.
        /// </summary>
        public async Task<ComfyCloudUploadedAssetViewModel> UploadLibraryAssetAsync(
            long assetId,
            ComfyCloudUploadAssetRequest? request,
            CancellationToken cancellationToken)
        {
            var (baseUrl, apiKey) = await ResolveEndpointAsync(requireReady: true, cancellationToken);
            var (defaultName, storageKey, mimeType, _) = await LoadAssetCloudFieldsAsync(
                assetId, cancellationToken);

            var fileName = string.IsNullOrWhiteSpace(request?.FileName)
                ? defaultName
                : Path.GetFileName(request!.FileName.Trim());
            if (string.IsNullOrWhiteSpace(fileName) || fileName is "." or "..")
            {
                fileName = defaultName;
            }

            // Cloud / assets API reject names that start with '.' or exceed ~255–512 bytes.
            if (fileName.StartsWith('.'))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Filename must not start with a dot.",
                    StatusCodes.Status400BadRequest);
            }

            if (Encoding.UTF8.GetByteCount(fileName) > 255)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Filename is too long for Comfy (max 255 bytes).",
                    StatusCodes.Status400BadRequest);
            }

            byte[] bytes;
            try
            {
                bytes = await _seaweed.ReadAsync(storageKey, cancellationToken);
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Could not read this library asset for Comfy upload.",
                    StatusCodes.Status500InternalServerError);
            }

            // Default ON: strip Prompt/Workflow and other embedded metadata before upload
            // (same ExifTool path as Publish). Explicit false keeps original bytes.
            var stripMetadata = request?.StripMetadata != false;
            if (stripMetadata)
            {
                try
                {
                    bytes = await _exiftool.StripAllAsync(bytes, mimeType, cancellationToken);
                }
                catch (InvalidOperationException)
                {
                    throw new ServerException(
                        ErrorCode.ComfyCloudRequestFailed,
                        "Could not strip metadata from this asset before uploading to Comfy.",
                        StatusCodes.Status500InternalServerError);
                }
            }

            // See docs/comfy-imported-upload.md — create-time input only (never POST …/tags).
            var uploaded = await _client.UploadLibraryAssetAsync(
                baseUrl,
                apiKey,
                bytes,
                mimeType,
                fileName,
                cancellationToken);

            if (uploaded.Tags is null ||
                !uploaded.Tags.Any(t => string.Equals(t, "input", StringComparison.OrdinalIgnoreCase)))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy upload finished without an input tag; the asset will not appear under Imported.",
                    StatusCodes.Status502BadGateway);
            }

            _logger.LogInformation(
                "Load to Comfy (Imported): Scribe asset {ScribeAssetId} → Comfy {ComfyAssetId} ({FileName}, stripMetadata={StripMetadata}, createdNew={CreatedNew}, tags=[{Tags}]).",
                assetId,
                uploaded.Id,
                uploaded.Name ?? fileName,
                stripMetadata,
                uploaded.CreatedNew,
                string.Join(',', uploaded.Tags));

            return new ComfyCloudUploadedAssetViewModel
            {
                AssetId = assetId,
                ComfyAssetId = uploaded.Id!,
                Hash = uploaded.ResolvedHash,
                FilePath = string.IsNullOrWhiteSpace(uploaded.Name) ? fileName : uploaded.Name!,
                ContentType = uploaded.MimeType ?? mimeType,
                SizeBytes = uploaded.Size ?? bytes.LongLength,
                CreatedNew = uploaded.CreatedNew,
                Tags = uploaded.Tags
            };
        }

        public async Task<ComfyCloudJobViewModel> StartRunAsync(
            long assetId,
            ComfyCloudStartJobRequest? request,
            CancellationToken cancellationToken)
        {
            var (fileName, _, _, _) = await LoadAssetCloudFieldsAsync(assetId, cancellationToken);
            return await StartRunCoreAsync(
                request,
                loadDefaultPrompt: ct => LoadPromptWorkflowAsync(assetId, ct),
                idempotencyKey: $"scribe-{assetId}-{Guid.NewGuid():N}",
                sourceAssetId: assetId,
                sourceWorkflowId: null,
                pipelineId: null,
                pipelineStageOrder: null,
                pipelinePauseAfterEachStage: null,
                logSuccess: (cloudJobId, localId) => _logger.LogInformation(
                    "Started Comfy Cloud job {CloudJobId} for asset {AssetId} (local {LocalId}, source {FileName}).",
                    cloudJobId,
                    assetId,
                    localId,
                    fileName),
                cancellationToken);
        }

        /// <summary>
        /// Start a Cloud job from a library workflow Prompt. Sets <c>SourceWorkflowId</c>
        /// and leaves <c>SourceAssetId</c> null (Jobs Assets pane is output-only; Compare ON).
        /// </summary>
        public async Task<ComfyCloudJobViewModel> StartRunFromWorkflowAsync(
            long workflowId,
            ComfyCloudStartJobRequest? request,
            CancellationToken cancellationToken)
        {
            return await StartRunCoreAsync(
                request,
                loadDefaultPrompt: ct => LoadWorkflowPromptAsync(workflowId, ct),
                idempotencyKey: $"scribe-wf-{workflowId}-{Guid.NewGuid():N}",
                sourceAssetId: null,
                sourceWorkflowId: workflowId,
                pipelineId: null,
                pipelineStageOrder: null,
                pipelinePauseAfterEachStage: null,
                logSuccess: (cloudJobId, localId) => _logger.LogInformation(
                    "Started Comfy Cloud job {CloudJobId} for workflow {WorkflowId} (local {LocalId}).",
                    cloudJobId,
                    workflowId,
                    localId),
                cancellationToken);
        }

        /// <summary>
        /// Start a pipeline at stage 0. Confirmed schema: chain identity is the stage job
        /// (PipelineId + PipelineStageOrder) — no PipelineRuns table. Client polls the job
        /// and calls Continue with afterJobId (or auto-continues when pause is off).
        /// </summary>
        public async Task<PipelineRunViewModel> StartPipelineRunAsync(
            long pipelineId,
            PipelineStartRunRequest? request,
            CancellationToken cancellationToken)
        {
            var pipeline = await _pipelineQueries.GetByIdAsync(pipelineId, cancellationToken);
            if (pipeline.Stages.Count == 0)
            {
                throw new ServerException(
                    ErrorCode.PipelineStagesInvalid,
                    "Pipeline has no stages.",
                    StatusCodes.Status400BadRequest);
            }

            // Validate pins before starting stage 0.
            var validate = await _pipelineCommands.ValidateAsync(
                pipelineId, stagesOverride: null, cancellationToken);
            if (!validate.Ok)
            {
                throw new ServerException(
                    ErrorCode.PipelineHandoffInvalid,
                    validate.Errors.FirstOrDefault() ?? "Pipeline handoff pins are invalid.",
                    StatusCodes.Status400BadRequest);
            }

            var stage0 = pipeline.Stages[0];
            var startRequest = new ComfyCloudStartJobRequest
            {
                Workflow = request?.Workflow ?? default,
                Inputs = request?.Inputs,
                Tags = request?.Tags,
                IsNsfw = request?.IsNsfw ?? false,
                Comment = request?.Comment,
                ProjectId = request?.ProjectId
            };

            var job = await StartRunCoreAsync(
                startRequest,
                loadDefaultPrompt: ct => LoadWorkflowPromptAsync(stage0.WorkflowId, ct),
                idempotencyKey: $"scribe-pipe-{pipelineId}-0-{Guid.NewGuid():N}",
                sourceAssetId: null,
                sourceWorkflowId: stage0.WorkflowId,
                pipelineId: pipelineId,
                pipelineStageOrder: 0,
                pipelinePauseAfterEachStage: request?.PauseAfterEachStage == true,
                logSuccess: (cloudJobId, localId) => _logger.LogInformation(
                    "Started pipeline {PipelineId} stage 0 as Cloud job {CloudJobId} (local {LocalId}).",
                    pipelineId,
                    cloudJobId,
                    localId),
                cancellationToken);

            try
            {
                await _projectCommands.AutoAttachJobFromPipelineAsync(
                    job.Id, pipelineId, cancellationToken, request?.ProjectId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Pipeline project auto-attach failed for job {JobId} pipeline {PipelineId}.",
                    job.Id,
                    pipelineId);
            }

            return await _pipelineQueries.GetRunFromJobAsync(
                job, cancellationToken, _jobQueries.GetByIdAsync);
        }

        /// <summary>
        /// After a stage succeeds: apply HandoffJson pins and start the next stage job.
        /// Chain key is <paramref name="request"/>.AfterJobId (confirmed: no PipelineRuns).
        /// </summary>
        public async Task<PipelineRunViewModel> ContinuePipelineRunAsync(
            long pipelineId,
            PipelineContinueRunRequest? request,
            CancellationToken cancellationToken)
        {
            if (request is null || request.AfterJobId <= 0)
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "afterJobId is required to continue a pipeline.",
                    StatusCodes.Status400BadRequest);
            }

            var previousJob = await RefreshJobAsync(request.AfterJobId, cancellationToken);
            if (previousJob.PipelineId != pipelineId
                || previousJob.PipelineStageOrder is not >= 0)
            {
                throw new ServerException(
                    ErrorCode.PipelineRunNotActive,
                    "Job is not a stage of this pipeline.",
                    StatusCodes.Status409Conflict);
            }

            if (!string.Equals(previousJob.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
            {
                throw new ServerException(
                    ErrorCode.PipelineRunNotActive,
                    "Continue requires the previous stage job to have succeeded.",
                    StatusCodes.Status409Conflict);
            }

            var pipeline = await _pipelineQueries.GetByIdAsync(pipelineId, cancellationToken);
            var nextOrder = previousJob.PipelineStageOrder.Value + 1;
            if (nextOrder >= pipeline.Stages.Count)
            {
                return await _pipelineQueries.GetRunFromJobAsync(
                    previousJob, cancellationToken, _jobQueries.GetByIdAsync);
            }

            // Idempotent Continue: double-click / retry / raced poll must not spawn a second
            // next-stage job. Scope to this run window (CreatedAt >= prior stage).
            var existingNext = await _jobQueries.FindLatestForPipelineStageAsync(
                pipelineId,
                nextOrder,
                cancellationToken,
                createdAtMin: previousJob.CreatedAt);
            if (existingNext is not null)
            {
                var freshExisting = await RefreshJobAsync(existingNext.Id, cancellationToken);
                return await _pipelineQueries.GetRunFromJobAsync(
                    freshExisting, cancellationToken, _jobQueries.GetByIdAsync);
            }

            var nextStage = pipeline.Stages[nextOrder];
            var (baseUrl, apiKey) = await ResolveEndpointAsync(requireReady: true, cancellationToken);

            // Prefer the Run-wizard edited Prompt for this stage; else the workflow Prompt.
            JsonElement nextPrompt;
            var edited = request.Workflow;
            if (edited.ValueKind is not JsonValueKind.Undefined and not JsonValueKind.Null)
            {
                nextPrompt = edited.Clone();
                ValidateApiPrompt(nextPrompt);
            }
            else
            {
                nextPrompt = await LoadWorkflowPromptAsync(nextStage.WorkflowId, cancellationToken);
            }

            // Library bindings first, then handoff pins overwrite pinned receivers.
            nextPrompt = await ApplyInputBindingsAsync(
                baseUrl, apiKey, nextPrompt, request.Inputs, cancellationToken);
            nextPrompt = await ApplyPipelineHandoffAsync(
                baseUrl,
                apiKey,
                previousJob,
                nextPrompt,
                nextStage.HandoffPins,
                request.OutputId,
                cancellationToken);

            var startRequest = new ComfyCloudStartJobRequest
            {
                Workflow = nextPrompt,
                // Bindings already applied above (before handoffs).
                Inputs = null,
                Tags = request.Tags,
                IsNsfw = request.IsNsfw,
                Comment = request.Comment,
                ProjectId = request.ProjectId
            };

            var job = await StartRunCoreAsync(
                startRequest,
                loadDefaultPrompt: _ => Task.FromResult(nextPrompt),
                idempotencyKey: $"scribe-pipe-{pipelineId}-{nextOrder}-{Guid.NewGuid():N}",
                sourceAssetId: null,
                sourceWorkflowId: nextStage.WorkflowId,
                pipelineId: pipelineId,
                pipelineStageOrder: nextOrder,
                // Copy per-run pause flag from the prior stage job (not a Pipeline column).
                pipelinePauseAfterEachStage: previousJob.PipelinePauseAfterEachStage == true,
                logSuccess: (cloudJobId, localId) => _logger.LogInformation(
                    "Continued pipeline {PipelineId} stage {Stage} as Cloud job {CloudJobId} (local {LocalId}).",
                    pipelineId,
                    nextOrder,
                    cloudJobId,
                    localId),
                cancellationToken);

            try
            {
                await _projectCommands.AutoAttachJobFromPipelineAsync(
                    job.Id, pipelineId, cancellationToken, request.ProjectId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Pipeline project auto-attach failed for continue job {JobId}.",
                    job.Id);
            }

            return await _pipelineQueries.GetRunFromJobAsync(
                job, cancellationToken, _jobQueries.GetByIdAsync);
        }

        /// <summary>
        /// Cancel mid-chain: cancel the Cloud job if still running. Later stages are not started
        /// (client stops calling Continue). Completed stage jobs remain in history.
        /// </summary>
        public async Task<PipelineRunViewModel> CancelPipelineRunAsync(
            long pipelineId,
            PipelineCancelRunRequest? request,
            CancellationToken cancellationToken)
        {
            if (request is null || request.JobId <= 0)
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "jobId is required to cancel a pipeline chain.",
                    StatusCodes.Status400BadRequest);
            }

            var job = await _jobQueries.GetByIdAsync(request.JobId, cancellationToken);
            if (job.PipelineId != pipelineId)
            {
                throw new ServerException(
                    ErrorCode.PipelineRunNotActive,
                    "Job is not a stage of this pipeline.",
                    StatusCodes.Status409Conflict);
            }

            if (!ComfyCloudJobLogic.IsTerminal(job.Status))
            {
                try
                {
                    job = await CancelJobAsync(job.Id, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "Could not cancel Cloud job {JobId} while cancelling pipeline {PipelineId}.",
                        job.Id,
                        pipelineId);
                    throw new ServerException(
                        ErrorCode.PipelineRunCancelled,
                        "Could not cancel the active pipeline stage job.",
                        StatusCodes.Status502BadGateway);
                }
            }

            return await _pipelineQueries.GetRunFromJobAsync(
                job, cancellationToken, _jobQueries.GetByIdAsync);
        }

        public async Task<PipelineRunViewModel> GetPipelineProgressAsync(
            long pipelineId,
            long jobId,
            CancellationToken cancellationToken)
        {
            var job = await RefreshJobAsync(jobId, cancellationToken);
            if (job.PipelineId != pipelineId)
            {
                throw new ServerException(
                    ErrorCode.PipelineRunNotActive,
                    "Job is not a stage of this pipeline.",
                    StatusCodes.Status409Conflict);
            }

            return await _pipelineQueries.GetRunFromJobAsync(
                job, cancellationToken, _jobQueries.GetByIdAsync);
        }

        /// <summary>
        /// Shared Cloud submit → local insert (cancel orphan on insert failure) for asset and workflow Runs.
        /// </summary>
        private async Task<ComfyCloudJobViewModel> StartRunCoreAsync(
            ComfyCloudStartJobRequest? request,
            Func<CancellationToken, Task<JsonElement>> loadDefaultPrompt,
            string idempotencyKey,
            long? sourceAssetId,
            long? sourceWorkflowId,
            long? pipelineId,
            int? pipelineStageOrder,
            bool? pipelinePauseAfterEachStage,
            Action<string?, long> logSuccess,
            CancellationToken cancellationToken)
        {
            var (baseUrl, apiKey) = await ResolveEndpointAsync(requireReady: true, cancellationToken);

            JsonElement workflow;
            var edited = request?.Workflow ?? default;
            if (edited.ValueKind is not JsonValueKind.Undefined and not JsonValueKind.Null)
            {
                workflow = edited.Clone();
                ValidateApiPrompt(workflow);
            }
            else
            {
                workflow = await loadDefaultPrompt(cancellationToken);
            }

            // Upload Scribe library assets → Comfy v2 assets and bind into loader widgets.
            workflow = await ApplyInputBindingsAsync(
                baseUrl, apiKey, workflow, request?.Inputs, cancellationToken);

            var ingestMeta = BuildIngestMeta(request);
            var ingestMetaJson = JsonSerializer.Serialize(ingestMeta, JsonOptions);
            var promptJson = workflow.GetRawText();

            var submitted = await _client.SubmitJobAsync(
                baseUrl, apiKey, workflow, idempotencyKey, cancellationToken);

            long localId;
            try
            {
                localId = await _jobCommands.InsertAsync(
                    submitted.Id!,
                    sourceAssetId,
                    NormalizeStatus(submitted.Status) ?? "queued",
                    ingestMetaJson,
                    promptJson,
                    cancellationToken,
                    sourceWorkflowId: sourceWorkflowId,
                    pipelineId: pipelineId,
                    pipelineStageOrder: pipelineStageOrder,
                    pipelinePauseAfterEachStage: pipelinePauseAfterEachStage);
            }
            catch (Exception ex)
            {
                // Cloud already accepted the job — best-effort cancel so we don't leave an
                // untracked billed run when local persistence fails.
                _logger.LogError(
                    ex,
                    "Local insert failed after Cloud accepted job {CloudJobId}; attempting cancel.",
                    submitted.Id);
                try
                {
                    await _client.CancelJobAsync(
                        baseUrl, apiKey, submitted.Id!, CancellationToken.None);
                }
                catch (Exception cancelEx)
                {
                    _logger.LogWarning(
                        cancelEx,
                        "Could not cancel orphaned Cloud job {CloudJobId} after insert failure.",
                        submitted.Id);
                }

                throw;
            }

            logSuccess(submitted.Id, localId);

            // Auto-attach job to unfinished projects that already contain the source,
            // and pin to explicit unfinished Project Mode when requested (links only).
            try
            {
                await _projectCommands.AutoAttachJobAsync(
                    localId,
                    sourceAssetId,
                    sourceWorkflowId,
                    cancellationToken,
                    request?.ProjectId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Project auto-attach failed for job {LocalId} (source asset {AssetId}, workflow {WorkflowId}, project {ProjectId}).",
                    localId,
                    sourceAssetId,
                    sourceWorkflowId,
                    request?.ProjectId);
            }

            return await _jobQueries.GetByIdAsync(localId, cancellationToken);
        }

        /// <summary>
        /// Apply stage HandoffJson pins: download previous job output, upload to Comfy,
        /// bind as core/ASSET on each to.nodeId (slot → input widget name).
        /// </summary>
        private async Task<JsonElement> ApplyPipelineHandoffAsync(
            string baseUrl,
            string? apiKey,
            ComfyCloudJobViewModel previousJob,
            JsonElement nextPrompt,
            IReadOnlyList<PipelineHandoffPin> pins,
            string? preferredOutputId,
            CancellationToken cancellationToken)
        {
            if (pins.Count == 0)
            {
                throw new ServerException(
                    ErrorCode.PipelineHandoffInvalid,
                    "Next stage has no handoff pins.",
                    StatusCodes.Status400BadRequest);
            }

            var outputs = previousJob.Outputs ?? [];
            if (outputs.Count == 0)
            {
                throw new ServerException(
                    ErrorCode.PipelineHandoffInvalid,
                    "Previous stage job has no outputs to hand off.",
                    StatusCodes.Status409Conflict);
            }

            var output = !string.IsNullOrWhiteSpace(preferredOutputId)
                ? outputs.FirstOrDefault(o =>
                    string.Equals(o.Id, preferredOutputId, StringComparison.OrdinalIgnoreCase))
                : outputs[0];
            if (output is null || string.IsNullOrWhiteSpace(output.Id))
            {
                throw new ServerException(
                    ErrorCode.PipelineHandoffInvalid,
                    "Requested previous-stage output was not found.",
                    StatusCodes.Status404NotFound);
            }

            var (bytes, contentType, fileName) = await GetOutputContentAsync(
                previousJob.Id, output.Id, cancellationToken);

            var comfyAsset = await _client.UploadAssetAsync(
                baseUrl, apiKey, bytes, contentType, fileName, cancellationToken);

            var info = new JsonObject
            {
                ["id"] = comfyAsset.Id
            };
            if (!string.IsNullOrWhiteSpace(comfyAsset.Hash))
            {
                info["hash"] = comfyAsset.Hash;
            }

            info["file_path"] = string.IsNullOrWhiteSpace(comfyAsset.FilePath)
                ? fileName
                : comfyAsset.FilePath;

            var assetRef = new JsonObject
            {
                ["__type"] = "core/ASSET",
                ["info"] = info
            };

            JsonObject root;
            try
            {
                root = JsonNode.Parse(nextPrompt.GetRawText()) as JsonObject
                    ?? throw new JsonException("Prompt root is not an object.");
            }
            catch (JsonException)
            {
                throw new ServerException(
                    ErrorCode.PipelineHandoffInvalid,
                    "Next stage Prompt is not valid JSON.",
                    StatusCodes.Status400BadRequest);
            }

            // Multi-output index naming deferred — v1 reuses the same primary output for all pins.
            foreach (var pin in pins)
            {
                if (root[pin.To.NodeId] is not JsonObject node)
                {
                    throw new ServerException(
                        ErrorCode.PipelineHandoffInvalid,
                        $"Next stage Prompt has no node '{pin.To.NodeId}'.",
                        StatusCodes.Status400BadRequest);
                }

                if (node["inputs"] is not JsonObject inputs)
                {
                    throw new ServerException(
                        ErrorCode.PipelineHandoffInvalid,
                        $"Node '{pin.To.NodeId}' has no inputs object.",
                        StatusCodes.Status400BadRequest);
                }

                using var nodeDoc = JsonDocument.Parse(node.ToJsonString());
                var inputName = PipelineHandoff.ResolveInputName(nodeDoc.RootElement, pin.To.Slot);
                inputs[inputName] = assetRef.DeepClone();
            }

            return JsonSerializer.SerializeToElement(root);
        }

        public async Task<WorkflowPromptViewModel> GetWorkflowPromptAsync(
            long workflowId,
            CancellationToken cancellationToken)
        {
            return await _workflowQueries.GetPromptAsync(workflowId, cancellationToken);
        }

        public async Task<IReadOnlyList<ComfyCloudJobViewModel>> ListRecentJobsAsync(
            int? limit,
            CancellationToken cancellationToken,
            long? projectId = null)
        {
            var take = limit ?? 50;
            var jobs = await _jobQueries.ListRecentAsync(take, cancellationToken, projectId);
            return await EnrichJobCreditsAsync(jobs, take, cancellationToken);
        }

        /// <summary>
        /// Latest stored Cloud job linked to a library asset (source or ingested output).
        /// </summary>
        public async Task<ComfyCloudJobViewModel?> FindJobForAssetAsync(
            long assetId,
            CancellationToken cancellationToken)
        {
            if (assetId <= 0)
            {
                return null;
            }

            return await _jobQueries.FindLatestForAssetAsync(assetId, cancellationToken);
        }

        public async Task<ComfyCloudJobViewModel> MarkJobIngestedAsync(
            long localJobId,
            ComfyCloudJobIngestedRequest? request,
            CancellationToken cancellationToken)
        {
            var assetIds = (request?.AssetIds ?? [])
                .Where(id => id > 0)
                .Distinct()
                .ToArray();
            if (assetIds.Length == 0)
            {
                throw new ServerException(
                    ErrorCode.IdIsInvalid,
                    "At least one library asset id is required.",
                    StatusCodes.Status400BadRequest);
            }

            // Ensure the job exists before writing.
            _ = await _jobQueries.GetByIdAsync(localJobId, cancellationToken);
            await _jobCommands.MarkIngestedAsync(localJobId, assetIds, cancellationToken);

            // Attach saved outputs as Role=Output on unfinished projects that own this job,
            // and pin to explicit unfinished Project Mode when requested (links only).
            try
            {
                await _projectCommands.AutoAttachOutputAssetsAsync(
                    localJobId,
                    assetIds,
                    cancellationToken,
                    request?.ProjectId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Project output auto-attach failed for job {LocalId} (project {ProjectId}).",
                    localJobId,
                    request?.ProjectId);
            }

            return await _jobQueries.GetByIdAsync(localJobId, cancellationToken);
        }

        public async Task<ComfyCloudPromptViewModel> GetJobPromptAsync(
            long localJobId,
            CancellationToken cancellationToken)
        {
            var (cloudJobId, sourceAssetId, promptJson) = await _jobCommands.GetPromptLookupAsync(
                localJobId, cancellationToken);

            JsonElement prompt;
            if (!string.IsNullOrWhiteSpace(promptJson))
            {
                try
                {
                    using var document = JsonDocument.Parse(promptJson);
                    prompt = document.RootElement.Clone();
                }
                catch (JsonException)
                {
                    throw new ServerException(
                        ErrorCode.ComfyCloudJobFailed,
                        "Stored Prompt for this job is invalid.",
                        StatusCodes.Status500InternalServerError);
                }
            }
            else
            {
                // Old rows / missing PromptJson: recover API graph from Cloud (no DB drop).
                prompt = await RecoverJobPromptFromCloudAsync(
                    cloudJobId, cancellationToken);
                try
                {
                    await _jobCommands.SetPromptJsonAsync(
                        localJobId, prompt.GetRawText(), cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(
                        ex,
                        "Could not backfill PromptJson for local job {LocalJobId}.",
                        localJobId);
                }
            }

            ValidateApiPrompt(prompt);

            return new ComfyCloudPromptViewModel
            {
                AssetId = sourceAssetId ?? 0,
                Prompt = prompt
            };
        }

        private async Task<JsonElement> RecoverJobPromptFromCloudAsync(
            string cloudJobId,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(cloudJobId))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudJobFailed,
                    "This job has no stored Prompt for Rerun.",
                    StatusCodes.Status404NotFound);
            }

            try
            {
                var (baseUrl, apiKey) = await ResolveEndpointAsync(
                    requireReady: true, cancellationToken);
                var recovered = await _client.GetJobWorkflowAsync(
                    baseUrl, apiKey, cloudJobId, cancellationToken);
                var format = recovered.Format?.Trim().ToLowerInvariant();
                if (recovered.Workflow.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
                {
                    throw new ServerException(
                        ErrorCode.ComfyCloudJobFailed,
                        "This job has no stored Prompt for Rerun.",
                        StatusCodes.Status404NotFound);
                }

                // format: api (typical for v2 API submits) → Prompt graph.
                // format: save is UI Workflow and cannot seed Rerun/Compare as Prompt.
                if (string.Equals(format, "save", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ServerException(
                        ErrorCode.ComfyCloudJobFailed,
                        "Cloud returned UI Workflow format; API Prompt is unavailable for this job.",
                        StatusCodes.Status404NotFound);
                }

                return recovered.Workflow.Clone();
            }
            catch (ServerException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Could not recover Prompt from Cloud for job {CloudJobId}.",
                    cloudJobId);
                throw new ServerException(
                    ErrorCode.ComfyCloudJobFailed,
                    "This job has no stored Prompt for Rerun.",
                    StatusCodes.Status404NotFound);
            }
        }

        public async Task<ComfyCloudJobViewModel> RefreshJobAsync(
            long localJobId,
            CancellationToken cancellationToken)
        {
            var local = await _jobQueries.GetByIdAsync(localJobId, cancellationToken);
            var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var needsOutputRecovery = ComfyCloudJobLogic.NeedsEmptyOutputsRecovery(
                local.Status,
                local.Outputs,
                local.UpdatedAt,
                nowMs);

            if (IsTerminal(local.Status) && !needsOutputRecovery)
            {
                if (local.CreditsUsed is null
                    && string.Equals(local.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
                {
                    await TryAttachJobCreditsAsync(local, cancellationToken);
                    return await _jobQueries.GetByIdAsync(localJobId, cancellationToken);
                }

                return local;
            }

            var (baseUrl, apiKey) = await ResolveEndpointAsync(requireReady: true, cancellationToken);
            var remote = await _client.GetJobAsync(baseUrl, apiKey, local.CloudJobId, cancellationToken);
            return await PersistRemoteJobAsync(local, remote, cancellationToken);
        }

        /// <summary>
        /// Proxy Comfy <c>POST /api/v2/jobs/{id}/cancel</c> and persist the returned status.
        /// Already-terminal local jobs are a no-op.
        /// </summary>
        public async Task<ComfyCloudJobViewModel> CancelJobAsync(
            long localJobId,
            CancellationToken cancellationToken)
        {
            var local = await _jobQueries.GetByIdAsync(localJobId, cancellationToken);

            if (IsTerminal(local.Status))
            {
                return local;
            }

            var (baseUrl, apiKey) = await ResolveEndpointAsync(requireReady: true, cancellationToken);
            var remote = await _client.CancelJobAsync(
                baseUrl, apiKey, local.CloudJobId, cancellationToken);
            return await PersistRemoteJobAsync(local, remote, cancellationToken);
        }

        private async Task<ComfyCloudJobViewModel> PersistRemoteJobAsync(
            ComfyCloudJobViewModel local,
            ComfyCloudJobDto remote,
            CancellationToken cancellationToken)
        {
            var status = NormalizeStatus(remote.Status) ?? local.Status;
            var progress = remote.Progress?.Value;
            var progressMessage = BuildProgressMessage(remote);

            if (string.Equals(status, "succeeded", StringComparison.OrdinalIgnoreCase))
            {
                var outputs = MapOutputs(remote);
                var outputsJson = JsonSerializer.Serialize(outputs, JsonOptions);
                var creditsUsed = local.CreditsUsed
                    ?? await TryLookupJobCreditsAsync(local.CloudJobId, cancellationToken);

                await _jobCommands.UpdateStatusAsync(
                    local.Id,
                    "succeeded",
                    progress ?? 1,
                    progressMessage ?? "Ready for preview.",
                    errorMessage: null,
                    ingestedAssetIds: null,
                    cancellationToken,
                    outputsJson,
                    creditsUsed);

                return AttachLiveProgress(
                    await _jobQueries.GetByIdAsync(local.Id, cancellationToken),
                    remote.Progress);
            }

            if (IsFailed(status))
            {
                var error = remote.Error?.Message
                    ?? $"Comfy Cloud job {status}.";
                await _jobCommands.UpdateStatusAsync(
                    local.Id,
                    status,
                    progress,
                    progressMessage,
                    error,
                    ingestedAssetIds: null,
                    cancellationToken);

                return AttachLiveProgress(
                    await _jobQueries.GetByIdAsync(local.Id, cancellationToken),
                    remote.Progress);
            }

            await _jobCommands.UpdateStatusAsync(
                local.Id,
                status,
                progress,
                progressMessage,
                errorMessage: null,
                ingestedAssetIds: null,
                cancellationToken);

            return AttachLiveProgress(
                await _jobQueries.GetByIdAsync(local.Id, cancellationToken),
                remote.Progress);
        }

        /// <summary>
        /// Attach Cloud live progress detail (step/steps/nodes) onto the persisted job VM.
        /// These fields are not stored in SQLite — only overall <c>Progress</c>/<c>ProgressMessage</c> are.
        /// </summary>
        private static ComfyCloudJobViewModel AttachLiveProgress(
            ComfyCloudJobViewModel job,
            ComfyCloudProgressDto? progress)
        {
            if (progress is null)
            {
                return job;
            }

            return job with
            {
                ProgressStep = progress.Step,
                ProgressSteps = progress.Steps,
                ProgressNodesDone = progress.NodesDone,
                ProgressNodesTotal = progress.NodesTotal,
                ProgressCurrentNode = progress.CurrentNode,
                ProgressCurrentNodeClass = progress.CurrentNodeClass
            };
        }

        /// <summary>
        /// Proxy-download one Cloud job output for Preview (does not save to the library).
        /// Cloud's content endpoint has no metadata query params, and v2 API jobs ignore
        /// <c>extra_pnginfo</c>, so outputs often lack embedded Prompt/Workflow. When tags
        /// are missing we recover from <c>GET /api/v2/jobs/{id}/workflow</c> and/or the
        /// source asset, then Exif-write them before returning bytes.
        /// </summary>
        public async Task<(byte[] Bytes, string ContentType, string FileName)> GetOutputContentAsync(
            long localJobId,
            string outputId,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(outputId))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudJobFailed,
                    "Output id is required.",
                    StatusCodes.Status400BadRequest);
            }

            var (cloudJobId, sourceAssetId, outputsJson) = await _jobCommands.GetOutputLookupAsync(
                localJobId, cancellationToken);

            string? preferredUrl = null;
            string? name = null;
            string? contentType = null;
            if (!string.IsNullOrWhiteSpace(outputsJson))
            {
                if (!ComfyCloudJobLogic.TryFindStoredOutput(
                        outputsJson, outputId, JsonOptions, out var match)
                    || match is null)
                {
                    throw new ServerException(
                        ErrorCode.ComfyCloudJobFailed,
                        "That output is not part of this job.",
                        StatusCodes.Status404NotFound);
                }

                preferredUrl = match.Url;
                name = match.Name;
                contentType = match.ContentType;
            }

            var (baseUrl, apiKey) = await ResolveEndpointAsync(requireReady: true, cancellationToken);
            var (bytes, mime) = await _client.DownloadAssetContentAsync(
                baseUrl, apiKey, outputId, preferredUrl, cancellationToken);

            var resolvedType = string.IsNullOrWhiteSpace(mime) ? contentType : mime;
            if (string.IsNullOrWhiteSpace(resolvedType))
            {
                resolvedType = "application/octet-stream";
            }

            var fileName = string.IsNullOrWhiteSpace(name)
                ? $"cloud-{outputId}{ExiftoolWrapper.ExtensionFor(resolvedType)}"
                : Path.GetFileName(name);

            bytes = await EnsureComfyTagsOnCloudOutputAsync(
                baseUrl,
                apiKey,
                cloudJobId,
                sourceAssetId,
                bytes,
                resolvedType,
                cancellationToken);

            return (bytes, resolvedType, fileName);
        }

        /// <summary>
        /// Fill missing Prompt / Workflow tags on Cloud output bytes before Preview.
        /// </summary>
        private async Task<byte[]> EnsureComfyTagsOnCloudOutputAsync(
            string baseUrl,
            string? apiKey,
            string cloudJobId,
            long? sourceAssetId,
            byte[] bytes,
            string contentType,
            CancellationToken cancellationToken)
        {
            bool hasPrompt;
            bool hasWorkflow;
            try
            {
                (hasPrompt, hasWorkflow) = await _exiftool.ProbeComfyTagsAsync(bytes, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not probe Comfy tags on Cloud output; returning raw bytes.");
                return bytes;
            }

            if (hasPrompt && hasWorkflow)
            {
                return bytes;
            }

            string? promptJson = null;
            string? workflowJson = null;

            if (!hasPrompt || !hasWorkflow)
            {
                try
                {
                    var recovered = await _client.GetJobWorkflowAsync(
                        baseUrl, apiKey, cloudJobId, cancellationToken);
                    var format = recovered.Format?.Trim().ToLowerInvariant();
                    var raw = recovered.Workflow.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
                        ? null
                        : recovered.Workflow.GetRawText();

                    if (!string.IsNullOrWhiteSpace(raw))
                    {
                        if (string.Equals(format, "save", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!hasWorkflow)
                            {
                                workflowJson = raw;
                            }
                        }
                        else
                        {
                            // format: api (typical for v2 API submits) → Prompt tag.
                            if (!hasPrompt)
                            {
                                promptJson = raw;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "Could not recover workflow for Cloud job {CloudJobId}.",
                        cloudJobId);
                }
            }

            if (!hasWorkflow && string.IsNullOrWhiteSpace(workflowJson) && sourceAssetId is > 0)
            {
                try
                {
                    var (_, storageKey, _, _) = await LoadAssetCloudFieldsAsync(
                        sourceAssetId.Value, cancellationToken);
                    var sourceBytes = await _seaweed.ReadAsync(storageKey, cancellationToken);
                    workflowJson = await _exiftool.ReadWorkflowAsync(sourceBytes, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(
                        ex,
                        "No source Workflow to copy onto Cloud output for asset {AssetId}.",
                        sourceAssetId);
                }
            }

            if (string.IsNullOrWhiteSpace(promptJson) && string.IsNullOrWhiteSpace(workflowJson))
            {
                return bytes;
            }

            try
            {
                return await _exiftool.WriteComfyTagsAsync(
                    bytes,
                    contentType,
                    hasPrompt ? null : promptJson,
                    hasWorkflow ? null : workflowJson,
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "ExifTool could not embed Comfy tags on Cloud output; returning raw bytes.");
                return bytes;
            }
        }

        private async Task<JsonElement> LoadPromptWorkflowAsync(
            long assetId,
            CancellationToken cancellationToken)
        {
            var (fileName, storageKey, _, hasPrompt) = await LoadAssetCloudFieldsAsync(
                assetId, cancellationToken);

            if (!hasPrompt)
            {
                throw new ServerException(
                    ErrorCode.AssetHasNoPrompt,
                    "This asset has no Prompt metadata for Cloud run.",
                    StatusCodes.Status404NotFound);
            }

            byte[] content;
            try
            {
                content = await _seaweed.ReadAsync(storageKey, cancellationToken);
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException)
            {
                throw new ServerException(
                    ErrorCode.AssetPromptFailed,
                    "The Prompt could not be read from this asset.",
                    StatusCodes.Status500InternalServerError);
            }

            string? promptJson;
            try
            {
                promptJson = await _exiftool.ReadPromptAsync(content, cancellationToken);
            }
            catch (InvalidOperationException)
            {
                throw new ServerException(
                    ErrorCode.AssetPromptFailed,
                    "The Prompt could not be read from this asset.",
                    StatusCodes.Status500InternalServerError);
            }

            if (string.IsNullOrWhiteSpace(promptJson))
            {
                throw new ServerException(
                    ErrorCode.AssetHasNoPrompt,
                    "This asset has no Prompt metadata for Cloud run.",
                    StatusCodes.Status404NotFound);
            }

            JsonElement workflow;
            try
            {
                using var doc = JsonDocument.Parse(promptJson);
                workflow = doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                throw new ServerException(
                    ErrorCode.AssetPromptFailed,
                    "The Prompt metadata is not valid JSON.",
                    StatusCodes.Status400BadRequest);
            }

            ValidateApiPrompt(workflow);
            _ = fileName;
            return workflow;
        }

        private async Task<JsonElement> LoadWorkflowPromptAsync(
            long workflowId,
            CancellationToken cancellationToken)
        {
            var promptJson = await _workflowQueries.GetPromptJsonAsync(workflowId, cancellationToken);

            JsonElement workflow;
            try
            {
                using var doc = JsonDocument.Parse(promptJson);
                workflow = doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                throw new ServerException(
                    ErrorCode.WorkflowJsonInvalid,
                    "The workflow Prompt is not valid JSON.",
                    StatusCodes.Status400BadRequest);
            }

            ValidateApiPrompt(workflow);
            return workflow;
        }

        private static void ValidateApiPrompt(JsonElement workflow)
        {
            if (workflow.ValueKind != JsonValueKind.Object)
            {
                throw new ServerException(
                    ErrorCode.AssetPromptFailed,
                    "The Prompt metadata is not an API-format workflow object.",
                    StatusCodes.Status400BadRequest);
            }

            if (workflow.TryGetProperty("nodes", out _) && workflow.TryGetProperty("links", out _))
            {
                throw new ServerException(
                    ErrorCode.AssetPromptFailed,
                    "This Prompt looks like UI workflow format. Cloud run needs the API-format Prompt.",
                    StatusCodes.Status400BadRequest);
            }
        }

        private static ComfyCloudIngestMeta BuildIngestMeta(ComfyCloudStartJobRequest? request)
        {
            var tags = (request?.Tags ?? [])
                .Select(t => (t ?? string.Empty).Trim())
                .Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var comment = string.IsNullOrWhiteSpace(request?.Comment)
                ? null
                : request!.Comment.Trim();

            return new ComfyCloudIngestMeta
            {
                Tags = tags,
                IsNsfw = request?.IsNsfw ?? false,
                Comment = comment
            };
        }

        /// <summary>
        /// Backfill <see cref="ComfyCloudJobViewModel.CreditsUsed"/> from billing events.
        /// Retries on each Jobs list because events often lag job success; stays null when
        /// Cloud only reported <c>gpu_seconds</c> for the job (no credit amount).
        /// </summary>
        private async Task<IReadOnlyList<ComfyCloudJobViewModel>> EnrichJobCreditsAsync(
            IReadOnlyList<ComfyCloudJobViewModel> jobs,
            int limit,
            CancellationToken cancellationToken)
        {
            var needing = jobs
                .Where(j => j.CreditsUsed is null
                    && string.Equals(j.Status, "succeeded", StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(j.CloudJobId))
                .ToList();
            if (needing.Count == 0)
            {
                return jobs;
            }

            string baseUrl;
            string? apiKey;
            try
            {
                (baseUrl, apiKey) = await ResolveEndpointAsync(requireReady: false, cancellationToken);
            }
            catch (ServerException)
            {
                return jobs;
            }

            if (!ComfyEndpoint.IsCloudBase(baseUrl) || string.IsNullOrWhiteSpace(apiKey))
            {
                return jobs;
            }

            var map = await _client.TryGetJobCreditsMapAsync(baseUrl, apiKey, cancellationToken);
            if (map.Count == 0)
            {
                return jobs;
            }

            var changed = false;
            foreach (var job in needing)
            {
                if (!map.TryGetValue(job.CloudJobId, out var credits))
                {
                    continue;
                }

                await _jobCommands.SetCreditsUsedAsync(job.Id, credits, cancellationToken);
                changed = true;
            }

            return changed
                ? await _jobQueries.ListRecentAsync(limit, cancellationToken)
                : jobs;
        }

        private async Task TryAttachJobCreditsAsync(
            ComfyCloudJobViewModel local,
            CancellationToken cancellationToken)
        {
            var credits = await TryLookupJobCreditsAsync(local.CloudJobId, cancellationToken);
            if (credits is null)
            {
                return;
            }

            await _jobCommands.SetCreditsUsedAsync(local.Id, credits.Value, cancellationToken);
        }

        private async Task<double?> TryLookupJobCreditsAsync(
            string cloudJobId,
            CancellationToken cancellationToken)
        {
            try
            {
                var (baseUrl, apiKey) = await ResolveEndpointAsync(requireReady: false, cancellationToken);
                return await _client.TryGetJobCreditsUsedAsync(
                    baseUrl, apiKey, cloudJobId, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Credits lookup skipped for job {CloudJobId}.", cloudJobId);
                return null;
            }
        }

        private static string FormatCredits(double credits)
            => credits.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        private static List<ComfyCloudOutputViewModel> MapOutputs(ComfyCloudJobDto remote)
        {
            return (remote.Outputs ?? [])
                .Where(o => !string.IsNullOrWhiteSpace(o.Id))
                .Where(o => ComfyCloudJobLogic.IsIngestibleOutput(o.Type, o.ContentType))
                .Select(o => new ComfyCloudOutputViewModel
                {
                    Id = o.Id!,
                    Name = o.Name,
                    Type = o.Type,
                    ContentType = o.ContentType,
                    SizeBytes = o.SizeBytes,
                    Url = o.Url
                })
                .ToList();
        }

        /// <summary>
        /// Upload each Scribe library binding to Comfy and replace the Prompt
        /// filename widget with <c>core/ASSET</c> (LoadImage.image, etc.).
        /// Duplicate Scribe asset ids upload once and reuse the Comfy record.
        /// </summary>
        private async Task<JsonElement> ApplyInputBindingsAsync(
            string baseUrl,
            string? apiKey,
            JsonElement workflow,
            IReadOnlyList<ComfyCloudJobInputBinding>? bindings,
            CancellationToken cancellationToken)
        {
            var list = (bindings ?? [])
                .Where(b => b is not null)
                .Where(b => !string.IsNullOrWhiteSpace(b.NodeId))
                .Where(b => !string.IsNullOrWhiteSpace(b.Input))
                .Where(b => b.AssetId > 0)
                .ToList();

            if (list.Count == 0)
            {
                return workflow;
            }

            JsonObject root;
            try
            {
                root = JsonNode.Parse(workflow.GetRawText()) as JsonObject
                    ?? throw new JsonException("Prompt root is not an object.");
            }
            catch (JsonException)
            {
                throw new ServerException(
                    ErrorCode.AssetPromptFailed,
                    "The Prompt metadata is not valid JSON.",
                    StatusCodes.Status400BadRequest);
            }

            // Scribe asset id → uploaded Comfy core/ASSET node (dedupe uploads).
            var uploaded = new Dictionary<long, JsonObject>();

            foreach (var binding in list)
            {
                var nodeId = binding.NodeId.Trim();
                var inputName = binding.Input.Trim();

                if (root[nodeId] is not JsonObject node)
                {
                    throw new ServerException(
                        ErrorCode.ComfyCloudRequestFailed,
                        $"Prompt has no node '{nodeId}' for input binding.",
                        StatusCodes.Status400BadRequest);
                }

                if (node["inputs"] is not JsonObject inputs)
                {
                    throw new ServerException(
                        ErrorCode.ComfyCloudRequestFailed,
                        $"Node '{nodeId}' has no inputs object for binding '{inputName}'.",
                        StatusCodes.Status400BadRequest);
                }

                if (!uploaded.TryGetValue(binding.AssetId, out var assetRef))
                {
                    assetRef = await UploadScribeAssetAsComfyAsync(
                        baseUrl, apiKey, binding.AssetId, cancellationToken);
                    uploaded[binding.AssetId] = assetRef;
                }

                // Clone per binding so JsonNode parentage stays unique.
                inputs[inputName] = assetRef.DeepClone();
            }

            return JsonSerializer.SerializeToElement(root);
        }

        private async Task<JsonObject> UploadScribeAssetAsComfyAsync(
            string baseUrl,
            string? apiKey,
            long scribeAssetId,
            CancellationToken cancellationToken)
        {
            var (fileName, storageKey, mimeType, _) = await LoadAssetCloudFieldsAsync(
                scribeAssetId, cancellationToken);

            byte[] bytes;
            try
            {
                bytes = await _seaweed.ReadAsync(storageKey, cancellationToken);
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    $"Could not read library asset {scribeAssetId} for Comfy upload.",
                    StatusCodes.Status500InternalServerError);
            }

            var comfyAsset = await _client.UploadAssetAsync(
                baseUrl,
                apiKey,
                bytes,
                mimeType,
                fileName,
                cancellationToken);

            _logger.LogInformation(
                "Uploaded Scribe asset {ScribeAssetId} to Comfy asset {ComfyAssetId} ({FileName}).",
                scribeAssetId,
                comfyAsset.Id,
                fileName);

            var info = new JsonObject
            {
                ["id"] = comfyAsset.Id
            };
            if (!string.IsNullOrWhiteSpace(comfyAsset.Hash))
            {
                info["hash"] = comfyAsset.Hash;
            }

            info["file_path"] = string.IsNullOrWhiteSpace(comfyAsset.FilePath)
                ? fileName
                : comfyAsset.FilePath;

            return new JsonObject
            {
                ["__type"] = "core/ASSET",
                ["info"] = info
            };
        }

        private Task<(string FileName, string StorageKey, string MimeType, bool HasPrompt)> LoadAssetCloudFieldsAsync(
            long assetId,
            CancellationToken cancellationToken)
            => _assetQueries.GetCloudFieldsAsync(assetId, cancellationToken);

        private string FallbackBaseUrl()
            => string.IsNullOrWhiteSpace(_options.BaseUrl)
                ? ComfyCloudOptions.DefaultBaseUrl
                : _options.BaseUrl.Trim().TrimEnd('/');

        private async Task<(string BaseUrl, bool Custom)> ResolveBaseUrlAsync(
            CancellationToken cancellationToken)
        {
            var stored = await _settingsQueries.GetAsync(AppSetting_ComfyCloudBaseUrl, cancellationToken);
            if (string.IsNullOrWhiteSpace(stored))
            {
                return (FallbackBaseUrl(), false);
            }

            return (stored.Trim().TrimEnd('/'), true);
        }

        private async Task<(string BaseUrl, string? ApiKey)> ResolveEndpointAsync(
            bool requireReady,
            CancellationToken cancellationToken)
        {
            var (baseUrl, _) = await ResolveBaseUrlAsync(cancellationToken);
            var key = await _settingsQueries.GetAsync(AppSetting_ComfyCloudApiKey, cancellationToken);
            key = string.IsNullOrWhiteSpace(key) ? null : key.Trim();

            if (requireReady && ComfyEndpoint.RequiresApiKey(baseUrl) && key is null)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudApiKeyMissing,
                    "Add a Comfy Cloud API key in Settings first.",
                    StatusCodes.Status400BadRequest);
            }

            return (baseUrl, key);
        }

        private static void ValidateApiKeyForBase(string apiKey, string baseUrl)
        {
            if (ComfyEndpoint.IsLocalBase(baseUrl))
            {
                // Local comfy-api-proxy --token may be any static bearer string.
                if (apiKey.Length < 4)
                {
                    throw new ServerException(
                        ErrorCode.ComfyCloudApiKeyInvalid,
                        "API token is too short.",
                        StatusCodes.Status400BadRequest);
                }

                return;
            }

            if (!apiKey.StartsWith("comfyui-", StringComparison.OrdinalIgnoreCase) ||
                apiKey.Length < 16)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudApiKeyInvalid,
                    "API key must look like comfyui-…",
                    StatusCodes.Status400BadRequest);
            }
        }

        private static string? NormalizeStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
            {
                return null;
            }

            return status.Trim().ToLowerInvariant() switch
            {
                "cancelled" => "canceled",
                var s => s
            };
        }

        private static bool IsTerminal(string? status)
            => ComfyCloudJobLogic.IsTerminal(status);

        private static bool IsFailed(string? status)
        {
            return status is "failed" or "canceled" or "expired" or "error";
        }

        private static string? BuildProgressMessage(ComfyCloudJobDto job)
        {
            if (!string.IsNullOrWhiteSpace(job.Progress?.Message))
            {
                return job.Progress.Message;
            }

            var nodeClass = job.Progress?.CurrentNodeClass;
            if (job.Progress?.Step is int step
                && job.Progress.Steps is int steps
                && steps > 0)
            {
                return string.IsNullOrWhiteSpace(nodeClass)
                    ? $"{step}/{steps}"
                    : $"{nodeClass} {step}/{steps}";
            }

            if (job.Progress?.NodesDone is int done && job.Progress.NodesTotal is int total && total > 0)
            {
                return $"Nodes {done}/{total}";
            }

            if (!string.IsNullOrWhiteSpace(nodeClass))
            {
                return nodeClass;
            }

            return job.Status;
        }

        internal static string MaskApiKey(string key)
        {
            var trimmed = key.Trim();
            if (trimmed.Length <= 8)
            {
                return "****";
            }

            if (trimmed.Length <= 12)
            {
                return trimmed[..4] + "…";
            }

            return trimmed[..8] + "…" + trimmed[^4..];
        }
    }
}
