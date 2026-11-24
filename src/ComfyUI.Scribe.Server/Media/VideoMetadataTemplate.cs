using System.Text;
using System.Text.Json;

namespace ComfyUI.Scribe.Server.Media;

/// <summary>
/// ComfyUI metadata stored as QuickTime mdta keys named "prompt" and "workflow".
/// FFmpeg writes these under moov/udta/meta. The key index is 1-based, each ilst
/// child type is that index, and each data value starts 8 bytes after the data
/// atom header (type indicator plus locale).
/// </summary>
internal static class VideoMetadataTemplate
{
    public static bool IsMp4(byte[] content)
    {
        return content.Length >= 12
            && content[4] == (byte)'f'
            && content[5] == (byte)'t'
            && content[6] == (byte)'y'
            && content[7] == (byte)'p';
    }

    public static ComfyMetadata.ParsedAsset Read(byte[] content)
    {
        var keys = ReadKeys(content);
        return Parse(keys.Prompt, keys.Workflow is not null);
    }

    public static string? ReadWorkflow(byte[] content)
    {
        return ReadKeys(content).Workflow;
    }

    public static bool HasComfyMetadata(byte[] content)
    {
        var keys = ReadKeys(content);
        return keys.Prompt is not null || keys.Workflow is not null;
    }

    private static ComfyMetadata.ParsedAsset Parse(string? prompt, bool hasWorkflow)
    {
        if (prompt is null)
            return Empty(hasWorkflow);

        try
        {
            using var document = JsonDocument.Parse(prompt);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return Empty(hasWorkflow);

            var referenced = PromptGraph.ReferencedIds(root);
            return new ComfyMetadata.ParsedAsset(
                ReadPrompts(root, referenced),
                PromptGraph.ReadLoras(root, referenced),
                ReadSamplers(root, referenced),
                PromptGraph.ReadCheckpoints(root, referenced),
                PromptGraph.ReadClipLayers(root, referenced),
                PromptGraph.ReadDiffusionModels(root, referenced),
                hasWorkflow);
        }
        catch (JsonException)
        {
            return Empty(hasWorkflow);
        }
    }

    private static ComfyMetadata.Prompts ReadPrompts(JsonElement root, HashSet<string> referenced)
    {
        var linked = PromptGraph.ReadLinkedPrompts(root, referenced);
        if (linked.Positive is not null || linked.Negative is not null)
            return linked;

        string? positive = null;
        string? negative = null;
        foreach (var node in root.EnumerateObject())
        {
            if (!referenced.Contains(node.Name) || !PromptGraph.TryInputs(node.Value, out var inputs))
                continue;

            var prompt = PromptGraph.ReadString(inputs, "prompt");
            if (prompt is not null && (positive is null || prompt.Length > positive.Length))
                positive = prompt;

            var nextNegative = PromptGraph.ReadString(inputs, "negative")
                ?? PromptGraph.ReadString(inputs, "negative_prompt");
            if (nextNegative is not null && (negative is null || nextNegative.Length > negative.Length))
                negative = nextNegative;
        }

        return new ComfyMetadata.Prompts(positive, negative);
    }

