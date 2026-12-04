using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace ComfyUI.Scribe.Server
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
        /// Upload into the Comfy Media Assets library (<c>POST /api/assets</c>) so the
        /// file appears under the <b>Imported</b> tab (<c>include_tags=input</c>).
        /// First tag must be <c>input</c> (destination role). Auth: Cloud uses
        /// <c>X-API-Key</c>; local <c>--enable-assets</c> accepts optional Bearer.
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

            var mime = string.IsNullOrWhiteSpace(contentType)
                ? "application/octet-stream"
                : contentType.Trim();
            var name = string.IsNullOrWhiteSpace(fileName)
                ? "asset.bin"
                : Path.GetFileName(fileName.Trim());
            if (string.IsNullOrWhiteSpace(name) || name is "." or "..")
            {
                name = "asset.bin";
            }

            // Frontend sends tags as a JSON array string; first tag must be input|output|models.
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(name), "name");
            form.Add(new StringContent(mime), "mime_type");
            form.Add(new StringContent("[\"input\"]"), "tags");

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

            var uploaded = JsonSerializer.Deserialize<ComfyLibraryAssetDto>(body, JsonOptions)
                ?? throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy API returned an empty library asset response.",
                    StatusCodes.Status502BadGateway);

            if (string.IsNullOrWhiteSpace(uploaded.Id))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy API did not return a library asset id.",
                    StatusCodes.Status502BadGateway);
            }

            if (string.IsNullOrWhiteSpace(uploaded.Name))
            {
                uploaded.Name = name;
            }

            // Fresh create with destination tag input → already Imported.
            if (uploaded.CreatedNew == true && HasInputTag(uploaded.Tags))
            {
                return uploaded;
            }

            if (HasInputTag(uploaded.Tags))
            {
                return uploaded;
            }

            // Cloud hash-dedupe (created_new=false) returns the existing record and
            // ignores multipart tags. Category tag "input" is reserved — cannot
            // POST /api/assets/{id}/tags. Mint a new Imported reference via from-hash.
            var hash = uploaded.ResolvedHash;
            if (string.IsNullOrWhiteSpace(hash))
            {
                var detail = await GetLibraryAssetAsync(
                    baseUrl, apiKey, uploaded.Id!, cancellationToken);
                hash = detail?.ResolvedHash;
                if (detail is not null && HasInputTag(detail.Tags))
                {
                    return detail;
                }
            }

            if (string.IsNullOrWhiteSpace(hash))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy returned an existing asset without a hash, so an Imported (input) reference could not be created.",
                    StatusCodes.Status502BadGateway);
            }

            _logger.LogInformation(
                "Comfy library upload deduped without input tag; creating from-hash reference ({Hash}, name {Name}).",
                hash,
                name);

            return await CreateLibraryAssetFromHashAsync(
                baseUrl,
                apiKey,
                hash,
                name,
                mime,
                cancellationToken);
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
        /// <c>POST /api/assets/from-hash</c> — new Media Assets reference with
        /// category tag <c>input</c> (Imported), without re-uploading bytes.
        /// </summary>
        public async Task<ComfyLibraryAssetDto> CreateLibraryAssetFromHashAsync(
            string baseUrl,
            string? apiKey,
            string hash,
            string fileName,
            string contentType,
            CancellationToken cancellationToken)
        {
            var name = string.IsNullOrWhiteSpace(fileName)
                ? "asset.bin"
                : Path.GetFileName(fileName.Trim());
            if (string.IsNullOrWhiteSpace(name) || name is "." or "..")
            {
                name = "asset.bin";
            }

            var mime = string.IsNullOrWhiteSpace(contentType)
                ? "application/octet-stream"
                : contentType.Trim();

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

            var created = JsonSerializer.Deserialize<ComfyLibraryAssetDto>(body, JsonOptions)
                ?? throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy API returned an empty from-hash response.",
                    StatusCodes.Status502BadGateway);

            if (string.IsNullOrWhiteSpace(created.Id))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy from-hash did not return an asset id.",
                    StatusCodes.Status502BadGateway);
            }

            if (string.IsNullOrWhiteSpace(created.Name))
            {
                created.Name = name;
            }

            if (!HasInputTag(created.Tags))
            {
                created.Tags = [.. (created.Tags ?? []), "input"];
            }

            return created;
        }

        private static bool HasInputTag(IReadOnlyList<string>? tags)
        {
            if (tags is null || tags.Count == 0)
            {
                return false;
            }

            return tags.Any(t => string.Equals(t, "input", StringComparison.OrdinalIgnoreCase));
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

    public sealed class ComfyCloudJobDto
    {
        public string? Id { get; set; }
        public string? Status { get; set; }
        public ComfyCloudProgressDto? Progress { get; set; }
        public List<ComfyCloudOutputDto>? Outputs { get; set; }
        public ComfyCloudErrorDto? Error { get; set; }
    }

    public sealed class ComfyCloudProgressDto
    {
        public double? Value { get; set; }
        public int? NodesDone { get; set; }
        public int? NodesTotal { get; set; }
        public string? Message { get; set; }
        public string? CurrentNodeClass { get; set; }
    }

    public sealed class ComfyCloudOutputDto
    {
        public string? NodeId { get; set; }
        public string? Name { get; set; }
        public string? Type { get; set; }
        public string? ContentType { get; set; }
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
