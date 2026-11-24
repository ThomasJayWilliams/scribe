using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using ComfyUI.Scribe.Server.Models;
using Microsoft.AspNetCore.WebUtilities;

namespace ComfyUI.Scribe.Server.Media;

public sealed class CivitaiClient : IDisposable
{
    public const long MaxImageBytes = 32L * 1024L * 1024L;

    private const int NameLimit = 500;
    private const int BaseModelLimit = 200;
    private const int PromptLimit = 20000;
    private const int CommentLimit = 20000;
    private const int JsonLimit = 20 * 1024 * 1024;
    private const int TokenLimit = 500;

    private static readonly Regex Anchor = new("<a\\b[^>]*>.*?</a>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Breaks = new("<br\\s*/?>|</p>|</div>|</li>|</h[1-6]>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Tags = new("<[^>]+>", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Urls = new("\\b(?:https?://|www\\.)\\S+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Space = new("\\s+", RegexOptions.Compiled);

    private readonly HttpClient _http;

    public CivitaiClient()
    {
        _http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ComfyUI-Scribe", "1"));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public static bool TryReadStoredIds(string? raw, out long? modelId, out long? versionId)
    {
        modelId = null;
        versionId = null;
        if (!TryParseLink(raw, out var link, out _))
            return false;

        modelId = link.ModelId;
        versionId = link.VersionId;
        return modelId is not null || versionId is not null;
    }

    public async Task<(CivitaiPreview? Preview, string? Error)> PreviewAsync(string? rawUrl, string? token, CancellationToken cancellationToken)
    {
        if (!TryParseLink(rawUrl, out var link, out var parseError))
            return (null, parseError);
        if (!TryToken(token, out var apiToken, out var tokenError))
            return (null, tokenError);

        JsonDocument? modelDocument = null;
        JsonDocument? versionDocument = null;
        try
        {
            long modelId;
            if (link.VersionId is long statedVersion)
            {
                var versionRead = await GetJsonAsync(link.Origin + "/api/v1/model-versions/" + statedVersion.ToString(System.Globalization.CultureInfo.InvariantCulture), apiToken, cancellationToken);
                if (versionRead.Error is not null)
                    return (null, versionRead.Error);

                versionDocument = versionRead.Document;
                if (!TryLong(versionDocument!.RootElement, "modelId", out var ownerId))
                    return (null, "CivitAI could not find that model.");

                if (link.ModelId is long stated && stated != ownerId)
                    return (null, "That version does not belong to this model.");

                modelId = ownerId;
            }
            else if (link.ModelId is long statedModel)
            {
                modelId = statedModel;
            }
            else
            {
                return (null, "Only LoRA and Model links are accepted.");
            }

            var modelRead = await GetJsonAsync(link.Origin + "/api/v1/models/" + modelId.ToString(System.Globalization.CultureInfo.InvariantCulture), apiToken, cancellationToken);
            if (modelRead.Error is not null)
                return (null, modelRead.Error);

            modelDocument = modelRead.Document;
            var model = modelDocument!.RootElement;
            if (TryLong(model, "id", out var documentModelId))
                modelId = documentModelId;

            var type = Text(model, "type");
            if (type.Length == 0
                && model.TryGetProperty("modelVersions", out var typedVersions)
                && typedVersions.ValueKind == JsonValueKind.Array
                && typedVersions.GetArrayLength() > 0
                && typedVersions[0].TryGetProperty("model", out var versionModel))
            {
                type = Text(versionModel, "type");
            }

            var kind = MapKind(type);
            if (kind.Length == 0)
                return (null, "Only LoRA and Model links are accepted.");

            var displayName = Text(model, "name");
            if (displayName.Length == 0)
                return (null, "That model has no name.");
            if (displayName.Length > NameLimit)
                return (null, "Display name and filename must be 500 characters or fewer.");

            if (!model.TryGetProperty("modelVersions", out var versions) || versions.ValueKind != JsonValueKind.Array)
                return (null, "That version has no model file.");

            var nsfw = Bool(model, "nsfw");
            var kept = new List<CivitaiVersionPreview>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ids = new HashSet<long>();
            foreach (var version in versions.EnumerateArray())
            {
                if (!TryModelFile(version, out var filename))
                    continue;
                if (filename.Length > NameLimit)
                    return (null, "Display name and filename must be 500 characters or fewer.");
                if (!names.Add(filename))
                    return (null, "Two versions use the same filename.");
                if (!TryLong(version, "id", out var versionId))
                    return (null, "CivitAI could not find that model.");
                if (!ids.Add(versionId))
                    return (null, "CivitAI returned the same version twice.");

                var versionName = Text(version, "name");
                if (versionName.Length == 0)
                    versionName = "Version";
                if (versionName.Length > NameLimit)
                    versionName = versionName[..NameLimit];

                var baseModel = Text(version, "baseModel");
                if (baseModel.Length > BaseModelLimit)
                    baseModel = baseModel[..BaseModelLimit];

                var prompt = kind == "lora" ? JoinWords(version) : "";
                if (prompt.Length > PromptLimit)
                    prompt = prompt[..PromptLimit];

                kept.Add(new CivitaiVersionPreview(
                    versionId,
                    versionName,
                    filename,
                    prompt,
                    baseModel,
                    VersionPage(link.Origin, modelId, versionId, link.Slug),
                    PlainComment(Text(version, "description")),
                    FirstImage(version),
                    nsfw));
            }

            if (kept.Count == 0)
                return (null, "That version has no model file.");

            return (new CivitaiPreview(kind, modelId, displayName, nsfw, kept), null);
        }
        finally
        {
            modelDocument?.Dispose();
            versionDocument?.Dispose();
        }
    }

    public async Task<CivitaiImage?> DownloadImageAsync(string? rawUrl, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(rawUrl?.Trim(), UriKind.Absolute, out var uri) || !IsImageHost(uri))
            return null;

        for (var hop = 0; hop < 4; hop++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Accept.Clear();
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("image/*"));
            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            }
            catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException) && !cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            using (response)
            {
                if (IsRedirect(response.StatusCode))
                {
                    var next = response.Headers.Location;
                    if (next is null)
                        return null;
                    if (!next.IsAbsoluteUri)
                        next = new Uri(uri, next);
                    if (!IsImageHost(next))
                        return null;
                    uri = next;
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                    return null;
                if (response.Content.Headers.ContentLength is > MaxImageBytes)
                    return null;

                var declared = response.Content.Headers.ContentType?.MediaType ?? "";
                if (!declared.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                    return null;

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var buffer = new MemoryStream();
                var chunk = new byte[81920];
                while (true)
                {
                    var read = await stream.ReadAsync(chunk, cancellationToken);
                    if (read == 0)
                        break;
                    if (buffer.Length + read > MaxImageBytes)
                        return null;
                    buffer.Write(chunk, 0, read);
                }

                var content = buffer.ToArray();
                if (content.Length == 0 || !MediaInspector.IsImage(declared, content))
                    return null;

                return new CivitaiImage(content, declared);
            }
        }

        return null;
    }

    public void Dispose()
    {
        _http.Dispose();
    }

    private async Task<(JsonDocument? Document, string? Error)> GetJsonAsync(string url, string? token, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception ex) when ((ex is HttpRequestException || ex is TaskCanceledException) && !cancellationToken.IsCancellationRequested)
        {
            return (null, "CivitAI could not be reached.");
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return (null, string.IsNullOrEmpty(token) ? "This model requires an API key." : "CivitAI rejected the API key.");
            if (response.StatusCode == HttpStatusCode.NotFound)
                return (null, "CivitAI could not find that model.");
            if (!response.IsSuccessStatusCode)
                return (null, "CivitAI could not be reached.");
            if (response.Content.Headers.ContentLength is > JsonLimit)
                return (null, "CivitAI could not be reached.");

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            while (true)
            {
                var read = await stream.ReadAsync(chunk, cancellationToken);
                if (read == 0)
                    break;
                if (buffer.Length + read > JsonLimit)
                    return (null, "CivitAI could not be reached.");
                buffer.Write(chunk, 0, read);
            }

            try
            {
                return (JsonDocument.Parse(buffer.ToArray()), null);
            }
            catch (JsonException)
            {
                return (null, "CivitAI could not be reached.");
            }
        }
    }

    private static bool TryParseLink(string? raw, out CivitaiLink link, out string? error)
    {
        link = default;
        error = null;
        var text = raw?.Trim() ?? "";
        if (text.Length == 0)
        {
            error = "Enter a link.";
            return false;
        }

        if (text.Length > DownloadUrls.Limit || !DownloadUrls.TryNormalize(text, out var url, out error))
        {
            error = "Only LoRA and Model links are accepted.";
            return false;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !string.IsNullOrEmpty(uri.UserInfo) || !IsCivitaiHost(uri.Host))
        {
            error = "Only LoRA and Model links are accepted.";
            return false;
        }

        var parts = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        long? modelId = null;
        long? versionId = null;
        string? slug = null;
        if (parts.Length is 2 or 3 && parts[0].Equals("models", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryId(parts[1], out var id))
            {
                error = "Only LoRA and Model links are accepted.";
                return false;
            }

            modelId = id;
            if (parts.Length == 3)
                slug = CleanSlug(parts[2]);
        }
        else if (parts.Length == 4
            && parts[0].Equals("api", StringComparison.OrdinalIgnoreCase)
            && parts[1].Equals("download", StringComparison.OrdinalIgnoreCase)
            && parts[2].Equals("models", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryId(parts[3], out var id))
            {
                error = "Only LoRA and Model links are accepted.";
                return false;
            }

            versionId = id;
        }
        else
        {
            error = "Only LoRA and Model links are accepted.";
            return false;
        }

        if (QueryHelpers.ParseQuery(uri.Query).TryGetValue("modelVersionId", out var stated) && stated.Count > 0 && stated.ToString().Length > 0)
        {
            if (!TryId(stated.ToString(), out var queryId))
            {
                error = "Only LoRA and Model links are accepted.";
                return false;
            }

            if (versionId is long existing && existing != queryId)
            {
                error = "That version does not belong to this model.";
                return false;
            }

            versionId = queryId;
        }

        link = new CivitaiLink(url, modelId, versionId, slug, OriginFor(uri));
        return true;
    }

    private static string VersionPage(string origin, long modelId, long versionId, string? slug)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var plain = origin + "/models/" + modelId.ToString(culture) + "?modelVersionId=" + versionId.ToString(culture);
        if (slug is { Length: > 0 })
        {
            var withSlug = origin + "/models/" + modelId.ToString(culture) + "/" + slug + "?modelVersionId=" + versionId.ToString(culture);
            if (withSlug.Length <= DownloadUrls.Limit && DownloadUrls.TryNormalize(withSlug, out var slugged, out _))
                return slugged;
        }

        return plain.Length <= DownloadUrls.Limit && DownloadUrls.TryNormalize(plain, out var page, out _) ? page : "";
    }

