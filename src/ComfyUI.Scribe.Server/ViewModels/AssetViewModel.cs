namespace ComfyUI.Scribe.Server
{
    public sealed record AssetViewModel
    {
        public long Id { get; set; }
        public required string FileName { get; set; }
        public required string FileType { get; set; }
        public bool IsNSFW { get; set; }
        public long SizeBytes { get; set; }
        public string? Comment { get; set; }
        public short PixelWidth { get; set; }
        public short PixelHeight { get; set; }
        public int? DurationSeconds { get; set; }
        public string? Megapixels { get; set; }
        public IEnumerable<AssetNodeViewModel>? Nodes { get; set; }
    }
}