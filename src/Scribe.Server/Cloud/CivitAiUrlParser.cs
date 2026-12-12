using System.Text.RegularExpressions;

namespace Scribe.Server
{
    public sealed record CivitAiParsedUrl(
        string Host,
        bool IsRedHost,
        long? ModelId,
        long? VersionId);

    /// <summary>
    /// Parses CivitAI site URLs on <c>civitai.com</c> and <c>civitai.red</c>
    /// (model page and/or modelVersionId / model-versions path).
    /// </summary>
    public static partial class CivitAiUrlParser
    {
        public const string PublicHost = "civitai.com";
        public const string RedHost = "civitai.red";

        [GeneratedRegex(
            @"^https?://(?<host>(?:www\.)?civitai\.(?:com|red))(?::\d+)?(?<path>/.*)?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex AbsoluteUrlRegex();

        [GeneratedRegex(
            @"^/models/(?<modelId>\d+)(?:/[^?]*)?",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex ModelsPathRegex();

        [GeneratedRegex(
            @"^/model-versions/(?<versionId>\d+)(?:/[^?]*)?",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex ModelVersionsPathRegex();

        public static CivitAiParsedUrl ParseOrThrow(string? rawUrl)
        {
            var trimmed = (rawUrl ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                throw new ServerException(
                    ErrorCode.CivitAiUrlInvalid,
                    "Paste a CivitAI model or version URL.",
                    StatusCodes.Status400BadRequest);
            }

            if (!AbsoluteUrlRegex().IsMatch(trimmed))
            {
                throw new ServerException(
                    ErrorCode.CivitAiUrlInvalid,
                    "URL must be on civitai.com or civitai.red.",
                    StatusCodes.Status400BadRequest);
            }

            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ServerException(
                    ErrorCode.CivitAiUrlInvalid,
                    "CivitAI URL is invalid.",
                    StatusCodes.Status400BadRequest);
            }

            var host = uri.Host.Trim().ToLowerInvariant();
            if (host.StartsWith("www.", StringComparison.Ordinal))
            {
                host = host[4..];
            }

            var isRed = host.Equals(RedHost, StringComparison.Ordinal);
            var isPublic = host.Equals(PublicHost, StringComparison.Ordinal);
            if (!isRed && !isPublic)
            {
                throw new ServerException(
                    ErrorCode.CivitAiUrlInvalid,
                    "URL must be on civitai.com or civitai.red.",
                    StatusCodes.Status400BadRequest);
            }

            var path = uri.AbsolutePath;
            long? modelId = null;
            long? versionId = null;

            var modelsMatch = ModelsPathRegex().Match(path);
            if (modelsMatch.Success
                && long.TryParse(modelsMatch.Groups["modelId"].Value, out var mid)
                && mid > 0)
            {
                modelId = mid;
            }

            var versionsMatch = ModelVersionsPathRegex().Match(path);
            if (versionsMatch.Success
                && long.TryParse(versionsMatch.Groups["versionId"].Value, out var vid)
                && vid > 0)
            {
                versionId = vid;
            }

            foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = pair.Split('=', 2);
                if (parts.Length != 2)
                {
                    continue;
                }

                if (!parts[0].Equals("modelVersionId", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var raw = Uri.UnescapeDataString(parts[1]).Trim();
                if (long.TryParse(raw, out var qid) && qid > 0)
                {
                    versionId = qid;
                }
            }

            if (modelId is null && versionId is null)
            {
                throw new ServerException(
                    ErrorCode.CivitAiUrlInvalid,
                    "URL must point to a CivitAI model or model version.",
                    StatusCodes.Status400BadRequest);
            }

            return new CivitAiParsedUrl(host, isRed, modelId, versionId);
        }

        public static string BuildModelPageUrl(long modelId)
            => $"https://{PublicHost}/models/{modelId}";

        public static string BuildVersionPageUrl(long modelId, long versionId)
            => $"https://{PublicHost}/models/{modelId}?modelVersionId={versionId}";
    }
}
