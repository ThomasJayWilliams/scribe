namespace ComfyUI.Scribe.Server
{
    /// <summary>
    /// Single-asset upload outcome. When <see cref="SkippedDuplicate"/> is true,
    /// <see cref="Asset"/> is null, <see cref="ExistingAssetId"/> points at the library
    /// original, and <see cref="FileName"/> names the skipped upload.
    /// </summary>
    public sealed record AssetUploadResult
    {
        public AssetViewModel? Asset { get; init; }
        public bool SkippedDuplicate { get; init; }
        /// <summary>Id of the existing library asset when this upload was a content-hash duplicate.</summary>
        public long ExistingAssetId { get; init; }
        public string? FileName { get; init; }
    }
}