    private static string? CleanSlug(string? value)
    {
        var text = Uri.UnescapeDataString(value ?? "").Trim();
        if (text.Length is 0 or > 180)
            return null;

        foreach (var character in text)
        {
            var ok = character is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-' or '_';
            if (!ok)
                return null;
        }

        return text;
    }

    private static bool TryModelFile(JsonElement version, out string name)
    {
        name = "";
        if (!version.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array)
            return false;

        string? fallback = null;
        foreach (var file in files.EnumerateArray())
        {
            if (!string.Equals(Text(file, "type"), "Model", StringComparison.Ordinal))
                continue;

            var fileName = Text(file, "name");
            if (fileName.Length == 0)
                continue;

            if (Bool(file, "primary"))
            {
                name = fileName;
                return true;
            }

            fallback ??= fileName;
        }

        if (fallback is null)
            return false;

        name = fallback;
        return true;
    }

    private static string JoinWords(JsonElement version)
    {
        if (!version.TryGetProperty("trainedWords", out var words) || words.ValueKind != JsonValueKind.Array)
            return "";

        var parts = new List<string>();
        foreach (var word in words.EnumerateArray())
        {
            if (word.ValueKind != JsonValueKind.String)
                continue;

            var text = word.GetString()?.Trim() ?? "";
            if (text.Length > 0)
                parts.Add(text);
        }

        return string.Join(", ", parts);
    }