    private static IReadOnlyList<ComfyMetadata.SamplerSettings> ReadSamplers(JsonElement root, HashSet<string> referenced)
    {
        var samplers = new List<ComfyMetadata.SamplerSettings>();
        foreach (var node in root.EnumerateObject())
        {
            if (!referenced.Contains(node.Name) || !PromptGraph.IsClass(node.Value, "SamplerCustomAdvanced"))
                continue;
            if (!PromptGraph.TryInputs(node.Value, out var inputs))
                continue;

            var hasSampler = TryLinkedInputs(root, inputs, "sampler", out var samplerInputs);
            var hasSigmas = TryLinkedInputs(root, inputs, "sigmas", out var sigmaInputs);
            var hasNoise = TryLinkedInputs(root, inputs, "noise", out var noiseInputs);
            var hasGuider = TryLinkedInputs(root, inputs, "guider", out var guiderInputs);
            var settings = new ComfyMetadata.SamplerSettings(
                hasSampler ? PromptGraph.ReadScalar(samplerInputs, "sampler_name") : null,
                hasSigmas ? PromptGraph.ReadScalar(sigmaInputs, "scheduler") : null,
                hasGuider ? PromptGraph.ReadScalar(guiderInputs, "cfg") : null,
                hasNoise
                    ? PromptGraph.ReadScalar(noiseInputs, "noise_seed") ?? PromptGraph.ReadScalar(noiseInputs, "seed")
                    : null,
                hasSigmas ? PromptGraph.ReadScalar(sigmaInputs, "steps") : null);
            if (settings.SamplerName is null && settings.Scheduler is null && settings.Cfg is null && settings.Seed is null && settings.Steps is null)
                continue;

            samplers.Add(settings);
        }

        foreach (var classic in PromptGraph.ReadKSamplers(root, referenced))
            samplers.Add(classic);

        return samplers;
    }

    private static bool TryLinkedInputs(JsonElement root, JsonElement inputs, string name, out JsonElement linked)
    {
        linked = default;
        if (!inputs.TryGetProperty(name, out var value) || !PromptGraph.TryLinkTarget(value, out var id))
            return false;
        if (!root.TryGetProperty(id, out var node) || !PromptGraph.TryInputs(node, out linked))
            return false;

        return true;
    }

    private static ComfyMetadata.ParsedAsset Empty(bool hasWorkflow)
    {
        return new ComfyMetadata.ParsedAsset(default, [], [], [], [], [], hasWorkflow);
    }

    private readonly record struct KeyValues(string? Prompt, string? Workflow);

    private readonly record struct Box(int Start, int Header, int Size, uint TypeCode)
    {
        public int Payload => Start + Header;
        public int End => Start + Size;

        public bool Is(string fourcc)
        {
            return TypeCode == Fourcc(fourcc);
        }
    }

    private static KeyValues ReadKeys(byte[] content)
    {
        if (!IsMp4(content))
            return default;

        try
        {
            string? prompt = null;
            string? workflow = null;
            var offset = 0;
            while (TryReadBox(content, offset, content.Length, out var box))
            {
                if (box.Is("moov"))
                    ReadMoov(content, box, ref prompt, ref workflow);
                offset = box.End;
                if (prompt is not null && workflow is not null)
                    break;
            }

            return new KeyValues(prompt, workflow);
        }
        catch (Exception)
        {
            return default;
        }
    }

    private static void ReadMoov(byte[] content, Box moov, ref string? prompt, ref string? workflow)
    {
        var offset = moov.Payload;
        while (TryReadBox(content, offset, moov.End, out var box))
        {
            if (box.Is("meta"))
                ReadMeta(content, box, ref prompt, ref workflow);
            else if (box.Is("udta"))
                ReadUdta(content, box, ref prompt, ref workflow);
            offset = box.End;
            if (prompt is not null && workflow is not null)
                return;
        }
    }

    private static void ReadUdta(byte[] content, Box udta, ref string? prompt, ref string? workflow)
    {
        var offset = udta.Payload;
        while (TryReadBox(content, offset, udta.End, out var box))
        {
            if (box.Is("meta"))
                ReadMeta(content, box, ref prompt, ref workflow);
            offset = box.End;
            if (prompt is not null && workflow is not null)
                return;
        }
    }

