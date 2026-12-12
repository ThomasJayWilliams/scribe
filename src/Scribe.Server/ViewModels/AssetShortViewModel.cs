namespace Scribe.Server
{
    public sealed record AssetShortViewModel
    {
        public long Id { get; set; }
        public string? FileName { get; set; }
        public string? ThumbnailStorageKey { get; set; }
        public string? AssetStorageKey { get; set; }
        public bool IsNSFW { get; set; }
        public bool IsVideo { get; set; }
    }
}