    private static string? FirstImage(JsonElement version)
    {
        if (!version.TryGetProperty("images", out var images) || images.ValueKind != JsonValueKind.Array || images.GetArrayLength() == 0)
            return null;

        var url = Text(images[0], "url");
        return url.Length == 0 ? null : url;
    }

    public static string PlainComment(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return "";

        var text = Anchor.Replace(html, " ");
        text = Breaks.Replace(text, " ");
        text = Tags.Replace(text, " ");
        text = System.Net.WebUtility.HtmlDecode(text);
        text = Urls.Replace(text, " ");
        text = Space.Replace(text, " ").Trim();
        return text.Length > CommentLimit ? text[..CommentLimit] : text;
    }

    private static bool TryToken(string? raw, out string? token, out string? error)
    {
        token = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
        error = null;
        if (token is null)
            return true;
        if (token.Length > TokenLimit || token.Any(character => char.IsWhiteSpace(character) || character < ' ' || character == '"'))
        {
            token = null;
            error = "API key is not valid.";
            return false;
        }

        return true;
    }

    private static string OriginFor(Uri uri)
    {
        return IsRedHost(uri.IdnHost) ? "https://civitai.red" : "https://civitai.com";
    }

    private static bool IsCivitaiHost(string host)
    {
        return host.Equals("civitai.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("www.civitai.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("civitai.red", StringComparison.OrdinalIgnoreCase)
            || host.Equals("www.civitai.red", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsRedHost(string host)
    {
        return host.Equals("civitai.red", StringComparison.OrdinalIgnoreCase)
            || host.Equals("www.civitai.red", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".civitai.red", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsRedirect(HttpStatusCode status)
    {
        return status is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Redirect
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;
    }

    private static bool IsImageHost(Uri uri)
    {
        if (!uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(uri.UserInfo))
            return false;

        var host = uri.IdnHost;
        return host.Equals("civitai.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".civitai.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("civitai.red", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".civitai.red", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryId(string? text, out long id)
    {
        return long.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out id) && id > 0;
    }

    private static bool TryLong(JsonElement element, string name, out long id)
    {
        id = 0;
        if (!element.TryGetProperty(name, out var property))
            return false;

        if (property.ValueKind == JsonValueKind.Number && property.TryGetInt64(out id))
            return id > 0;

        return property.ValueKind == JsonValueKind.String && TryId(property.GetString(), out id);
    }

    private static string MapKind(string type)
    {
        if (type.Equals("LORA", StringComparison.OrdinalIgnoreCase))
            return "lora";
        if (type.Equals("Model", StringComparison.OrdinalIgnoreCase)
            || type.Equals("Checkpoint", StringComparison.OrdinalIgnoreCase)
            || type.Equals("Diffusion Model", StringComparison.OrdinalIgnoreCase))
            return "model";

        return "";
    }

    private static string Text(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
            return "";

        return property.GetString()?.Trim() ?? "";
    }

    private static bool Bool(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.True;
    }

    private readonly record struct CivitaiLink(string Url, long? ModelId, long? VersionId, string? Slug, string Origin);
}

public sealed record CivitaiPreview(
    string Kind,
    long ModelId,
    string DisplayName,
    bool Nsfw,
    IReadOnlyList<CivitaiVersionPreview> Versions);

public sealed record CivitaiVersionPreview(
    long VersionId,
    string VersionName,
    string Filename,
    string Prompt,
    string BaseModel,
    string DownloadUrl,
    string Comment,
    string? ImageUrl,
    bool Nsfw);

public sealed record CivitaiImage(byte[] Content, string ContentType);
