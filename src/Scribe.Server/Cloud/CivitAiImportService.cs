using System.Text.RegularExpressions;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    public sealed class CivitAiImportService
    {
        private static readonly HashSet<string> PreferredFileTypes = new(
            StringComparer.OrdinalIgnoreCase)
        {
            "Model",
            "Pruned Model",
            "Diffusion Model",
            "UNet",
            "Text Encoder",
            "VAE",
            "ControlNet",
            "Upscaler"
        };

        private readonly CivitAiClient _client;
        private readonly ModelCommands _modelCommands;
        private readonly ModelQueries _modelQueries;
        private readonly AppSettingsQueries _settingsQueries;
        private readonly ILogger<CivitAiImportService> _logger;

        public CivitAiImportService(
            CivitAiClient client,
            ModelCommands modelCommands,
            ModelQueries modelQueries,
            AppSettingsQueries settingsQueries,
            ILogger<CivitAiImportService> logger)
        {
            _client = client;
            _modelCommands = modelCommands;
            _modelQueries = modelQueries;
            _settingsQueries = settingsQueries;
            _logger = logger;
        }

        public async Task<ModelViewModel> ImportFromUrlAsync(
            string? rawUrl,
            CancellationToken cancellationToken)
        {
            var parsed = CivitAiUrlParser.ParseOrThrow(rawUrl);
            var apiKey = await _settingsQueries.GetAsync(AppSetting_CivitAiApiKey, cancellationToken);
            var hasKey = !string.IsNullOrWhiteSpace(apiKey);

            if (parsed.IsRedHost && !hasKey)
            {
                throw new ServerException(
                    ErrorCode.CivitAiApiKeyRequired,
                    "A CivitAI API key is required for civitai.red URLs. Add one in Settings → CivitAI.",
                    StatusCodes.Status400BadRequest);
            }

            // When a key is stored, always prefer civitai.red + Bearer (regardless of typed host).
            var apiBase = hasKey ? CivitAiClient.RedApiBase : CivitAiClient.PublicApiBase;
            var keyForRequests = hasKey ? apiKey : null;

            long modelId;
            if (parsed.ModelId is > 0)
            {
                modelId = parsed.ModelId.Value;
            }
            else
            {
                var version = await _client.GetModelVersionAsync(
                    parsed.VersionId!.Value,
                    apiBase,
                    keyForRequests,
                    cancellationToken);
                if (version.ModelId <= 0)
                {
                    throw new ServerException(
                        ErrorCode.CivitAiFetchFailed,
                        "CivitAI version did not include a parent model id.",
                        StatusCodes.Status502BadGateway);
                }

                modelId = version.ModelId;
            }

            CivitAiModelFetch fetch;
            try
            {
                fetch = await _client.GetModelAsync(
                    modelId,
                    apiBase,
                    keyForRequests,
                    cancellationToken);
            }
            catch (ServerException)
            {
                throw;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "CivitAI HTTP failure fetching model {ModelId}", modelId);
                throw new ServerException(
                    ErrorCode.CivitAiFetchFailed,
                    "Could not reach CivitAI.",
                    StatusCodes.Status502BadGateway);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "CivitAI timeout fetching model {ModelId}", modelId);
                throw new ServerException(
                    ErrorCode.CivitAiFetchFailed,
                    "CivitAI request timed out.",
                    StatusCodes.Status504GatewayTimeout);
            }

            var remote = fetch.Model;
            var name = string.IsNullOrWhiteSpace(remote.Name)
                ? $"CivitAI {remote.Id}"
                : remote.Name.Trim();
            // Keep CivitAI HTML description; SPA sanitizes on render.
            var description = NormalizeHtmlDescription(remote.Description);
            var modelType = NormalizeModelType(remote.Type);
            var versions = remote.ModelVersions ?? [];
            var versionPayloads = fetch.VersionPayloads;

            if (versions.Count == 0)
            {
                throw new ServerException(
                    ErrorCode.CivitAiFetchFailed,
                    "CivitAI model has no versions to import.",
                    StatusCodes.Status502BadGateway);
            }

            // Always import the whole model (all versions), even when the URL named one version.
            try
            {
                var created = await _modelCommands.CreateAsync(
                    new ModelCreateRequest
                    {
                        Name = name,
                        IsNSFW = remote.Nsfw,
                        Description = description,
                        CivitAIId = remote.Id,
                        CivitAIURL = CivitAiUrlParser.BuildModelPageUrl(remote.Id),
                        CivitAIPayload = fetch.RawJson
                    },
                    cancellationToken);

                var importedVersions = 0;
                var occupancySkips = 0;
                ServerException? firstHardFailure = null;
                foreach (var version in versions)
                {
                    if (version.Id <= 0)
                    {
                        continue;
                    }

                    try
                    {
                        versionPayloads.TryGetValue(version.Id, out var versionJson);
                        var localVersion = await _modelCommands.CreateVersionAsync(
                            created.Id,
                            MapVersionCreate(remote.Id, modelType, version, versionJson),
                            cancellationToken,
                            allowCivitAiImport: true);
                        importedVersions++;
                        await TryAttachVersionImageAsync(
                            created.Id,
                            localVersion.Id,
                            version,
                            keyForRequests,
                            cancellationToken);
                    }
                    catch (ServerException ex)
                        when (ex.Code is ErrorCode.ModelVersionCivitAiIdOccupied
                            or ErrorCode.ModelVersionFilenameOccupied)
                    {
                        occupancySkips++;
                        _logger.LogInformation(
                            "Skipping CivitAI version {VersionId}: already in library ({Code}).",
                            version.Id,
                            ex.Code);
                    }
                    catch (ServerException ex)
                    {
                        firstHardFailure ??= ex;
                        _logger.LogWarning(
                            ex,
                            "Failed to import CivitAI version {VersionId} for model {ModelId}",
                            version.Id,
                            remote.Id);
                    }
                }

                if (importedVersions == 0)
                {
                    await _modelCommands.DeleteAsync(created.Id, cancellationToken);
                    if (occupancySkips > 0 && firstHardFailure is null)
                    {
                        throw new ServerException(
                            ErrorCode.DuplicateModel,
                            "That CivitAI model is already in the library.",
                            StatusCodes.Status409Conflict);
                    }

                    throw new ServerException(
                        ErrorCode.CivitAiFetchFailed,
                        firstHardFailure?.Message ?? "Could not import any versions from CivitAI.",
                        StatusCodes.Status502BadGateway);
                }

                return await _modelQueries.GetByIdAsync(created.Id, cancellationToken);
            }
            catch (ServerException ex)
                when (ex.Code is ErrorCode.ModelCivitAiIdOccupied or ErrorCode.ModelNameOccupied)
            {
                throw new ServerException(
                    ErrorCode.DuplicateModel,
                    ex.Code == ErrorCode.ModelNameOccupied
                        ? "A model with that name already exists."
                        : "That CivitAI model is already in the library.",
                    StatusCodes.Status409Conflict);
            }
        }

        private async Task TryAttachVersionImageAsync(
            long modelId,
            long versionId,
            CivitAiModelVersionDto version,
            string? apiKey,
            CancellationToken cancellationToken)
        {
            var imageUrl = PickImageUrl(version.Images);
            if (string.IsNullOrWhiteSpace(imageUrl))
            {
                return;
            }

            try
            {
                await using var stream = await _client.TryDownloadImageAsync(
                    imageUrl,
                    apiKey,
                    cancellationToken);
                if (stream is null)
                {
                    return;
                }

                await _modelCommands.SetVersionImageFromStreamAsync(
                    modelId,
                    versionId,
                    stream,
                    cancellationToken,
                    allowCivitAiImport: true);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Could not store image for CivitAI version {VersionId}",
                    version.Id);
            }
        }

        private static ModelVersionCreateRequest MapVersionCreate(
            long civitModelId,
            string modelType,
            CivitAiModelVersionDto version,
            string? versionJson)
        {
            return new ModelVersionCreateRequest
            {
                Name = string.IsNullOrWhiteSpace(version.Name)
                    ? $"v{version.Id}"
                    : version.Name.Trim(),
                ModelType = modelType,
                TriggerWords = JoinTriggerWords(version.TrainedWords),
                Filename = PickFilename(version.Files, version.Id),
                CivitAIId = version.Id,
                CivitAIURL = CivitAiUrlParser.BuildVersionPageUrl(civitModelId, version.Id),
                // Soft-parse: bad publishedAt must not abort the whole import.
                ReleaseDate = SoftReleaseDate(version.PublishedAt),
                CivitAIPayload = string.IsNullOrWhiteSpace(versionJson) ? null : versionJson
            };
        }

        private static string? SoftReleaseDate(string? value)
        {
            var trimmed = value?.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return null;
            }

            if (DateTimeOffset.TryParse(
                    trimmed,
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal
                    | System.Globalization.DateTimeStyles.AdjustToUniversal,
                    out var dto))
            {
                return dto.UtcDateTime.ToString("o", System.Globalization.CultureInfo.InvariantCulture);
            }

            return null;
        }

        private static string NormalizeModelType(string? type)
        {
            var trimmed = (type ?? string.Empty).Trim();
            if (CivitAiModelTypes.IsValid(trimmed))
            {
                return trimmed;
            }

            // Fall back so import is not blocked by a newly added CivitAI enum value.
            return "Other";
        }

        private static string? JoinTriggerWords(IReadOnlyList<string>? words)
        {
            if (words is null || words.Count == 0)
            {
                return null;
            }

            var parts = new List<string>();
            foreach (var word in words)
            {
                if (string.IsNullOrWhiteSpace(word))
                {
                    continue;
                }

                // Sometimes a single element is already comma-joined.
                foreach (var piece in word.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    var trimmed = piece.Trim();
                    if (trimmed.Length > 0)
                    {
                        parts.Add(trimmed);
                    }
                }
            }

            return parts.Count == 0 ? null : string.Join(", ", parts);
        }

        private static string PickFilename(IReadOnlyList<CivitAiFileDto>? files, long civitVersionId)
        {
            if (files is null || files.Count == 0)
            {
                return $"(no file · civit:{civitVersionId})";
            }

            var primary = files.FirstOrDefault(f => f.Primary && !string.IsNullOrWhiteSpace(f.Name));
            if (primary?.Name is { } primaryName)
            {
                return primaryName.Trim();
            }

            var preferred = files.FirstOrDefault(f =>
                !string.IsNullOrWhiteSpace(f.Name)
                && PreferredFileTypes.Contains(f.Type ?? ""));
            if (preferred?.Name is { } preferredName)
            {
                return preferredName.Trim();
            }

            var any = files.FirstOrDefault(f => !string.IsNullOrWhiteSpace(f.Name));
            return any?.Name?.Trim() is { Length: > 0 } name
                ? name
                : $"(no file · civit:{civitVersionId})";
        }

        private static string? PickImageUrl(IReadOnlyList<CivitAiImageDto>? images)
        {
            if (images is null || images.Count == 0)
            {
                return null;
            }

            // First image-type only; skip video. Prefer lowest nsfwLevel among image entries.
            var imageOnly = images
                .Where(i =>
                    !string.IsNullOrWhiteSpace(i.Url)
                    && string.Equals(i.Type, "image", StringComparison.OrdinalIgnoreCase))
                .OrderBy(i => i.NsfwLevel ?? int.MaxValue)
                .ToList();

            return imageOnly.Count == 0 ? null : imageOnly[0].Url;
        }

        private static string? NormalizeHtmlDescription(string? html)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return null;
            }

            var trimmed = html.Trim();
            // Soft cap for SQLite/UI; keep HTML intact for SPA sanitize/render.
            if (trimmed.Length > 200_000)
            {
                trimmed = trimmed[..200_000];
            }

            // Drop empty tag-only blobs (timeout bounds ReDoS on hostile HTML).
            var textProbe = Regex.Replace(
                    trimmed,
                    "<[^>]+>",
                    " ",
                    RegexOptions.None,
                    TimeSpan.FromMilliseconds(250))
                .Trim();
            return textProbe.Length == 0 ? null : trimmed;
        }
    }
}
