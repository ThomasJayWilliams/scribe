using System.Collections.Concurrent;

namespace ComfyUI.Scribe.Server.Media;

public sealed class ComfyMetadata
{
    public readonly record struct Prompts(string? Positive, string? Negative);

    public readonly record struct LoraUse(string Name, double? Strength);

    public readonly record struct SamplerSettings(
        string? SamplerName,
        string? Scheduler,
        string? Cfg,
        string? Seed,
        string? Steps);

    public readonly record struct CheckpointSettings(string? CkptName);

    public readonly record struct DiffusionModelSettings(string? Name);

    public readonly record struct ClipLayerSettings(string? StopAtClipLayer);

    internal readonly record struct ParsedAsset(
        Prompts Prompts,
        IReadOnlyList<LoraUse> Loras,
        IReadOnlyList<SamplerSettings> Samplers,
        IReadOnlyList<CheckpointSettings> Checkpoints,
        IReadOnlyList<ClipLayerSettings> ClipLayers,
        IReadOnlyList<DiffusionModelSettings> DiffusionModels,
        bool HasWorkflow);

    private readonly ConcurrentDictionary<long, ParsedAsset> _cache = new();

    public bool TryGet(long id, out Prompts prompts)
    {
        if (_cache.TryGetValue(id, out var cached))
        {
            prompts = cached.Prompts;
            return true;
        }

        prompts = default;
        return false;
    }

    public IReadOnlyList<LoraUse> Uses(long id, byte[] content)
    {
        return Remember(id, content).Loras;
    }

    public IReadOnlyList<SamplerSettings> Samplers(long id, byte[] content)
    {
        return Remember(id, content).Samplers;
    }

    public IReadOnlyList<CheckpointSettings> Checkpoints(long id, byte[] content)
    {
        return Remember(id, content).Checkpoints;
    }

    public IReadOnlyList<DiffusionModelSettings> DiffusionModels(long id, byte[] content)
    {
        return Remember(id, content).DiffusionModels;
    }

    public IReadOnlyList<ClipLayerSettings> ClipLayers(long id, byte[] content)
    {
        return Remember(id, content).ClipLayers;
    }

    public bool HasWorkflow(long id, byte[] content)
    {
        return Remember(id, content).HasWorkflow;
    }

    public static string? Workflow(byte[] content)
    {
        if (VideoMetadataTemplate.IsMp4(content))
            return VideoMetadataTemplate.ReadWorkflow(content);
        return ImageMetadataTemplate.ReadWorkflow(content);
    }

    public Prompts ReadAndRemember(long id, byte[] content)
    {
        return Remember(id, content).Prompts;
    }

    public void Forget(long id)
    {
        _cache.TryRemove(id, out _);
    }

    public static Prompts Read(byte[] content)
    {
        return ReadAsset(content).Prompts;
    }

    internal static ParsedAsset Parse(byte[] content)
    {
        return ReadAsset(content);
    }

    public static bool HasComfyMetadata(byte[] content)
    {
        if (content.Length == 0)
            return false;
        if (VideoMetadataTemplate.IsMp4(content))
            return VideoMetadataTemplate.HasComfyMetadata(content);
        return ImageMetadataTemplate.HasComfyMetadata(content);
    }

    private ParsedAsset Remember(long id, byte[] content)
    {
        if (_cache.TryGetValue(id, out var cached))
            return cached;

        return _cache.GetOrAdd(id, _ => ReadAsset(content));
    }

    private static ParsedAsset ReadAsset(byte[] content)
    {
        if (VideoMetadataTemplate.IsMp4(content))
            return VideoMetadataTemplate.Read(content);
        return ImageMetadataTemplate.Read(content);
    }
}
