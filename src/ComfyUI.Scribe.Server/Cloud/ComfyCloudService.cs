using System.Text.Json;
using static ComfyUI.Scribe.Server.DataConstants;

namespace ComfyUI.Scribe.Server
{
    public sealed class ComfyCloudService
    {
        private static readonly HashSet<string> TerminalStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "succeeded", "failed", "canceled", "cancelled", "expired"
        };

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };

        private readonly AppSettingsCommands _settingsCommands;
        private readonly AppSettingsQueries _settingsQueries;
        private readonly ComfyCloudClient _client;
        private readonly ComfyCloudJobCommands _jobCommands;
        private readonly ComfyCloudJobQueries _jobQueries;
        private readonly AssetQueries _assetQueries;
        private readonly ExiftoolWrapper _exiftool;
        private readonly SeaweedFSClient _seaweed;
        private readonly ILogger<ComfyCloudService> _logger;

        public ComfyCloudService(
            AppSettingsCommands settingsCommands,
            AppSettingsQueries settingsQueries,
            ComfyCloudClient client,
            ComfyCloudJobCommands jobCommands,
            ComfyCloudJobQueries jobQueries,
            AssetQueries assetQueries,
            ExiftoolWrapper exiftool,
            SeaweedFSClient seaweed,
            ILogger<ComfyCloudService> logger)
        {
            _settingsCommands = settingsCommands;
            _settingsQueries = settingsQueries;
            _client = client;
            _jobCommands = jobCommands;
            _jobQueries = jobQueries;
            _assetQueries = assetQueries;
            _exiftool = exiftool;
            _seaweed = seaweed;
            _logger = logger;
        }

        public async Task<ComfyCloudSettingsStatus> GetSettingsStatusAsync(CancellationToken cancellationToken)
        {
            var key = await _settingsQueries.GetAsync(AppSetting_ComfyCloudApiKey, cancellationToken);
            if (string.IsNullOrWhiteSpace(key))
            {
                return new ComfyCloudSettingsStatus { Configured = false };
            }

            return new ComfyCloudSettingsStatus
            {
                Configured = true,
                MaskedKey = MaskApiKey(key)
            };
        }

        public async Task<ComfyCloudSettingsStatus> SetApiKeyAsync(
            string? apiKey,
            CancellationToken cancellationToken)
        {
            var trimmed = (apiKey ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudApiKeyInvalid,
                    "API key is required.",
                    StatusCodes.Status400BadRequest);
            }

            if (!trimmed.StartsWith("comfyui-", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Length < 16)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudApiKeyInvalid,
                    "API key must look like comfyui-…",
                    StatusCodes.Status400BadRequest);
            }

            await _settingsCommands.SetAsync(AppSetting_ComfyCloudApiKey, trimmed, cancellationToken);

            return new ComfyCloudSettingsStatus
            {
                Configured = true,
                MaskedKey = MaskApiKey(trimmed)
            };
        }

        public async Task ClearApiKeyAsync(CancellationToken cancellationToken)
        {
            await _settingsCommands.DeleteAsync(AppSetting_ComfyCloudApiKey, cancellationToken);
        }

        public async Task<ComfyCloudConnectionTestResult> TestConnectionAsync(CancellationToken cancellationToken)
        {
            var key = await RequireApiKeyAsync(cancellationToken);
            try
            {
                await _client.TestConnectionAsync(key, cancellationToken);
                return new ComfyCloudConnectionTestResult
                {
                    Ok = true,
                    Message = "Connected to Comfy Cloud."
                };
            }
            catch (ServerException ex)
            {
                return new ComfyCloudConnectionTestResult
                {
                    Ok = false,
                    Message = ex.Message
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

        public async Task<ComfyCloudJobViewModel> StartRunAsync(
            long assetId,
            ComfyCloudStartJobRequest? request,
            CancellationToken cancellationToken)
        {
            var apiKey = await RequireApiKeyAsync(cancellationToken);

            JsonElement workflow;
            var edited = request?.Workflow ?? default;
            if (edited.ValueKind is not JsonValueKind.Undefined and not JsonValueKind.Null)
            {
                workflow = edited.Clone();
                ValidateApiPrompt(workflow);
            }
            else
            {
                workflow = await LoadPromptWorkflowAsync(assetId, cancellationToken);
            }

            var ingestMeta = BuildIngestMeta(request);
            var ingestMetaJson = JsonSerializer.Serialize(ingestMeta, JsonOptions);

            var (fileName, _, _) = await LoadAssetCloudFieldsAsync(assetId, cancellationToken);

            var idempotencyKey = $"scribe-{assetId}-{Guid.NewGuid():N}";
            var submitted = await _client.SubmitJobAsync(
                apiKey, workflow, idempotencyKey, cancellationToken);

            var localId = await _jobCommands.InsertAsync(
                submitted.Id!,
                assetId,
                NormalizeStatus(submitted.Status) ?? "queued",
                ingestMetaJson,
                cancellationToken);

            _logger.LogInformation(
                "Started Comfy Cloud job {CloudJobId} for asset {AssetId} (local {LocalId}, source {FileName}).",
                submitted.Id,
                assetId,
                localId,
                fileName);

            return await _jobQueries.GetByIdAsync(localId, cancellationToken);
        }

        public async Task<ComfyCloudJobViewModel> RefreshJobAsync(
            long localJobId,
            CancellationToken cancellationToken)
        {
            var local = await _jobQueries.GetByIdAsync(localJobId, cancellationToken);

            if (IsTerminal(local.Status))
            {
                return local;
            }

            var apiKey = await RequireApiKeyAsync(cancellationToken);
            var remote = await _client.GetJobAsync(apiKey, local.CloudJobId, cancellationToken);
            var status = NormalizeStatus(remote.Status) ?? local.Status;
            var progress = remote.Progress?.Value;
            var progressMessage = BuildProgressMessage(remote);

            if (string.Equals(status, "succeeded", StringComparison.OrdinalIgnoreCase))
            {
                var outputs = MapOutputs(remote);
                var outputsJson = JsonSerializer.Serialize(outputs, JsonOptions);

                await _jobCommands.UpdateStatusAsync(
                    local.Id,
                    "succeeded",
                    progress ?? 1,
                    progressMessage ?? "Ready for preview.",
                    errorMessage: null,
                    ingestedAssetIds: null,
                    cancellationToken,
                    outputsJson);

                return await _jobQueries.GetByIdAsync(local.Id, cancellationToken);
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

                return await _jobQueries.GetByIdAsync(local.Id, cancellationToken);
            }

            await _jobCommands.UpdateStatusAsync(
                local.Id,
                status,
                progress,
                progressMessage,
                errorMessage: null,
                ingestedAssetIds: null,
                cancellationToken);

            return await _jobQueries.GetByIdAsync(local.Id, cancellationToken);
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
                try
                {
                    var outputs = JsonSerializer.Deserialize<List<ComfyCloudOutputViewModel>>(
                        outputsJson, JsonOptions) ?? [];
                    var match = outputs.FirstOrDefault(o =>
                        string.Equals(o.Id, outputId, StringComparison.OrdinalIgnoreCase));
                    if (match is not null)
                    {
                        preferredUrl = match.Url;
                        name = match.Name;
                        contentType = match.ContentType;
                    }
                }
                catch (JsonException)
                {
                    // Fall through; Cloud download still works with the output id.
                }
            }

            var apiKey = await RequireApiKeyAsync(cancellationToken);
            var (bytes, mime) = await _client.DownloadAssetContentAsync(
                apiKey, outputId, preferredUrl, cancellationToken);

            var resolvedType = string.IsNullOrWhiteSpace(mime) ? contentType : mime;
            if (string.IsNullOrWhiteSpace(resolvedType))
            {
                resolvedType = "application/octet-stream";
            }

            var fileName = string.IsNullOrWhiteSpace(name)
                ? $"cloud-{outputId}{ExiftoolWrapper.ExtensionFor(resolvedType)}"
                : Path.GetFileName(name);

            bytes = await EnsureComfyTagsOnCloudOutputAsync(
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
            string apiKey,
            string cloudJobId,
            long sourceAssetId,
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
                        apiKey, cloudJobId, cancellationToken);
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

            if (!hasWorkflow && string.IsNullOrWhiteSpace(workflowJson) && sourceAssetId > 0)
            {
                try
                {
                    var (_, storageKey, _) = await LoadAssetCloudFieldsAsync(
                        sourceAssetId, cancellationToken);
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
            var (fileName, storageKey, hasPrompt) = await LoadAssetCloudFieldsAsync(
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

        private static List<ComfyCloudOutputViewModel> MapOutputs(ComfyCloudJobDto remote)
        {
            return (remote.Outputs ?? [])
                .Where(o => !string.IsNullOrWhiteSpace(o.Id))
                .Where(IsIngestibleOutput)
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

        private static bool IsIngestibleOutput(ComfyCloudOutputDto output)
        {
            var type = (output.Type ?? string.Empty).Trim().ToLowerInvariant();
            var mime = (output.ContentType ?? string.Empty).Trim().ToLowerInvariant();
            if (type is "image" or "video")
            {
                return true;
            }

            return mime.StartsWith("image/", StringComparison.Ordinal)
                || mime.StartsWith("video/", StringComparison.Ordinal);
        }

        private async Task<(string FileName, string StorageKey, bool HasPrompt)> LoadAssetCloudFieldsAsync(
            long assetId,
            CancellationToken cancellationToken)
        {
            var asset = await _assetQueries.GetAssetByIdAsync(assetId, cancellationToken);
            if (string.IsNullOrWhiteSpace(asset.AssetStorageKey))
            {
                throw new ServerException(
                    ErrorCode.AssetNotFound,
                    "Asset is not found.",
                    StatusCodes.Status404NotFound);
            }

            return (
                asset.FileName ?? "asset",
                asset.AssetStorageKey,
                asset.HasPrompt);
        }

        private async Task<string> RequireApiKeyAsync(CancellationToken cancellationToken)
        {
            var key = await _settingsQueries.GetAsync(AppSetting_ComfyCloudApiKey, cancellationToken);
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudApiKeyMissing,
                    "Add a Comfy Cloud API key in Settings first.",
                    StatusCodes.Status400BadRequest);
            }

            return key;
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
        {
            return !string.IsNullOrWhiteSpace(status) && TerminalStatuses.Contains(status);
        }

        private static bool IsFailed(string? status)
        {
            return status is "failed" or "canceled" or "expired";
        }

        private static string? BuildProgressMessage(ComfyCloudJobDto job)
        {
            if (!string.IsNullOrWhiteSpace(job.Progress?.Message))
            {
                return job.Progress.Message;
            }

            if (job.Progress?.NodesDone is int done && job.Progress.NodesTotal is int total && total > 0)
            {
                return $"Nodes {done}/{total}";
            }

            if (!string.IsNullOrWhiteSpace(job.Progress?.CurrentNodeClass))
            {
                return job.Progress.CurrentNodeClass;
            }

            return job.Status;
        }

        internal static string MaskApiKey(string key)
        {
            var trimmed = key.Trim();
            if (trimmed.Length <= 12)
            {
                return "comfyui-****";
            }

            return trimmed[..8] + "…" + trimmed[^4..];
        }
    }
}
