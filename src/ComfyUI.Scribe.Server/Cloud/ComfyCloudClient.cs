using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace ComfyUI.Scribe.Server
{
    /// <summary>
    /// Server-side HTTP client for Comfy Cloud. The API key never leaves the Scribe process.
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

        public async Task TestConnectionAsync(string apiKey, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Combine("api/user"));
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

        public async Task<ComfyCloudJobDto> SubmitJobAsync(
            string apiKey,
            JsonElement workflow,
            string? idempotencyKey,
            CancellationToken cancellationToken)
        {
            using var doc = JsonDocument.Parse(
                JsonSerializer.Serialize(new { workflow }));
            using var content = new StringContent(
                doc.RootElement.GetRawText(),
                Encoding.UTF8,
                "application/json");

            using var request = new HttpRequestMessage(HttpMethod.Post, Combine("api/v2/jobs"))
            {
                Content = content
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            if (!string.IsNullOrWhiteSpace(idempotencyKey))
            {
                request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
            }

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.StatusCode != HttpStatusCode.Created && !response.IsSuccessStatusCode)
            {
                throw MapHttpError(response.StatusCode, body, "Comfy Cloud rejected the job.");
            }

            var job = JsonSerializer.Deserialize<ComfyCloudJobDto>(body, JsonOptions)
                ?? throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy Cloud returned an empty job response.",
                    StatusCodes.Status502BadGateway);

            if (string.IsNullOrWhiteSpace(job.Id))
            {
                throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy Cloud did not return a job id.",
                    StatusCodes.Status502BadGateway);
            }

            return job;
        }

        public async Task<ComfyCloudJobDto> GetJobAsync(
            string apiKey,
            string cloudJobId,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                Combine($"api/v2/jobs/{Uri.EscapeDataString(cloudJobId)}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw MapHttpError(response.StatusCode, body, "Could not read Comfy Cloud job status.");
            }

            var job = JsonSerializer.Deserialize<ComfyCloudJobDto>(body, JsonOptions)
                ?? throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy Cloud returned an empty job status.",
                    StatusCodes.Status502BadGateway);

            return job;
        }

        /// <summary>
        /// Recover the workflow behind a Cloud job.
        /// API-submitted jobs return <c>format: api</c> (Prompt graph).
        /// Editor-pinned jobs may return <c>format: save</c> (UI Workflow).
        /// </summary>
        public async Task<ComfyCloudJobWorkflowDto> GetJobWorkflowAsync(
            string apiKey,
            string cloudJobId,
            CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                Combine($"api/v2/jobs/{Uri.EscapeDataString(cloudJobId)}/workflow"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw MapHttpError(response.StatusCode, body, "Could not read Comfy Cloud job workflow.");
            }

            var payload = JsonSerializer.Deserialize<ComfyCloudJobWorkflowDto>(body, JsonOptions)
                ?? throw new ServerException(
                    ErrorCode.ComfyCloudRequestFailed,
                    "Comfy Cloud returned an empty workflow payload.",
                    StatusCodes.Status502BadGateway);

            return payload;
        }

        public async Task<(byte[] Bytes, string? ContentType)> DownloadAssetContentAsync(
            string apiKey,
            string assetId,
            string? preferredUrl,
            CancellationToken cancellationToken)
        {
            // Prefer the authenticated content endpoint; Cloud answers 302 to a signed URL.
            var contentPath = Combine($"api/v2/assets/{Uri.EscapeDataString(assetId)}/content");
            using var request = new HttpRequestMessage(HttpMethod.Get, contentPath);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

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
                    throw MapHttpError(signed.StatusCode, failBody, "Could not download Comfy Cloud output.");
                }

                var signedBytes = await signed.Content.ReadAsByteArrayAsync(cancellationToken);
                return (signedBytes, signed.Content.Headers.ContentType?.MediaType);
            }

            if (!response.IsSuccessStatusCode)
            {
                var body = await SafeReadBodyAsync(response, cancellationToken);
                throw MapHttpError(response.StatusCode, body, "Could not download Comfy Cloud output.");
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return (bytes, response.Content.Headers.ContentType?.MediaType);
        }

        private Uri Combine(string relative)
        {
            var baseUrl = (_options.BaseUrl ?? "https://cloud.comfy.org").TrimEnd('/') + "/";
            return new Uri(new Uri(baseUrl), relative);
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
                "Comfy Cloud HTTP {Status}: {Detail}",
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
}
