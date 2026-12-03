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

        private readonly AppSettingsCommands _settingsCommands;
        private readonly AppSettingsQueries _settingsQueries;
        private readonly ComfyCloudClient _client;
        private readonly ComfyCloudJobCommands _jobCommands;
        private readonly ComfyCloudJobQueries _jobQueries;
        private readonly AssetQueries _assetQueries;
        private readonly AssetCommands _assetCommands;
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
            AssetCommands assetCommands,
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
            _assetCommands = assetCommands;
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

        public async Task<ComfyCloudJobViewModel> StartRunAsync(
            long assetId,
            CancellationToken cancellationToken)
        {
            var apiKey = await RequireApiKeyAsync(cancellationToken);

            // Load storage key + hasPrompt without exposing the API key path to the SPA.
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

            if (workflow.ValueKind != JsonValueKind.Object)
            {
                throw new ServerException(
                    ErrorCode.AssetPromptFailed,
                    "The Prompt metadata is not an API-format workflow object.",
                    StatusCodes.Status400BadRequest);
            }

            // Reject obvious UI-format graphs early (nodes/links) with a clear error.
            if (workflow.TryGetProperty("nodes", out _) && workflow.TryGetProperty("links", out _))
            {
                throw new ServerException(
                    ErrorCode.AssetPromptFailed,
                    "This Prompt looks like UI workflow format. Cloud run needs the API-format Prompt.",
                    StatusCodes.Status400BadRequest);
            }

            var idempotencyKey = $"scribe-{assetId}-{Guid.NewGuid():N}";
            var submitted = await _client.SubmitJobAsync(
                apiKey, workflow, idempotencyKey, cancellationToken);

            var localId = await _jobCommands.InsertAsync(
                submitted.Id!,
                assetId,
                NormalizeStatus(submitted.Status) ?? "queued",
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

            if (string.Equals(local.Status, "succeeded", StringComparison.OrdinalIgnoreCase) &&
                local.IngestedAssetIds is not null)
            {
                return local;
            }

            if (IsTerminal(local.Status) &&
                !string.Equals(local.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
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
                if (local.IngestedAssetIds is not null)
                {
                    return local;
                }

                var ingested = await IngestOutputsAsync(
                    apiKey, remote, local.SourceAssetId, cancellationToken);

                await _jobCommands.UpdateStatusAsync(
                    local.Id,
                    "succeeded",
                    progress ?? 1,
                    progressMessage ?? "Imported outputs.",
                    errorMessage: null,
                    ingested,
                    cancellationToken);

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

        private async Task<List<long>> IngestOutputsAsync(
            string apiKey,
            ComfyCloudJobDto remote,
            long sourceAssetId,
            CancellationToken cancellationToken)
        {
            var outputs = (remote.Outputs ?? [])
                .Where(o => !string.IsNullOrWhiteSpace(o.Id))
                .Where(o => IsIngestibleOutput(o))
                .ToList();

            var ingested = new List<long>();
            if (outputs.Count == 0)
            {
                _logger.LogWarning(
                    "Comfy Cloud job {CloudJobId} succeeded with no ingestible outputs.",
                    remote.Id);
                return ingested;
            }

            foreach (var output in outputs)
            {
                try
                {
                    var (bytes, contentType) = await _client.DownloadAssetContentAsync(
                        apiKey,
                        output.Id!,
                        output.Url,
                        cancellationToken);

                    var mime = string.IsNullOrWhiteSpace(contentType)
                        ? output.ContentType
                        : contentType;

                    var upload = await _assetCommands.InsertAssetFromBytesAsync(
                        bytes,
                        output.Name ?? $"cloud-{output.Id}",
                        mime,
                        comment: $"Comfy Cloud job {remote.Id} (from asset {sourceAssetId})",
                        isNsfw: false,
                        ignoreDuplicates: true,
                        cancellationToken);

                    if (upload.Asset is not null)
                    {
                        ingested.Add(upload.Asset.Id);
                    }
                    else if (upload.SkippedDuplicate)
                    {
                        _logger.LogInformation(
                            "Skipped duplicate Cloud output {Name} for job {CloudJobId}.",
                            output.Name,
                            remote.Id);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(
                        ex,
                        "Failed to ingest Cloud output {AssetId} ({Name}) from job {CloudJobId}.",
                        output.Id,
                        output.Name,
                        remote.Id);
                    throw new ServerException(
                        ErrorCode.ComfyCloudJobFailed,
                        $"Job finished but output \"{output.Name}\" could not be imported.",
                        StatusCodes.Status502BadGateway);
                }
            }

            return ingested;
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
            // Reuse GetAssetById for HasPrompt; storage key for Seaweed read.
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
