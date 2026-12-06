using System.Text.Json;

namespace Scribe.Server;

/// <summary>
/// Pure helpers for Cloud job status / outputs / ingest bookkeeping.
/// Kept free of I/O so unit tests can cover Jobs/Compare edge cases.
/// </summary>
internal static class ComfyCloudJobLogic
{
    public const long EmptyOutputsRecoveryWindowMs = 10 * 60 * 1000;

    private static readonly HashSet<string> TerminalStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "succeeded", "failed", "canceled", "cancelled", "expired", "error"
    };

    public static bool IsTerminal(string? status)
        => !string.IsNullOrWhiteSpace(status) && TerminalStatuses.Contains(status);

    public static bool IsIngestibleOutput(string? type, string? contentType)
    {
        var normalizedType = (type ?? string.Empty).Trim().ToLowerInvariant();
        var mime = (contentType ?? string.Empty).Trim().ToLowerInvariant();
        if (normalizedType is "image" or "video")
        {
            return true;
        }

        return mime.StartsWith("image/", StringComparison.Ordinal)
            || mime.StartsWith("video/", StringComparison.Ordinal);
    }

    public static bool HasIngestibleOutputs(IReadOnlyList<ComfyCloudOutputViewModel>? outputs)
        => outputs is { Count: > 0 }
            && outputs.Any(o => o is not null
                && !string.IsNullOrWhiteSpace(o.Id)
                && IsIngestibleOutput(o.Type, o.ContentType));

    /// <summary>
    /// Succeeded jobs with no ingestible outputs yet should keep polling Cloud
    /// briefly — Cloud sometimes lags the output list behind terminal status.
    /// </summary>
    public static bool NeedsEmptyOutputsRecovery(
        string? status,
        IReadOnlyList<ComfyCloudOutputViewModel>? outputs,
        long updatedAtMs,
        long nowMs)
    {
        if (!string.Equals(status, "succeeded", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (HasIngestibleOutputs(outputs))
        {
            return false;
        }

        if (updatedAtMs <= 0 || nowMs <= 0)
        {
            return true;
        }

        return nowMs - updatedAtMs < EmptyOutputsRecoveryWindowMs;
    }

    public static long[] MergeIngestedIds(
        IEnumerable<long>? existing,
        IEnumerable<long> incoming)
    {
        var merged = new List<long>();
        var seen = new HashSet<long>();
        foreach (var id in (existing ?? []).Concat(incoming ?? []))
        {
            if (id <= 0 || !seen.Add(id))
            {
                continue;
            }

            merged.Add(id);
        }

        return merged.ToArray();
    }

    public static bool TryFindStoredOutput(
        string? outputsJson,
        string outputId,
        JsonSerializerOptions options,
        out ComfyCloudOutputViewModel? match)
    {
        match = null;
        if (string.IsNullOrWhiteSpace(outputId))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(outputsJson))
        {
            // Unknown stored outputs — caller decides whether to allow opaque ids.
            return false;
        }

        try
        {
            var outputs = JsonSerializer.Deserialize<List<ComfyCloudOutputViewModel>>(
                outputsJson, options) ?? [];
            match = outputs.FirstOrDefault(o =>
                o is not null
                && string.Equals(o.Id, outputId, StringComparison.OrdinalIgnoreCase));
            return match is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
