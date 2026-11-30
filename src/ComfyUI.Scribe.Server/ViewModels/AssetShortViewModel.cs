namespace ComfyUI.Scribe.Server
{
    public sealed record AssetShortViewModel
    {
        public required long Id { get; set; }
        public required string ThumbnailStorageKey { get; set; }
        public bool IsNSFW { get; set; }
        public bool IsVideo { get; set; }
    }
}