    private static void ReadMeta(byte[] content, Box meta, ref string? prompt, ref string? workflow)
    {
        var start = meta.Payload + 4;
        if (start > meta.End)
            return;

        Box keys = default;
        Box items = default;
        var foundKeys = false;
        var foundItems = false;
        var offset = start;
        while (TryReadBox(content, offset, meta.End, out var box))
        {
            if (box.Is("keys"))
            {
                keys = box;
                foundKeys = true;
            }
            else if (box.Is("ilst"))
            {
                items = box;
                foundItems = true;
            }

            offset = box.End;
        }

        if (!foundKeys || !foundItems)
            return;

        var names = ReadKeyNames(content, keys);
        ReadItemList(content, items, names, ref prompt, ref workflow);
    }

    private static string?[] ReadKeyNames(byte[] content, Box keys)
    {
        if (keys.End - keys.Payload < 8)
            return [];

        var count32 = ReadU32(content, keys.Payload + 4);
        if (count32 > 256)
            return [];

        var count = (int)count32;
        var names = new string?[count + 1];
        var offset = keys.Payload + 8;
        for (var index = 1; index <= count; index++)
        {
            if (keys.End - offset < 8)
                break;

            var size = ReadU32(content, offset);
            if (size < 8 || size > (uint)(keys.End - offset))
                break;

            var nameLength = (int)size - 8;
            var name = Encoding.UTF8.GetString(content, offset + 8, nameLength).TrimEnd('\0').Trim();
            names[index] = name;
            offset += (int)size;
        }

        return names;
    }

    private static void ReadItemList(byte[] content, Box items, string?[] names, ref string? prompt, ref string? workflow)
    {
        var offset = items.Payload;
        while (TryReadBox(content, offset, items.End, out var box))
        {
            if (box.TypeCode >= 1 && box.TypeCode < (uint)names.Length)
            {
                var name = names[box.TypeCode];
                var value = ReadDataValue(content, box);
                if (value is not null && prompt is null && Matches(name, "prompt"))
                    prompt = value;
                if (value is not null && workflow is null && Matches(name, "workflow"))
                    workflow = value;
            }

            offset = box.End;
            if (prompt is not null && workflow is not null)
                return;
        }
    }

    private static string? ReadDataValue(byte[] content, Box item)
    {
        var offset = item.Payload;
        while (TryReadBox(content, offset, item.End, out var box))
        {
            if (box.Is("data"))
            {
                var start = box.Payload + 8;
                if (start > box.End)
                    return null;

                var text = Encoding.UTF8.GetString(content, start, box.End - start).TrimEnd('\0').Trim().TrimStart('\uFEFF');
                return string.IsNullOrEmpty(text) ? null : text;
            }

            offset = box.End;
        }

        return null;
    }

    private static bool Matches(string? name, string leaf)
    {
        if (string.IsNullOrEmpty(name))
            return false;

        return name.Equals(leaf, StringComparison.OrdinalIgnoreCase)
            || name.EndsWith("." + leaf, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryReadBox(byte[] data, int offset, int limit, out Box box)
    {
        box = default;
        if ((uint)offset > (uint)limit || limit - offset < 8)
            return false;

        var size32 = ReadU32(data, offset);
        var type = ReadU32(data, offset + 4);
        var header = 8;
        long size = size32;
        if (size32 == 1)
        {
            if (limit - offset < 16)
                return false;
            size = (long)ReadU64(data, offset + 8);
            header = 16;
        }
        else if (size32 == 0)
        {
            size = limit - offset;
        }

        if (size < header || size > limit - offset)
            return false;

        box = new Box(offset, header, (int)size, type);
        return true;
    }

    private static uint Fourcc(string text)
    {
        return ((uint)text[0] << 24) | ((uint)text[1] << 16) | ((uint)text[2] << 8) | text[3];
    }

    private static uint ReadU32(byte[] data, int offset)
    {
        return ((uint)data[offset] << 24)
            | ((uint)data[offset + 1] << 16)
            | ((uint)data[offset + 2] << 8)
            | data[offset + 3];
    }

    private static ulong ReadU64(byte[] data, int offset)
    {
        return ((ulong)ReadU32(data, offset) << 32) | ReadU32(data, offset + 4);
    }
}
