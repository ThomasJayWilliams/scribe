namespace ComfyUI.Scribe.Server.Models;

public static class DownloadUrls
{
    public const int Limit = 2000;

    public static bool TryNormalize(string? value, out string url, out string? error)
    {
        url = value?.Trim() ?? "";
        error = null;
        if (url.Length == 0)
            return true;

        if (url.Length > Limit)
        {
            error = "Download URL must be " + Limit + " characters or fewer.";
            return false;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed)
            || parsed.Scheme is not ("http" or "https")
            || string.IsNullOrEmpty(parsed.Host))
        {
            error = "Download URL must be an http or https link.";
            return false;
        }

        return true;
    }
}
