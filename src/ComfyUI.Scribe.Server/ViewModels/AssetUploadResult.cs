namespace ComfyUI.Scribe.Server
{
    /// <summary>
    /// Single-asset upload outcome. When <see cref="SkippedDuplicate"/> is true,
    /// <see cref="Asset"/> is null and <see cref="FileName"/> names the skipped upload.
    /// </summary>
    public sealed record AssetUploadResult
    {
        public AssetViewModel? Asset { get; init; }
        public bool SkippedDuplicate { get; init; }
        public string? FileName { get; init; }
    }
}
