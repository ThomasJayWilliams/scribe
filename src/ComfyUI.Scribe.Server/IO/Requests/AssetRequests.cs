namespace ComfyUI.Scribe.Server
{
    public sealed record AssetAddRequest
    {
        public required IFormFile File { get; init; }
        public string? Comment { get; set; }
        public bool IsNSFW { get; set; }
    }

    public sealed class AssetShortGetRequest
    {
        public string? Search { get; set; } = null;
        public long? TagId { get; set; } = null;
        public bool HideNSFW { get; set; }
        public MediaKind? MediaKind { get; set; } = null;
        public long? From { get; set; } = null;
        public long? To { get; set; } = null;
        public int PageSize { get; set; } = 50;
        public int PageNumber { get; set; } = 1;
    }
}
