namespace ComfyUI.Scribe.Server
{
    public sealed record AssetAddRequest
    {
        public required IFormFile File { get; init; }
        public string? Comment { get; set; }
        public bool IsNSFW { get; set; }
    }
}
