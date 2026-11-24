using System.Text.Json;
using MetadataExtractor;

namespace ComfyUI.Scribe.Server.Media;

/// <summary>
/// ComfyUI metadata stored in PNG tEXt chunks named "prompt" and "workflow".
/// </summary>
internal static class ImageMetadataTemplate
{
    public static ComfyMetadata.ParsedAsset Read(byte[] content)
    {
        var chunks = ReadTextChunks(content);
        return Parse(chunks.Prompt, chunks.Workflow is not null);
    }

    public static string? ReadWorkflow(byte[] content)
    {
        return ReadTextChunks(content).Workflow;
    }

    public static bool HasComfyMetadata(byte[] content)
    {
        var chunks = ReadTextChunks(content);
        return chunks.Prompt is not null || chunks.Workflow is not null;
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
                PromptGraph.ReadLinkedPrompts(root, referenced),
                PromptGraph.ReadLoras(root, referenced),
                PromptGraph.ReadKSamplers(root, referenced),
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

    private static ComfyMetadata.ParsedAsset Empty(bool hasWorkflow)
    {
        return new ComfyMetadata.ParsedAsset(default, [], [], [], [], [], hasWorkflow);
    }

    private readonly record struct TextChunks(string? Prompt, string? Workflow);

    private static TextChunks ReadTextChunks(byte[] content)
    {
        if (content.Length == 0)
            return default;

        string? prompt = null;
        string? workflow = null;
        try
        {
            using var stream = new MemoryStream(content, writable: false);
            foreach (var directory in ImageMetadataReader.ReadMetadata(stream))
            {
                if (!string.Equals(directory.Name, "PNG-tEXt", StringComparison.Ordinal))
                    continue;

                foreach (var tag in directory.Tags)
                {
                    var description = tag.Description;
                    if (prompt is null && TryTextChunk(description, "prompt: ", out var promptText))
                        prompt = promptText;
                    if (workflow is null && TryTextChunk(description, "workflow: ", out var workflowText))
                        workflow = workflowText;
                }

                if (prompt is not null && workflow is not null)
                    break;
            }
        }
        catch (Exception)
        {
            return new TextChunks(prompt, workflow);
        }

        return new TextChunks(prompt, workflow);
    }

    private static bool TryTextChunk(string? description, string prefix, out string? text)
    {
        text = null;
        if (description is null || !description.StartsWith(prefix, StringComparison.Ordinal))
            return false;

        var value = description[prefix.Length..];
        if (string.IsNullOrWhiteSpace(value))
            return false;

        text = value;
        return true;
    }
}
