using System.Text.Json;

namespace ComfyUI.Scribe.Server.Media;

/// <summary>
/// Shared ComfyUI API-prompt graph readers. Image and video templates both store this object shape.
/// </summary>
internal static class PromptGraph
{
    internal static HashSet<string> ReferencedIds(JsonElement root)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in root.EnumerateObject())
        {
            if (!TryInputs(node.Value, out var inputs))
                continue;

            foreach (var input in inputs.EnumerateObject())
                CollectLinks(input.Value, node.Name, ids);
        }

        return ids;
    }

    internal static ComfyMetadata.Prompts ReadLinkedPrompts(JsonElement root, HashSet<string> referenced)
    {
        foreach (var node in root.EnumerateObject())
        {
            if (!referenced.Contains(node.Name))
                continue;
            if (!TryInputs(node.Value, out var inputs))
                continue;
            if (!inputs.TryGetProperty("positive", out var positive) || !inputs.TryGetProperty("negative", out var negative))
                continue;

            var positiveText = ResolveText(root, positive);
            var negativeText = ResolveText(root, negative);
            if (positiveText is null && negativeText is null)
                continue;

            return new ComfyMetadata.Prompts(positiveText, negativeText);
        }

        return default;
    }

    internal static IReadOnlyList<ComfyMetadata.LoraUse> ReadLoras(JsonElement root, HashSet<string> referenced)
    {
        var uses = new List<ComfyMetadata.LoraUse>();
        foreach (var node in root.EnumerateObject())
        {
            if (!referenced.Contains(node.Name) || !IsClass(node.Value, "LoraLoaderModelOnly"))
                continue;
            if (!TryInputs(node.Value, out var inputs))
                continue;
            if (!inputs.TryGetProperty("lora_name", out var nameElement) || nameElement.ValueKind != JsonValueKind.String)
                continue;

            var name = nameElement.GetString()?.Trim();
            if (string.IsNullOrEmpty(name))
                continue;

            double? strength = null;
            if (inputs.TryGetProperty("strength_model", out var strengthElement)
                && strengthElement.ValueKind == JsonValueKind.Number
                && strengthElement.TryGetDouble(out var parsed))
                strength = parsed;

            uses.Add(new ComfyMetadata.LoraUse(name, strength));
        }

        return uses;
    }

    internal static IReadOnlyList<ComfyMetadata.SamplerSettings> ReadKSamplers(JsonElement root, HashSet<string> referenced)
    {
        var samplers = new List<ComfyMetadata.SamplerSettings>();
        foreach (var node in root.EnumerateObject())
        {
            if (!referenced.Contains(node.Name) || !IsClass(node.Value, "KSampler"))
                continue;
            if (!TryInputs(node.Value, out var inputs))
                continue;

            var settings = new ComfyMetadata.SamplerSettings(
                ReadScalar(inputs, "sampler_name"),
                ReadScalar(inputs, "scheduler"),
                ReadScalar(inputs, "cfg"),
                ReadScalar(inputs, "seed"),
                ReadScalar(inputs, "steps"));
            if (settings.SamplerName is null && settings.Scheduler is null && settings.Cfg is null && settings.Seed is null && settings.Steps is null)
                continue;

            samplers.Add(settings);
        }

        return samplers;
    }

    internal static IReadOnlyList<ComfyMetadata.CheckpointSettings> ReadCheckpoints(JsonElement root, HashSet<string> referenced)
    {
        var checkpoints = new List<ComfyMetadata.CheckpointSettings>();
        foreach (var node in root.EnumerateObject())
        {
            if (!referenced.Contains(node.Name) || !IsAnyClass(node.Value, "CheckpointLoaderSimple", "CheckpointLoader", "ImageOnlyCheckpointLoader"))
                continue;
            if (!TryInputs(node.Value, out var inputs))
                continue;

            var name = ReadScalar(inputs, "ckpt_name");
            if (name is null)
                continue;

            checkpoints.Add(new ComfyMetadata.CheckpointSettings(name));
        }

        return checkpoints;
    }

    internal static IReadOnlyList<ComfyMetadata.DiffusionModelSettings> ReadDiffusionModels(JsonElement root, HashSet<string> referenced)
    {
        var models = new List<ComfyMetadata.DiffusionModelSettings>();
        foreach (var node in root.EnumerateObject())
        {
            if (!referenced.Contains(node.Name) || !IsAnyClass(node.Value, "UNETLoader", "UnetLoaderGGUF", "UNETLoaderGGUF", "DiffusionModelLoader"))
                continue;
            if (!TryInputs(node.Value, out var inputs))
                continue;

            var name = ReadScalar(inputs, "unet_name") ?? ReadScalar(inputs, "model_name");
            if (name is null)
                continue;

            models.Add(new ComfyMetadata.DiffusionModelSettings(name));
        }

        return models;
    }

    internal static IReadOnlyList<ComfyMetadata.ClipLayerSettings> ReadClipLayers(JsonElement root, HashSet<string> referenced)
    {
        var layers = new List<ComfyMetadata.ClipLayerSettings>();
        foreach (var node in root.EnumerateObject())
        {
            if (!referenced.Contains(node.Name) || !IsClass(node.Value, "CLIPSetLastLayer"))
                continue;
            if (!TryInputs(node.Value, out var inputs))
                continue;

            var stop = ReadScalar(inputs, "stop_at_clip_layer");
            if (stop is null)
                continue;

            layers.Add(new ComfyMetadata.ClipLayerSettings(stop));
        }

        return layers;
    }

    internal static bool IsClass(JsonElement node, string classType)
    {
        return IsAnyClass(node, classType);
    }

    internal static bool TryInputs(JsonElement node, out JsonElement inputs)
    {
        if (node.TryGetProperty("inputs", out inputs) && inputs.ValueKind == JsonValueKind.Object)
            return true;

        inputs = default;
        return false;
    }

    internal static bool TryLinkTarget(JsonElement value, out string id)
    {
        id = "";
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() < 2)
            return false;

        var slot = value[1];
        if (slot.ValueKind != JsonValueKind.Number)
            return false;

        var head = value[0];
        if (head.ValueKind == JsonValueKind.String)
        {
            var text = head.GetString();
            if (string.IsNullOrEmpty(text))
                return false;
            id = text;
            return true;
        }

        if (head.ValueKind == JsonValueKind.Number)
        {
            id = head.GetRawText();
            return id.Length > 0;
        }

        return false;
    }

    internal static string? ReadScalar(JsonElement inputs, string name)
    {
        if (!inputs.TryGetProperty(name, out var value))
            return null;

        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString()?.Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }

        if (value.ValueKind == JsonValueKind.Number)
        {
            var raw = value.GetRawText();
            return string.IsNullOrWhiteSpace(raw) ? null : raw;
        }

        return null;
    }

    internal static string? ReadString(JsonElement inputs, string name)
    {
        if (!inputs.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
            return null;

        var text = value.GetString()?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static bool IsAnyClass(JsonElement node, params string[] classTypes)
    {
        if (!node.TryGetProperty("class_type", out var value) || value.ValueKind != JsonValueKind.String)
            return false;

        var actual = value.GetString();
        foreach (var classType in classTypes)
        {
            if (string.Equals(actual, classType, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static void CollectLinks(JsonElement value, string ownerId, HashSet<string> ids)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() < 1)
            return;

        if (value[0].ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
                CollectLinks(item, ownerId, ids);
            return;
        }

        if (!TryLinkTarget(value, out var id))
            return;
        if (!string.Equals(id, ownerId, StringComparison.Ordinal))
            ids.Add(id);
    }

    private static string? ResolveText(JsonElement root, JsonElement link)
    {
        if (link.ValueKind != JsonValueKind.Array || link.GetArrayLength() < 1)
            return null;

        var id = link[0].ValueKind == JsonValueKind.String ? link[0].GetString() : link[0].GetRawText();
        if (id is null || !root.TryGetProperty(id, out var node))
            return null;
        if (!TryInputs(node, out var inputs))
            return null;
        if (!inputs.TryGetProperty("text", out var text) || text.ValueKind != JsonValueKind.String)
            return null;

        var value = text.GetString()?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
