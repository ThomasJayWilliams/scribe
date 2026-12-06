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

    /// <summary>
    /// Merge ingest rows by Cloud output id (last write wins for that output).
    /// Asset ids stay unique across rows; a later output remapping the same asset
    /// replaces the earlier row.
    /// </summary>
    public static ComfyCloudIngestedOutput[] MergeIngestedOutputs(
        IEnumerable<ComfyCloudIngestedOutput>? existing,
        IEnumerable<ComfyCloudIngestedOutput> incoming)
    {
        var byOutput = new Dictionary<string, ComfyCloudIngestedOutput>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();

        void Upsert(ComfyCloudIngestedOutput? row)
        {
            if (row is null
                || string.IsNullOrWhiteSpace(row.OutputId)
                || row.AssetId <= 0)
            {
                return;
            }

            var key = row.OutputId.Trim();
            var normalized = new ComfyCloudIngestedOutput
            {
                OutputId = key,
                AssetId = row.AssetId
            };
            if (!byOutput.ContainsKey(key))
            {
                order.Add(key);
            }

            byOutput[key] = normalized;
        }

        foreach (var row in existing ?? [])
        {
            Upsert(row);
        }

        foreach (var row in incoming ?? [])
        {
            Upsert(row);
        }

        // Drop earlier rows that now share an asset id with a later output mapping.
        var seenAssets = new HashSet<long>();
        var result = new List<ComfyCloudIngestedOutput>();
        for (var i = order.Count - 1; i >= 0; i--)
        {
            var row = byOutput[order[i]];
            if (!seenAssets.Add(row.AssetId))
            {
                continue;
            }

            result.Add(row);
        }

        result.Reverse();
        return result.ToArray();
    }

    public static IReadOnlyList<ComfyCloudOutputViewModel>? AttachSavedAssetIds(
        IReadOnlyList<ComfyCloudOutputViewModel>? outputs,
        IReadOnlyList<ComfyCloudIngestedOutput>? ingested)
    {
        if (outputs is null || outputs.Count == 0)
        {
            return outputs;
        }

        var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in ingested ?? [])
        {
            if (row is null
                || string.IsNullOrWhiteSpace(row.OutputId)
                || row.AssetId <= 0)
            {
                continue;
            }

            map[row.OutputId.Trim()] = row.AssetId;
        }

        if (map.Count == 0)
        {
            return outputs;
        }

        return outputs
            .Where(o => o is not null)
            .Select(o =>
            {
                if (string.IsNullOrWhiteSpace(o.Id))
                {
                    return o;
                }

                return map.TryGetValue(o.Id, out var assetId)
                    ? o with { SavedAssetId = assetId }
                    : o;
            })
            .ToList();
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
