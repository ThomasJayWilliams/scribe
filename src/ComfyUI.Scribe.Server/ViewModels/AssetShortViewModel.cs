namespace ComfyUI.Scribe.Server
{
    public sealed record AssetShortViewModel
    {
        public long Id { get; set; }
        public required string ThumbnailUrl { get; set; }
        public bool IsNSFW { get; set; }
        public bool IsVideo { get; set; }
    }
}