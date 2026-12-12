using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Scribe.Server
{
    public sealed class CivitAiClient
    {
        public const string PublicApiBase = "https://civitai.com/api/v1";
        public const string RedApiBase = "https://civitai.red/api/v1";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString
        };

        private readonly HttpClient _http;
        private readonly ILogger<CivitAiClient> _logger;

        public CivitAiClient(HttpClient http, ILogger<CivitAiClient> logger)
        {
            _http = http;
            _logger = logger;
        }

        public async Task<CivitAiModelFetch> GetModelAsync(
            long modelId,
            string apiBase,
            string? apiKey,
            CancellationToken cancellationToken)
        {
            var url = $"{apiBase.TrimEnd('/')}/models/{modelId}";
            using var request = BuildRequest(HttpMethod.Get, url, apiKey);
            using var response = await _http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new ServerException(
                    ErrorCode.CivitAiModelNotFound,
                    $"No CivitAI model with id {modelId}.",
                    StatusCodes.Status404NotFound);
            }

            if (!response.IsSuccessStatusCode)
            {
                var body = await SafeReadBodyAsync(response, cancellationToken);
                _logger.LogWarning(
                    "CivitAI GET {Url} failed with {Status}: {Body}",
                    url,
                    (int)response.StatusCode,
                    Truncate(body));
                throw new ServerException(
                    ErrorCode.CivitAiFetchFailed,
                    $"CivitAI request failed ({(int)response.StatusCode}).",
                    StatusCodes.Status502BadGateway);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            // One parse: keep raw for DB, DTO for mapping, version slices without Root.Clone().
            var rawJson = document.RootElement.GetRawText();
            var model = JsonSerializer.Deserialize<CivitAiModelDto>(rawJson, JsonOptions);
            if (model is null || model.Id <= 0)
            {
                throw new ServerException(
                    ErrorCode.CivitAiFetchFailed,
                    "CivitAI returned an empty model payload.",
                    StatusCodes.Status502BadGateway);
            }

            var versionPayloads = ExtractVersionPayloads(document.RootElement);
            return new CivitAiModelFetch(model, rawJson, versionPayloads);
        }

        public async Task<CivitAiModelVersionDto> GetModelVersionAsync(
            long versionId,
            string apiBase,
            string? apiKey,
            CancellationToken cancellationToken)
        {
            var url = $"{apiBase.TrimEnd('/')}/model-versions/{versionId}";
            using var request = BuildRequest(HttpMethod.Get, url, apiKey);
            using var response = await _http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new ServerException(
                    ErrorCode.CivitAiModelNotFound,
                    $"No CivitAI model version with id {versionId}.",
                    StatusCodes.Status404NotFound);
            }

            if (!response.IsSuccessStatusCode)
            {
                var body = await SafeReadBodyAsync(response, cancellationToken);
                _logger.LogWarning(
                    "CivitAI GET {Url} failed with {Status}: {Body}",
                    url,
                    (int)response.StatusCode,
                    Truncate(body));
                throw new ServerException(
                    ErrorCode.CivitAiFetchFailed,
                    $"CivitAI request failed ({(int)response.StatusCode}).",
                    StatusCodes.Status502BadGateway);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var version = await JsonSerializer.DeserializeAsync<CivitAiModelVersionDto>(
                stream,
                JsonOptions,
                cancellationToken);
            if (version is null || version.Id <= 0)
            {
                throw new ServerException(
                    ErrorCode.CivitAiFetchFailed,
                    "CivitAI returned an empty model-version payload.",
                    StatusCodes.Status502BadGateway);
            }

            return version;
        }

        public async Task<Stream?> TryDownloadImageAsync(
            string imageUrl,
            string? apiKey,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(imageUrl)
                || !Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                return null;
            }

            using var request = BuildRequest(HttpMethod.Get, imageUrl, apiKey);
            var response = await _http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "CivitAI image download failed ({Status}) for {Url}",
                    (int)response.StatusCode,
                    imageUrl);
                response.Dispose();
                return null;
            }

            var contentType = response.Content.Headers.ContentType?.MediaType ?? "";
            if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(contentType))
            {
                // Some CDNs omit/odd types; still try ImageSharp identify later.
                _logger.LogDebug(
                    "CivitAI image Content-Type was {ContentType} for {Url}",
                    contentType,
                    imageUrl);
            }

            const long maxImageBytes = 40L * 1024 * 1024;
            var contentLength = response.Content.Headers.ContentLength;
            if (contentLength is > maxImageBytes)
            {
                _logger.LogWarning(
                    "CivitAI image too large ({Bytes} bytes) for {Url}",
                    contentLength.Value,
                    imageUrl);
                response.Dispose();
                return null;
            }

            var memory = new MemoryStream();
            try
            {
                await using var network = await response.Content.ReadAsStreamAsync(cancellationToken);
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await network.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
                {
                    total += read;
                    if (total > maxImageBytes)
                    {
                        _logger.LogWarning(
                            "CivitAI image exceeded {Max} bytes for {Url}",
                            maxImageBytes,
                            imageUrl);
                        await memory.DisposeAsync();
                        return null;
                    }

                    await memory.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }

                memory.Position = 0;
                return memory;
            }
            catch
            {
                await memory.DisposeAsync();
                throw;
            }
            finally
            {
                response.Dispose();
            }
        }

        private static IReadOnlyDictionary<long, string> ExtractVersionPayloads(JsonElement root)
        {
            var map = new Dictionary<long, string>();
            if (!root.TryGetProperty("modelVersions", out var versions)
                || versions.ValueKind != JsonValueKind.Array)
            {
                return map;
            }

            foreach (var entry in versions.EnumerateArray())
            {
                if (!entry.TryGetProperty("id", out var idEl)
                    || !idEl.TryGetInt64(out var id)
                    || id <= 0)
                {
                    continue;
                }

                map[id] = entry.GetRawText();
            }

            return map;
        }

        private static HttpRequestMessage BuildRequest(HttpMethod method, string url, string? apiKey)
        {
            var request = new HttpRequestMessage(method, url);
            request.Headers.TryAddWithoutValidation("Accept", "application/json,image/*,*/*");
            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + apiKey.Trim());
            }

            return request;
        }

        private static async Task<string> SafeReadBodyAsync(
            HttpResponseMessage response,
            CancellationToken cancellationToken)
        {
            try
            {
                return await response.Content.ReadAsStringAsync(cancellationToken);
            }
            catch
            {
                return "";
            }
        }

        private static string Truncate(string? value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "";
            }

            return value.Length <= 300 ? value : value[..300] + "…";
        }
    }

    public sealed record CivitAiModelFetch(
        CivitAiModelDto Model,
        string RawJson,
        IReadOnlyDictionary<long, string> VersionPayloads);

    public sealed class CivitAiModelDto
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? Type { get; set; }
        public bool Nsfw { get; set; }
        public List<CivitAiModelVersionDto>? ModelVersions { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtensionData { get; set; }
    }

    public sealed class CivitAiModelVersionDto
    {
        public long Id { get; set; }
        public long ModelId { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? BaseModel { get; set; }
        public string? PublishedAt { get; set; }
        public string? DownloadUrl { get; set; }
        public List<string>? TrainedWords { get; set; }
        public List<CivitAiFileDto>? Files { get; set; }
        public List<CivitAiImageDto>? Images { get; set; }
        public CivitAiNestedModelDto? Model { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtensionData { get; set; }
    }

    public sealed class CivitAiNestedModelDto
    {
        public string? Name { get; set; }
        public string? Type { get; set; }
        public bool Nsfw { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtensionData { get; set; }
    }

    public sealed class CivitAiFileDto
    {
        public long? Id { get; set; }
        public string? Name { get; set; }
        public string? Type { get; set; }
        public double? SizeKB { get; set; }
        public bool Primary { get; set; }
        public string? DownloadUrl { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtensionData { get; set; }
    }

    public sealed class CivitAiImageDto
    {
        public string? Url { get; set; }
        public string? Type { get; set; }
        public int? NsfwLevel { get; set; }
        public int? Width { get; set; }
        public int? Height { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtensionData { get; set; }
    }
}
