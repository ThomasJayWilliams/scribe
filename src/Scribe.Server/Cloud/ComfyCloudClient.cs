using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Scribe.Server
{
    /// <summary>
    /// Server-side HTTP client for Comfy API v2 (Cloud, deployments, or local comfy-api-proxy).
    /// Credentials never leave the Scribe process.
    /// </summary>
    public sealed class ComfyCloudClient
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly HttpClient _http;
        private readonly ComfyCloudOptions _options;
        private readonly ILogger<ComfyCloudClient> _logger;

        public ComfyCloudClient(
            HttpClient http,
            ComfyCloudOptions options,
            ILogger<ComfyCloudClient> logger)
        {
            _http = http;
            _options = options;
            _logger = logger;
        }

        public async Task TestConnectionAsync(
            string baseUrl,
            string? apiKey,
            CancellationToken cancellationToken)
        {
            if (ComfyEndpoint.IsCloudBase(baseUrl))
            {
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    throw new ServerException(
                        ErrorCode.ComfyCloudApiKeyMissing,
                        "Add a Comfy Cloud API key in Settings first.",
                        StatusCodes.Status400BadRequest);
                }

                using var request = new HttpRequestMessage(HttpMethod.Get, Combine(baseUrl, "api/user"));
                // v1 Cloud account probe; API keys are accepted via X-API-Key.
                request.Headers.TryAddWithoutValidation("X-API-Key", apiKey);

                using var response = await _http.SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }

                var body = await SafeReadBodyAsync(response, cancellationToken);
                throw MapHttpError(response.StatusCode, body, "Comfy Cloud connection test failed.");
            }

            // Local comfy-api-proxy / self-hosted v2: unauthenticated health probe.
            using var health = new HttpRequestMessage(HttpMethod.Get, Combine(baseUrl, "api/v2/health"));
            ApplyBearer(health, apiKey);

            using var healthResponse = await _http.SendAsync(health, cancellationToken);
            if (healthResponse.IsSuccessStatusCode)
            {
                return;
            }

            var healthBody = await SafeReadBodyAsync(healthResponse, cancellationToken);
            throw MapHttpError(
                healthResponse.StatusCode,
                healthBody,
                "Comfy API connection test failed.");
        }

        /// <summary>
        /// Cloud credit balance via <c>GET /api/billing/balance</c> (X-API-Key).
        /// Local proxy has no credits — returns null. Falls back to usage timeseries
        /// <c>summary.balance</c> when the dedicated balance route is missing.
        /// </summary>
        public async Task<ComfyCloudBillingBalanceDto?> GetCreditsBalanceAsync(
            string baseUrl,
            string? apiKey,
            CancellationToken cancellationToken)
        {
            if (!ComfyEndpoint.IsCloudBase(baseUrl))
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudApiKeyMissing,
                    "Add a Comfy Cloud API key in Settings first.",
                    StatusCodes.Status400BadRequest);
            }

            var direct = await TryReadBillingBalanceAsync(
                Combine(baseUrl, "api/billing/balance"),
                apiKey,
                cancellationToken);
            if (direct is not null)
            {
                return direct;
            }

            // Documented balance surface on usage reports (invoice-backed; may lag).
            using var usageRequest = new HttpRequestMessage(
                HttpMethod.Get,
                Combine(baseUrl, "api/billing/usage/timeseries?months=1&granularity=month"));
            usageRequest.Headers.TryAddWithoutValidation("X-API-Key", apiKey);

            using var usageResponse = await _http.SendAsync(usageRequest, cancellationToken);
            if (!usageResponse.IsSuccessStatusCode)
            {
                var failBody = await SafeReadBodyAsync(usageResponse, cancellationToken);
                throw MapHttpError(
                    usageResponse.StatusCode,
                    failBody,
                    "Could not read Comfy Cloud credits.");
            }

            var usageBody = await usageResponse.Content.ReadAsStringAsync(cancellationToken);
            return ParseBalanceFromUsage(usageBody)
                ?? throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy Cloud did not return a credit balance.",
                    StatusCodes.Status502BadGateway);
        }

        /// <summary>
        /// Best-effort credits charged for one Cloud job from billing events
        /// (<c>GET /api/billing/events</c>).
        /// <para>
        /// Cloud GPU / v2 workflow runs usually emit <c>cloud_workflow_executed</c> with
        /// <c>job_id</c> + <c>gpu_seconds</c> only — no per-job credit figure — so this
        /// returns null for those jobs even after a match. Partner / API-node usage may
        /// expose <c>credits_used</c> or <c>charge_micro_usd</c>; those populate when present.
        /// Events can lag job completion; callers should retry via list/refresh.
        /// </para>
        /// </summary>
        public async Task<double?> TryGetJobCreditsUsedAsync(
            string baseUrl,
            string? apiKey,
            string cloudJobId,
            CancellationToken cancellationToken)
        {
            if (!ComfyEndpoint.IsCloudBase(baseUrl)
                || string.IsNullOrWhiteSpace(apiKey)
                || string.IsNullOrWhiteSpace(cloudJobId))
            {
                return null;
            }

            try
            {
                // Page a few times: page 1 is newest, but credit_added noise can bury a match,
                // and the usage event may land shortly after job success.
                for (var page = 1; page <= 3; page++)
                {
                    using var request = new HttpRequestMessage(
                        HttpMethod.Get,
                        Combine(baseUrl, $"api/billing/events?limit=100&page={page}"));
                    request.Headers.TryAddWithoutValidation("X-API-Key", apiKey);

                    using var response = await _http.SendAsync(request, cancellationToken);
                    if (!response.IsSuccessStatusCode)
                    {
                        return null;
                    }

                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    var credits = SumCreditsForJob(body, cloudJobId);
                    if (credits is not null)
                    {
                        return credits;
                    }

                    if (!BillingEventsHasMorePages(body, page))
                    {
                        break;
                    }
                }

                return null;
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
            {
                _logger.LogDebug(ex, "Could not resolve credits for Comfy job {CloudJobId}.", cloudJobId);
                return null;
            }
        }

        /// <summary>
        /// Map cloudJobId → credits for a batch of jobs from one billing-events fetch.
        /// Only jobs with an explicit credit / charge amount are included; GPU-second-only
        /// <c>cloud_workflow_executed</c> rows are omitted (Cloud does not expose credits).
        /// </summary>
        public async Task<IReadOnlyDictionary<string, double>> TryGetJobCreditsMapAsync(
            string baseUrl,
            string? apiKey,
            CancellationToken cancellationToken)
        {
            var empty = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (!ComfyEndpoint.IsCloudBase(baseUrl) || string.IsNullOrWhiteSpace(apiKey))
            {
                return empty;
            }

            try
            {
                var map = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                for (var page = 1; page <= 3; page++)
                {
                    using var request = new HttpRequestMessage(
                        HttpMethod.Get,
                        Combine(baseUrl, $"api/billing/events?limit=100&page={page}"));
                    request.Headers.TryAddWithoutValidation("X-API-Key", apiKey);

                    using var response = await _http.SendAsync(request, cancellationToken);
                    if (!response.IsSuccessStatusCode)
                    {
                        return map.Count == 0 ? empty : map;
                    }

                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    MergeJobCreditsMap(map, body);
                    if (!BillingEventsHasMorePages(body, page))
                    {
                        break;
                    }
                }

                return map;
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
            {
                _logger.LogDebug(ex, "Could not load Comfy billing events for job credits.");
                return empty;
            }
        }

        public async Task<ComfyCloudJobDto> SubmitJobAsync(
            string baseUrl,
            string? apiKey,
            JsonElement workflow,
            string? idempotencyKey,
            CancellationToken cancellationToken)
        {
            // Serialize once — avoid Serialize→Parse→GetRawText round-trip.
            using var content = new StringContent(
                JsonSerializer.Serialize(new { workflow }),
                Encoding.UTF8,
                "application/json");

            using var request = new HttpRequestMessage(HttpMethod.Post, Combine(baseUrl, "api/v2/jobs"))
            {
                Content = content
            };
            ApplyBearer(request, apiKey);
            if (!string.IsNullOrWhiteSpace(idempotencyKey))
            {
                request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
            }

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode != HttpStatusCode.Created && !response.IsSuccessStatusCode)
            {
                throw MapHttpError(response.StatusCode, body, "Comfy API rejected the job.");
            }

            var job = JsonSerializer.Deserialize<ComfyCloudJobDto>(body, JsonOptions)
                ?? throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy API returned an empty job response.",
                    StatusCodes.Status502BadGateway);

            if (string.IsNullOrWhiteSpace(job.Id))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy API did not return a job id.",
                    StatusCodes.Status502BadGateway);
            }

            return job;
        }

        public async Task<ComfyCloudJobDto> GetJobAsync(
            string baseUrl,
            string? apiKey,
            string cloudJobId,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                Combine(baseUrl, $"api/v2/jobs/{Uri.EscapeDataString(cloudJobId)}"));
            ApplyBearer(request, apiKey);

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw MapHttpError(response.StatusCode, body, "Could not read Comfy job status.");
            }

            var job = JsonSerializer.Deserialize<ComfyCloudJobDto>(body, JsonOptions)
                ?? throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy API returned an empty job status.",
                    StatusCodes.Status502BadGateway);

            return job;
        }

        /// <summary>
        /// Request cancellation via Comfy <c>POST /api/v2/jobs/{id}/cancel</c>.
        /// Idempotent: already-terminal jobs return their current state.
        /// </summary>
        public async Task<ComfyCloudJobDto> CancelJobAsync(
            string baseUrl,
            string? apiKey,
            string cloudJobId,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                Combine(baseUrl, $"api/v2/jobs/{Uri.EscapeDataString(cloudJobId)}/cancel"));
            ApplyBearer(request, apiKey);

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw MapHttpError(response.StatusCode, body, "Could not cancel Comfy job.");
            }

            var job = JsonSerializer.Deserialize<ComfyCloudJobDto>(body, JsonOptions)
                ?? throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy API returned an empty cancel response.",
                    StatusCodes.Status502BadGateway);

            return job;
        }

        /// <summary>
        /// Recover the workflow behind a job.
        /// API-submitted jobs return <c>format: api</c> (Prompt graph).
        /// Editor-pinned jobs may return <c>format: save</c> (UI Workflow).
        /// </summary>
        public async Task<ComfyCloudJobWorkflowDto> GetJobWorkflowAsync(
            string baseUrl,
            string? apiKey,
            string cloudJobId,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                Combine(baseUrl, $"api/v2/jobs/{Uri.EscapeDataString(cloudJobId)}/workflow"));
            ApplyBearer(request, apiKey);

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw MapHttpError(response.StatusCode, body, "Could not read Comfy job workflow.");
            }

            var payload = JsonSerializer.Deserialize<ComfyCloudJobWorkflowDto>(body, JsonOptions)
                ?? throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy API returned an empty workflow payload.",
                    StatusCodes.Status502BadGateway);

            return payload;
        }

        /// <summary>
        /// Upload bytes to Comfy <c>POST /api/v2/assets</c> (multipart; <c>file</c> last).
        /// Returns the minted asset record for <c>core/ASSET</c> job binding.
        /// Does <b>not</b> populate the Media Assets “Imported” tab — use
        /// <see cref="UploadLibraryAssetAsync"/> for that.
        /// </summary>
        public async Task<ComfyCloudUploadedAssetDto> UploadAssetAsync(
            string baseUrl,
            string? apiKey,
            byte[] bytes,
            string contentType,
            string filePath,
            CancellationToken cancellationToken)
        {
            if (bytes is null || bytes.Length == 0)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Cannot upload an empty asset to Comfy.",
                    StatusCodes.Status400BadRequest);
            }

            var mime = string.IsNullOrWhiteSpace(contentType)
                ? "application/octet-stream"
                : contentType.Trim();
            var path = string.IsNullOrWhiteSpace(filePath)
                ? "asset.bin"
                : Path.GetFileName(filePath.Trim());
            if (string.IsNullOrWhiteSpace(path) || path is "." or "..")
            {
                path = "asset.bin";
            }

            // Field order matters on Cloud: metadata parts before file; file must be last.
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(mime), "content_type");
            form.Add(new StringContent(path), "file_path");

            var fileContent = new ByteArrayContent(bytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(mime);
            form.Add(fileContent, "file", path);

            using var request = new HttpRequestMessage(HttpMethod.Post, Combine(baseUrl, "api/v2/assets"))
            {
                Content = form
            };
            ApplyBearer(request, apiKey);

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode != HttpStatusCode.Created && !response.IsSuccessStatusCode)
            {
                throw MapHttpError(response.StatusCode, body, "Comfy API rejected the asset upload.");
            }

            var uploaded = JsonSerializer.Deserialize<ComfyCloudUploadedAssetDto>(body, JsonOptions)
                ?? throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy API returned an empty asset upload response.",
                    StatusCodes.Status502BadGateway);

            if (string.IsNullOrWhiteSpace(uploaded.Id))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy API did not return an asset id.",
                    StatusCodes.Status502BadGateway);
            }

            if (string.IsNullOrWhiteSpace(uploaded.FilePath))
            {
                uploaded.FilePath = path;
            }

            return uploaded;
        }

        /// <summary>
        /// Upload into Comfy Media Assets so the file appears under <b>Imported</b>
        /// (<c>GET /api/assets?include_tags=input&amp;exclude_tags=missing</c>).
        /// <c>input</c> is a Cloud <b>reserved category</b> tag: it may only be set at
        /// create time (multipart upload or <c>from-hash</c>). Never
        /// <c>POST /api/assets/{id}/tags</c> with <c>input</c> — Cloud returns 400.
        /// Auth: Cloud <c>X-API-Key</c>; local optional Bearer.
        /// </summary>
        public async Task<ComfyLibraryAssetDto> UploadLibraryAssetAsync(
            string baseUrl,
            string? apiKey,
            byte[] bytes,
            string contentType,
            string fileName,
            CancellationToken cancellationToken)
        {
            if (bytes is null || bytes.Length == 0)
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Cannot upload an empty asset to Comfy.",
                    StatusCodes.Status400BadRequest);
            }

            var mime = NormalizeMime(contentType);
            var name = NormalizeFileName(fileName);

            var uploaded = await PostLibraryMultipartAsync(
                baseUrl, apiKey, bytes, mime, name, cancellationToken);

            if (HasInputTag(uploaded.Tags))
            {
                return uploaded;
            }

            // Cloud dedupe (created_new=false): existing record, multipart tags ignored.
            // Cannot add input via /tags (reserved category). Use create-time paths only.
            _logger.LogInformation(
                "Comfy Media Assets upload without input tag (created_new={CreatedNew}, id={Id}); ensuring Imported via from-hash / delete+reupload.",
                uploaded.CreatedNew,
                uploaded.Id);

            return await EnsureImportedWithoutTagApiAsync(
                baseUrl,
                apiKey,
                uploaded,
                bytes,
                name,
                mime,
                cancellationToken);
        }

        /// <summary>
        /// After a deduped upload missing <c>input</c>:
        /// 1) <c>from-hash</c> with a unique name (create-time tags),
        /// 2) else delete the non-Imported record and multipart re-upload once.
        /// Never calls <c>POST …/tags</c> with <c>input</c>.
        /// </summary>
        private async Task<ComfyLibraryAssetDto> EnsureImportedWithoutTagApiAsync(
            string baseUrl,
            string? apiKey,
            ComfyLibraryAssetDto uploaded,
            byte[] bytes,
            string fileName,
            string mimeType,
            CancellationToken cancellationToken)
        {
            var hash = uploaded.ResolvedHash;
            if (string.IsNullOrWhiteSpace(hash) && !string.IsNullOrWhiteSpace(uploaded.Id))
            {
                var detail = await GetLibraryAssetAsync(
                    baseUrl, apiKey, uploaded.Id!, cancellationToken);
                if (detail is not null && HasInputTag(detail.Tags))
                {
                    return detail;
                }

                hash = detail?.ResolvedHash;
                if (detail is not null && !string.IsNullOrWhiteSpace(detail.Id))
                {
                    uploaded = detail;
                }
            }

            if (!string.IsNullOrWhiteSpace(hash))
            {
                // Unique display name so Cloud is less likely to collapse onto the prior ref.
                var importedName = MakeImportedDisplayName(fileName);
                var fromHash = await CreateLibraryAssetFromHashAsync(
                    baseUrl, apiKey, hash, importedName, mimeType, cancellationToken);
                if (HasInputTag(fromHash.Tags))
                {
                    return fromHash;
                }

                _logger.LogInformation(
                    "Comfy from-hash returned id={Id} without input (created_new={CreatedNew}); deleting prior record and re-uploading.",
                    fromHash.Id ?? uploaded.Id,
                    fromHash.CreatedNew);

                // Prefer deleting the original dedupe hit; also delete from-hash id if different.
                await TryDeleteLibraryAssetAsync(
                    baseUrl, apiKey, uploaded.Id, cancellationToken);
                if (!string.IsNullOrWhiteSpace(fromHash.Id) &&
                    !string.Equals(fromHash.Id, uploaded.Id, StringComparison.OrdinalIgnoreCase))
                {
                    await TryDeleteLibraryAssetAsync(
                        baseUrl, apiKey, fromHash.Id, cancellationToken);
                }
            }
            else if (!string.IsNullOrWhiteSpace(uploaded.Id))
            {
                await TryDeleteLibraryAssetAsync(
                    baseUrl, apiKey, uploaded.Id, cancellationToken);
            }

            var reuploaded = await PostLibraryMultipartAsync(
                baseUrl, apiKey, bytes, mimeType, fileName, cancellationToken);
            if (HasInputTag(reuploaded.Tags))
            {
                return reuploaded;
            }

            throw new ServerException(
                ErrorCode.ComfyCloudRequestFailed,
                "Comfy already has these bytes without an Imported (input) tag, and Cloud forbids adding input via the tags API. Delete that asset in Media Assets, then retry Load to Comfy.",
                StatusCodes.Status409Conflict);
        }

        private async Task<ComfyLibraryAssetDto> PostLibraryMultipartAsync(
            string baseUrl,
            string? apiKey,
            byte[] bytes,
            string mime,
            string name,
            CancellationToken cancellationToken)
        {
            // Unit tests / frontend: tags = json.dumps(["input", …]).
            // Strip part Content-Type so Cloud parsers see a plain form field.
            using var form = new MultipartFormDataContent();
            form.Add(CreatePlainFormField(name), "name");
            form.Add(CreatePlainFormField(mime), "mime_type");
            form.Add(CreatePlainFormField("[\"input\"]"), "tags");

            var fileContent = new ByteArrayContent(bytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(mime);
            form.Add(fileContent, "file", name);

            using var request = new HttpRequestMessage(HttpMethod.Post, Combine(baseUrl, "api/assets"))
            {
                Content = form
            };
            ApplyLibraryAuth(request, baseUrl, apiKey);

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode != HttpStatusCode.Created &&
                response.StatusCode != HttpStatusCode.OK &&
                !response.IsSuccessStatusCode)
            {
                throw MapHttpError(
                    response.StatusCode,
                    body,
                    "Comfy API rejected the library asset upload.");
            }

            var uploaded = DeserializeLibraryAsset(body, "library asset upload");
            if (string.IsNullOrWhiteSpace(uploaded.Name))
            {
                uploaded.Name = name;
            }

            return uploaded;
        }

        /// <summary>
        /// <c>GET /api/assets/{id}</c> — fetch hash/tags after a deduped upload.
        /// </summary>
        public async Task<ComfyLibraryAssetDto?> GetLibraryAssetAsync(
            string baseUrl,
            string? apiKey,
            string assetId,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(assetId))
            {
                return null;
            }

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                Combine(baseUrl, $"api/assets/{Uri.EscapeDataString(assetId)}"));
            ApplyLibraryAuth(request, baseUrl, apiKey);

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Could not GET Comfy library asset {AssetId}: HTTP {Status}",
                    assetId,
                    (int)response.StatusCode);
                return null;
            }

            return JsonSerializer.Deserialize<ComfyLibraryAssetDto>(body, JsonOptions);
        }

        /// <summary>
        /// <c>DELETE /api/assets/{id}</c> — remove a non-Imported reference so a fresh
        /// multipart upload can create with <c>input</c> at create time.
        /// </summary>
        private async Task TryDeleteLibraryAssetAsync(
            string baseUrl,
            string? apiKey,
            string? assetId,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(assetId))
            {
                return;
            }

            using var request = new HttpRequestMessage(
                HttpMethod.Delete,
                Combine(baseUrl, $"api/assets/{Uri.EscapeDataString(assetId)}"));
            ApplyLibraryAuth(request, baseUrl, apiKey);

            using var response = await _http.SendAsync(request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.OK or HttpStatusCode.NotFound)
            {
                _logger.LogInformation(
                    "Deleted Comfy library asset {AssetId} (HTTP {Status}) before Imported re-upload.",
                    assetId,
                    (int)response.StatusCode);
                return;
            }

            var body = await SafeReadBodyAsync(response, cancellationToken);
            _logger.LogWarning(
                "Could not delete Comfy library asset {AssetId}: HTTP {Status} {Body}",
                assetId,
                (int)response.StatusCode,
                body);
        }

        /// <summary>
        /// <c>POST /api/assets/from-hash</c> — create-time <c>tags:["input"]</c> over
        /// existing bytes. Cloud may still return an existing user+hash record without
        /// applying tags; caller must check tags (never invent them).
        /// </summary>
        public async Task<ComfyLibraryAssetDto> CreateLibraryAssetFromHashAsync(
            string baseUrl,
            string? apiKey,
            string hash,
            string fileName,
            string contentType,
            CancellationToken cancellationToken)
        {
            var name = NormalizeFileName(fileName);
            var mime = NormalizeMime(contentType);

            var payload = new Dictionary<string, object?>
            {
                ["hash"] = hash.Trim(),
                ["tags"] = new[] { "input" },
                ["name"] = name,
                ["mime_type"] = mime
            };

            using var content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json");
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                Combine(baseUrl, "api/assets/from-hash"))
            {
                Content = content
            };
            ApplyLibraryAuth(request, baseUrl, apiKey);

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode != HttpStatusCode.Created &&
                response.StatusCode != HttpStatusCode.OK &&
                !response.IsSuccessStatusCode)
            {
                throw MapHttpError(
                    response.StatusCode,
                    body,
                    "Comfy API rejected creating an Imported asset from hash.");
            }

            var created = DeserializeLibraryAsset(body, "from-hash");
            if (string.IsNullOrWhiteSpace(created.Name))
            {
                created.Name = name;
            }

            return created;
        }

        private ComfyLibraryAssetDto DeserializeLibraryAsset(string body, string context)
        {
            var asset = JsonSerializer.Deserialize<ComfyLibraryAssetDto>(body, JsonOptions)
                ?? throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    $"Comfy API returned an empty {context} response.",
                    StatusCodes.Status502BadGateway);

            if (string.IsNullOrWhiteSpace(asset.Id))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    $"Comfy {context} did not return an asset id.",
                    StatusCodes.Status502BadGateway);
            }

            return asset;
        }

        private static bool HasInputTag(IReadOnlyList<string>? tags)
        {
            if (tags is null || tags.Count == 0)
            {
                return false;
            }

            return tags.Any(t => string.Equals(t, "input", StringComparison.OrdinalIgnoreCase));
        }

        private static string NormalizeMime(string? contentType)
            => string.IsNullOrWhiteSpace(contentType)
                ? "application/octet-stream"
                : contentType.Trim();

        private static string NormalizeFileName(string? fileName)
        {
            var name = string.IsNullOrWhiteSpace(fileName)
                ? "asset.bin"
                : Path.GetFileName(fileName.Trim());
            return string.IsNullOrWhiteSpace(name) || name is "." or ".."
                ? "asset.bin"
                : name;
        }

        private static string MakeImportedDisplayName(string fileName)
        {
            var name = NormalizeFileName(fileName);
            var stem = Path.GetFileNameWithoutExtension(name);
            var ext = Path.GetExtension(name);
            if (string.IsNullOrWhiteSpace(stem))
            {
                stem = "asset";
            }

            // Short suffix keeps names unique for from-hash create attempts.
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var candidate = $"{stem}-imported-{suffix}{ext}";
            if (Encoding.UTF8.GetByteCount(candidate) <= 255)
            {
                return candidate;
            }

            return $"imported-{suffix}{ext}";
        }

        /// <summary>
        /// Form field without <c>Content-Type</c> (avoids .NET default
        /// <c>text/plain; charset=utf-8</c> confusing some multipart parsers).
        /// </summary>
        private static StringContent CreatePlainFormField(string value)
        {
            var content = new StringContent(value, Encoding.UTF8);
            content.Headers.ContentType = null;
            return content;
        }

        public async Task<(byte[] Bytes, string? ContentType)> DownloadAssetContentAsync(
            string baseUrl,
            string? apiKey,
            string assetId,
            string? preferredUrl,
            CancellationToken cancellationToken)
        {
            // Prefer the authenticated content endpoint; Cloud answers 302 to a signed URL.
            var contentPath = Combine(baseUrl, $"api/v2/assets/{Uri.EscapeDataString(assetId)}/content");
            using var request = new HttpRequestMessage(HttpMethod.Get, contentPath);
            ApplyBearer(request, apiKey);

            using var response = await _http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized &&
                !string.IsNullOrWhiteSpace(preferredUrl))
            {
                // Fall back to the short-lived signed URL from the job output, if present.
                using var fallback = new HttpRequestMessage(HttpMethod.Get, preferredUrl);
                using var signed = await _http.SendAsync(
                    fallback,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);
                if (!signed.IsSuccessStatusCode)
                {
                    var failBody = await SafeReadBodyAsync(signed, cancellationToken);
                    throw MapHttpError(signed.StatusCode, failBody, "Could not download Comfy output.");
                }

                var signedBytes = await signed.Content.ReadAsByteArrayAsync(cancellationToken);
                return (signedBytes, signed.Content.Headers.ContentType?.MediaType);
            }

            if (!response.IsSuccessStatusCode)
            {
                var body = await SafeReadBodyAsync(response, cancellationToken);
                throw MapHttpError(response.StatusCode, body, "Could not download Comfy output.");
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return (bytes, response.Content.Headers.ContentType?.MediaType);
        }

        private Uri Combine(string? baseUrl, string relative)
        {
            var resolved = string.IsNullOrWhiteSpace(baseUrl)
                ? (_options.BaseUrl ?? ComfyCloudOptions.DefaultBaseUrl)
                : baseUrl;
            var root = resolved.TrimEnd('/') + "/";
            return new Uri(new Uri(root), relative);
        }

        private static void ApplyBearer(HttpRequestMessage request, string? apiKey)
        {
            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            }
        }

        /// <summary>
        /// Cloud media-library routes use <c>X-API-Key</c>; local assets API uses optional Bearer.
        /// </summary>
        private static void ApplyLibraryAuth(
            HttpRequestMessage request,
            string baseUrl,
            string? apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return;
            }

            if (ComfyEndpoint.IsCloudBase(baseUrl))
            {
                request.Headers.TryAddWithoutValidation("X-API-Key", apiKey);
                return;
            }

            ApplyBearer(request, apiKey);
        }

        private static async Task<string> SafeReadBodyAsync(
            HttpResponseMessage response,
            CancellationToken cancellationToken)
        {
            try
            {
                return await response.Content.ReadAsStringAsync(cancellationToken);
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private async Task<ComfyCloudBillingBalanceDto?> TryReadBillingBalanceAsync(
            Uri url,
            string apiKey,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("X-API-Key", apiKey);

            using var response = await _http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return ParseBillingBalance(body);
        }

        /// <summary>
        /// Comfy Cloud UI treats balance <c>*_micros</c> fields as <b>cents</b> and
        /// converts with 211 credits per USD (2.11 per cent). Some schemas also
        /// expose <c>credits_remaining</c> directly.
        /// </summary>
        private static ComfyCloudBillingBalanceDto? ParseBillingBalance(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return null;
            }

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            return ParseBalanceElement(root);
        }

        private static ComfyCloudBillingBalanceDto? ParseBalanceFromUsage(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return null;
            }

            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("summary", out var summary)
                || summary.ValueKind != JsonValueKind.Object
                || !summary.TryGetProperty("balance", out var balance)
                || balance.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return ParseBalanceElement(balance);
        }

        private static ComfyCloudBillingBalanceDto? ParseBalanceElement(JsonElement root)
        {
            if ((TryReadNumber(root, "credits_remaining", out var remainingDirect)
                || TryReadNumber(root, "creditsRemaining", out remainingDirect))
                && remainingDirect is double remaining)
            {
                TryReadNumber(root, "credits_used", out var used);
                TryReadNumber(root, "credits_total", out var total);
                return new ComfyCloudBillingBalanceDto
                {
                    CreditsRemaining = remaining,
                    CreditsUsed = used,
                    CreditsTotal = total,
                    Currency = ReadString(root, "currency") ?? "USD"
                };
            }

            // Prefer effective balance when present (total minus pending charges).
            double? cents = null;
            if (TryReadNumber(root, "effective_balance_micros", out var effective)
                || TryReadNumber(root, "effectiveBalanceMicros", out effective))
            {
                cents = effective;
            }
            else if (TryReadNumber(root, "amount_micros", out var amount)
                || TryReadNumber(root, "amountMicros", out amount)
                || TryReadNumber(root, "amount_cents", out amount)
                || TryReadNumber(root, "amountCents", out amount))
            {
                cents = amount;
            }

            if (cents is null)
            {
                return null;
            }

            double? prepaid = null;
            _ = TryReadNumber(root, "prepaid_balance_micros", out prepaid)
                || TryReadNumber(root, "prepaidBalanceMicros", out prepaid)
                || TryReadNumber(root, "prepaid_balance_cents", out prepaid);

            double? subscription = null;
            _ = TryReadNumber(root, "cloud_credit_balance_micros", out subscription)
                || TryReadNumber(root, "cloudCreditBalanceMicros", out subscription)
                || TryReadNumber(root, "cloud_credit_balance_cents", out subscription);

            return new ComfyCloudBillingBalanceDto
            {
                CreditsRemaining = CentsToCredits(cents.Value),
                PrepaidCredits = prepaid is null ? null : CentsToCredits(prepaid.Value),
                SubscriptionCredits = subscription is null ? null : CentsToCredits(subscription.Value),
                Currency = ReadString(root, "currency") ?? "USD"
            };
        }

        private static double? SumCreditsForJob(string body, string cloudJobId)
        {
            var map = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            MergeJobCreditsMap(map, body);
            return map.TryGetValue(cloudJobId, out var credits) ? credits : null;
        }

        private static Dictionary<string, double> BuildJobCreditsMap(string body)
        {
            var map = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            MergeJobCreditsMap(map, body);
            return map;
        }

        private static void MergeJobCreditsMap(Dictionary<string, double> map, string body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return;
            }

            using var doc = JsonDocument.Parse(body);
            if (!TryGetEventsArray(doc.RootElement, out var events))
            {
                return;
            }

            foreach (var entry in events.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (!IsUsageBillingEvent(entry))
                {
                    continue;
                }

                var jobId = ReadJobIdFromEvent(entry);
                if (string.IsNullOrWhiteSpace(jobId))
                {
                    continue;
                }

                var credits = ReadCreditsFromEvent(entry);
                if (credits is null || credits.Value < 0)
                {
                    // Matched job with only gpu_seconds (typical cloud_workflow_executed) —
                    // Cloud does not expose a credit amount; leave the map entry absent.
                    continue;
                }

                if (map.TryGetValue(jobId, out var existing))
                {
                    map[jobId] = existing + credits.Value;
                }
                else
                {
                    map[jobId] = credits.Value;
                }
            }
        }

        private static bool BillingEventsHasMorePages(string body, int currentPage)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return false;
            }

            try
            {
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                if (root.TryGetProperty("has_more", out var hasMore)
                    && (hasMore.ValueKind == JsonValueKind.True
                        || hasMore.ValueKind == JsonValueKind.False))
                {
                    return hasMore.GetBoolean();
                }

                if (TryReadNumber(root, "totalPages", out var totalPages)
                    || TryReadNumber(root, "total_pages", out totalPages))
                {
                    return totalPages is double pages && currentPage < pages;
                }

                if (!TryGetEventsArray(root, out var events))
                {
                    return false;
                }

                // Unknown pagination shape — stop if this page was empty or short.
                var count = events.GetArrayLength();
                return count >= 100;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        private static bool IsUsageBillingEvent(JsonElement entry)
        {
            var type = (ReadString(entry, "type")
                ?? ReadString(entry, "event_type")
                ?? ReadString(entry, "eventType")
                ?? string.Empty).Trim().ToLowerInvariant();

            if (string.IsNullOrEmpty(type))
            {
                // Untyped event with a job_id — treat as usage if credits are present.
                return true;
            }

            // Workspace history types (Comfy Cloud UI) + OpenAPI draft charge type.
            return type is "charge"
                or "api_node_usage"
                or "api_usage_completed"
                or "api_usage"
                or "api_usage_started"
                or "gpu_usage"
                or "cloud_workflow_executed"
                or "agent_usage"
                or "router_usage"
                or "usage";
        }

        private static bool TryGetEventsArray(JsonElement root, out JsonElement events)
        {
            if (root.TryGetProperty("events", out events) && events.ValueKind == JsonValueKind.Array)
            {
                return true;
            }

            events = default;
            return false;
        }

        private static string? ReadJobIdFromEvent(JsonElement entry)
        {
            var direct = ReadString(entry, "job_id")
                ?? ReadString(entry, "jobId")
                ?? ReadString(entry, "prompt_id")
                ?? ReadString(entry, "promptId");
            if (!string.IsNullOrWhiteSpace(direct))
            {
                return direct;
            }

            if (entry.TryGetProperty("params", out var parameters)
                && parameters.ValueKind == JsonValueKind.Object)
            {
                var nested = ReadString(parameters, "job_id")
                    ?? ReadString(parameters, "jobId")
                    ?? ReadString(parameters, "prompt_id")
                    ?? ReadString(parameters, "promptId");
                if (!string.IsNullOrWhiteSpace(nested))
                {
                    return nested;
                }
            }

            // event_id often embeds the job UUID, e.g. cloud_workflow_{uuid}.
            var eventId = ReadString(entry, "event_id")
                ?? ReadString(entry, "eventId")
                ?? ReadString(entry, "id");
            return TryParseJobIdFromEventId(eventId);
        }

        private static string? TryParseJobIdFromEventId(string? eventId)
        {
            if (string.IsNullOrWhiteSpace(eventId))
            {
                return null;
            }

            // Prefer an explicit UUID suffix after the last underscore.
            var lastUnderscore = eventId.LastIndexOf('_');
            if (lastUnderscore >= 0 && lastUnderscore + 1 < eventId.Length)
            {
                var suffix = eventId[(lastUnderscore + 1)..];
                if (Guid.TryParse(suffix, out _))
                {
                    return suffix;
                }
            }

            return Guid.TryParse(eventId, out _) ? eventId : null;
        }

        private static double? ReadCreditsFromEvent(JsonElement entry)
        {
            // Prefer explicit credit counts (API-node / partner usage).
            if (TryReadNumber(entry, "credits_used", out var credits)
                || TryReadNumber(entry, "creditsUsed", out credits)
                || TryReadNumber(entry, "credits", out credits))
            {
                return credits;
            }

            // Workspace billing fixtures: charge_micro_usd → credits (211 / USD).
            if (TryReadNumber(entry, "charge_micro_usd", out var microUsd)
                || TryReadNumber(entry, "chargeMicroUsd", out microUsd))
            {
                return microUsd is null ? null : MicroUsdToCredits(microUsd.Value);
            }

            // OpenAPI draft BillingEvent.amount is already in credits (top-level).
            if (TryReadNumber(entry, "amount", out credits))
            {
                return credits;
            }

            if (entry.TryGetProperty("params", out var parameters)
                && parameters.ValueKind == JsonValueKind.Object)
            {
                if (TryReadNumber(parameters, "credits_used", out credits)
                    || TryReadNumber(parameters, "creditsUsed", out credits)
                    || TryReadNumber(parameters, "credits", out credits))
                {
                    return credits;
                }

                if (TryReadNumber(parameters, "charge_micro_usd", out microUsd)
                    || TryReadNumber(parameters, "chargeMicroUsd", out microUsd))
                {
                    return microUsd is null ? null : MicroUsdToCredits(microUsd.Value);
                }

                if (TryReadNumber(parameters, "amount_cents", out var amountCents)
                    || TryReadNumber(parameters, "charge_cents", out amountCents))
                {
                    return amountCents is null ? null : CentsToCredits(amountCents.Value);
                }

                // params.amount on customer/workspace usage events is USD cents, not credits.
                if (TryReadNumber(parameters, "amount", out var amount))
                {
                    return amount is null ? null : CentsToCredits(amount.Value);
                }
            }

            // gpu_seconds alone is not a credit amount — Cloud rates GPU runs at invoice level.
            return null;
        }

        /// <summary>211 Comfy credits per USD → 2.11 credits per cent.</summary>
        private static double CentsToCredits(double cents)
            => Math.Round(cents * 2.11, MidpointRounding.AwayFromZero);

        /// <summary>1 micro-USD = 1/1_000_000 USD; 211 credits per USD.</summary>
        private static double MicroUsdToCredits(double microUsd)
            => Math.Round(microUsd / 1_000_000d * 211d, MidpointRounding.AwayFromZero);

        private static bool TryReadNumber(JsonElement root, string name, out double? value)
        {
            value = null;
            if (!root.TryGetProperty(name, out var prop))
            {
                return false;
            }

            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDouble(out var number))
            {
                value = number;
                return true;
            }

            if (prop.ValueKind == JsonValueKind.String
                && double.TryParse(prop.GetString(), out var parsed))
            {
                value = parsed;
                return true;
            }

            return false;
        }

        private static string? ReadString(JsonElement root, string name)
        {
            if (!root.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            var text = prop.GetString();
            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }

        private ServerException MapHttpError(HttpStatusCode status, string body, string fallback)
        {
            var detail = ExtractErrorMessage(body) ?? fallback;
            _logger.LogWarning(
                "Comfy API HTTP {Status}: {Detail}",
                (int)status,
                detail);

            var code = status switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                    => ErrorCode.ComfyCloudApiKeyInvalid,
                HttpStatusCode.PaymentRequired
                    => ErrorCode.ComfyCloudRequestFailed,
                HttpStatusCode.TooManyRequests
                    => ErrorCode.ComfyCloudRequestFailed,
                _ => ErrorCode.ComfyCloudRequestFailed
            };

            var httpStatus = status switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => StatusCodes.Status401Unauthorized,
                HttpStatusCode.PaymentRequired => StatusCodes.Status402PaymentRequired,
                HttpStatusCode.TooManyRequests => StatusCodes.Status429TooManyRequests,
                HttpStatusCode.NotFound => StatusCodes.Status404NotFound,
                _ when (int)status >= 400 && (int)status < 500 => StatusCodes.Status400BadRequest,
                _ => StatusCodes.Status502BadGateway
            };

            if ((int)status == 402)
            {
                detail = string.IsNullOrWhiteSpace(detail) || detail == fallback
                    ? "Comfy Cloud credits are insufficient."
                    : detail;
            }

            return new ServerException(code, detail, httpStatus);
        }

        private static string? ExtractErrorMessage(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return null;
            }

            try
            {
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                if (root.TryGetProperty("message", out var message) &&
                    message.ValueKind == JsonValueKind.String)
                {
                    return message.GetString();
                }

                if (root.TryGetProperty("error", out var error))
                {
                    if (error.ValueKind == JsonValueKind.String)
                    {
                        return error.GetString();
                    }

                    if (error.ValueKind == JsonValueKind.Object &&
                        error.TryGetProperty("message", out var nested) &&
                        nested.ValueKind == JsonValueKind.String)
                    {
                        return nested.GetString();
                    }
                }

                if (root.TryGetProperty("detail", out var detail) &&
                    detail.ValueKind == JsonValueKind.String)
                {
                    return detail.GetString();
                }
            }
            catch (JsonException)
            {
                // Not JSON — use a short raw snippet.
            }

            var trimmed = body.Trim();
            if (trimmed.Length > 180)
            {
                trimmed = trimmed[..177] + "...";
            }

            return trimmed;
        }
    }

    /// <summary>Shared helpers for resolving Cloud vs local Comfy API endpoints.</summary>
    internal static class ComfyEndpoint
    {
        public static bool IsCloudBase(string? baseUrl)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                return true;
            }

            if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri))
            {
                return false;
            }

            return string.Equals(uri.Host, "cloud.comfy.org", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsLocalBase(string? baseUrl)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                return false;
            }

            if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri))
            {
                return false;
            }

            return uri.IsLoopback;
        }

        public static bool RequiresApiKey(string? baseUrl)
            => !IsLocalBase(baseUrl);

        public static string NormalizeBaseUrl(string? baseUrl, string fallback)
        {
            var trimmed = (baseUrl ?? string.Empty).Trim().TrimEnd('/');
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return fallback.Trim().TrimEnd('/');
            }

            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Base URL must be an absolute http(s) URL.",
                    StatusCodes.Status400BadRequest);
            }

            return trimmed;
        }
    }

    /// <summary>Normalized Cloud billing balance (credits, not cents).</summary>
    public sealed class ComfyCloudBillingBalanceDto
    {
        public double CreditsRemaining { get; set; }
        public double? CreditsUsed { get; set; }
        public double? CreditsTotal { get; set; }
        public double? PrepaidCredits { get; set; }
        public double? SubscriptionCredits { get; set; }
        public string? Currency { get; set; }
    }

    public sealed class ComfyCloudJobDto
    {
        public string? Id { get; set; }
        public string? Status { get; set; }
        public ComfyCloudProgressDto? Progress { get; set; }
        public List<ComfyCloudOutputDto>? Outputs { get; set; }
        public ComfyCloudErrorDto? Error { get; set; }
    }

    /// <summary>
    /// Cloud <c>progress</c> object from <c>GET /api/v2/jobs/{id}</c> (snake_case wire).
    /// </summary>
    public sealed class ComfyCloudProgressDto
    {
        public double? Value { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("nodes_done")]
        public int? NodesDone { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("nodes_total")]
        public int? NodesTotal { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("current_node")]
        public string? CurrentNode { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("current_node_class")]
        public string? CurrentNodeClass { get; set; }

        public int? Step { get; set; }
        public int? Steps { get; set; }
        public string? Message { get; set; }
    }

    public sealed class ComfyCloudOutputDto
    {
        [System.Text.Json.Serialization.JsonPropertyName("node_id")]
        public string? NodeId { get; set; }

        public string? Name { get; set; }
        public string? Type { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("content_type")]
        public string? ContentType { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("size_bytes")]
        public long? SizeBytes { get; set; }

        public string? Id { get; set; }
        public string? Hash { get; set; }
        public string? Url { get; set; }
    }

    public sealed class ComfyCloudErrorDto
    {
        public string? Message { get; set; }
        public string? Type { get; set; }
    }

    public sealed class ComfyCloudJobWorkflowDto
    {
        public JsonElement Workflow { get; set; }
        public string? Format { get; set; }
    }

    /// <summary>Response from <c>POST /api/v2/assets</c> (snake_case wire fields).</summary>
    public sealed class ComfyCloudUploadedAssetDto
    {
        public string? Id { get; set; }
        public string? Hash { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("file_path")]
        public string? FilePath { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("content_type")]
        public string? ContentType { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("size_bytes")]
        public long? SizeBytes { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("created_new")]
        public bool? CreatedNew { get; set; }
    }

    /// <summary>
    /// Response from media-library <c>POST /api/assets</c> (Imported tab / <c>input</c> tag).
    /// Cloud/OSS may return hash as <c>asset_hash</c> and/or <c>hash</c>.
    /// </summary>
    public sealed class ComfyLibraryAssetDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public long? Size { get; set; }

        /// <summary>Wire field <c>hash</c> (OSS often mirrors <c>asset_hash</c>).</summary>
        public string? Hash { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("asset_hash")]
        public string? AssetHash { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("mime_type")]
        public string? MimeType { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("created_new")]
        public bool? CreatedNew { get; set; }

        public List<string>? Tags { get; set; }

        public string? ResolvedHash =>
            !string.IsNullOrWhiteSpace(AssetHash) ? AssetHash
            : !string.IsNullOrWhiteSpace(Hash) ? Hash
            : null;
    }
}
