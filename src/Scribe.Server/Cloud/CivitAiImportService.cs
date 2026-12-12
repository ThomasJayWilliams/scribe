using System.Net;
using System.Text;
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

            CivitAiModelDto remote;
            try
            {
                remote = await _client.GetModelAsync(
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

            var name = string.IsNullOrWhiteSpace(remote.Name)
                ? $"CivitAI {remote.Id}"
                : remote.Name.Trim();
            var description = StripHtml(remote.Description);
            var modelType = NormalizeModelType(remote.Type);
            var versions = remote.ModelVersions ?? [];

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
                        CivitAIURL = CivitAiUrlParser.BuildModelPageUrl(remote.Id)
                    },
                    cancellationToken);

                var importedVersions = 0;
                foreach (var version in versions)
                {
                    if (version.Id <= 0)
                    {
                        continue;
                    }

                    try
                    {
                        var localVersion = await _modelCommands.CreateVersionAsync(
                            created.Id,
                            MapVersionCreate(remote.Id, modelType, version),
                            cancellationToken);
                        importedVersions++;
                        await TryAttachVersionThumbnailAsync(
                            created.Id,
                            localVersion.Id,
                            version,
                            keyForRequests,
                            cancellationToken);
                    }
                    catch (ServerException ex)
                        when (ex.Code is ErrorCode.ModelVersionCivitAiIdOccupied)
                    {
                        _logger.LogInformation(
                            "Skipping CivitAI version {VersionId}: already in library.",
                            version.Id);
                    }
                    catch (ServerException ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Failed to import CivitAI version {VersionId} for model {ModelId}",
                            version.Id,
                            remote.Id);
                    }
                }

                if (importedVersions == 0 && versions.Count > 0)
                {
                    // Model row exists but every version collided — treat as duplicate library hit.
                    await _modelCommands.DeleteAsync(created.Id, cancellationToken);
                    throw new ServerException(
                        ErrorCode.DuplicateModel,
                        "That CivitAI model is already in the library.",
                        StatusCodes.Status409Conflict);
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

        private async Task TryAttachVersionThumbnailAsync(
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

                await _modelCommands.SetVersionThumbnailFromStreamAsync(
                    modelId,
                    versionId,
                    stream,
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Could not store thumbnail for CivitAI version {VersionId}",
                    version.Id);
            }
        }

        private static ModelVersionCreateRequest MapVersionCreate(
            long civitModelId,
            string modelType,
            CivitAiModelVersionDto version)
        {
            return new ModelVersionCreateRequest
            {
                Name = string.IsNullOrWhiteSpace(version.Name)
                    ? $"v{version.Id}"
                    : version.Name.Trim(),
                ModelType = modelType,
                TriggerWords = JoinTriggerWords(version.TrainedWords),
                Filename = PickFilename(version.Files),
                CivitAIId = version.Id,
                CivitAIURL = CivitAiUrlParser.BuildVersionPageUrl(civitModelId, version.Id),
                ReleaseDate = string.IsNullOrWhiteSpace(version.PublishedAt)
                    ? null
                    : version.PublishedAt.Trim()
            };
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

        private static string PickFilename(IReadOnlyList<CivitAiFileDto>? files)
        {
            if (files is null || files.Count == 0)
            {
                return "(no file)";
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
            return any?.Name?.Trim() is { Length: > 0 } name ? name : "(no file)";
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

        private static string? StripHtml(string? html)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return null;
            }

            var text = WebUtility.HtmlDecode(html);
            text = Regex.Replace(text, "<br\\s*/?>", "\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "</p\\s*>", "\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "<[^>]+>", " ");
            text = Regex.Replace(text, "[ \\t\\f\\v]+", " ");
            text = Regex.Replace(text, "(\\r?\\n){3,}", "\n\n");
            text = text.Trim();
            if (text.Length == 0)
            {
                return null;
            }

            // Keep description bounded for SQLite/UI.
            return text.Length <= 8000 ? text : text[..8000];
        }
    }
}
