namespace ComfyUI.Scribe.Server
{
    public sealed record AssetViewModel
    {
        public long Id { get; set; }
        public string? FileName { get; set; }
        public string? FileType { get; set; }
        public string? MIMEType { get; set; }
        public string? ContentHash { get; set; }
        public bool IsNSFW { get; set; }
        public long SizeBytes { get; set; }
        public string? Comment { get; set; }
        public string? AssetStorageKey { get; set; }
        public string? ThumbnailStorageKey { get; set; }
        public int PixelWidth { get; set; }
        public int PixelHeight { get; set; }
        public double? Duration { get; set; }
        public double? Megapixels { get; set; }
        public double? FrameRate { get; set; }
        public long UploadDate { get; set; }
        public bool HasWorkflow { get; set; }
        public bool HasPrompt { get; set; }
        public IEnumerable<AssetNodeModel>? ComfyUINodes { get; set; }
        public IEnumerable<TagViewModel>? Tags { get; set; }
    }
}