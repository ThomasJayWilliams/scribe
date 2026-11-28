namespace ComfyUI.Scribe.Server
{
    public sealed record AssetViewModel
    {
        public long Id { get; set; }
        public string? FileName { get; set; }
        public string? FileType { get; set; }
        public bool IsNSFW { get; set; }
        public long SizeBytes { get; set; }
        public string? Comment { get; set; }
        public int PixelWidth { get; set; }
        public int PixelHeight { get; set; }
        public double? DurationSeconds { get; set; }
        public string? Megapixels { get; set; }
        public IEnumerable<AssetNodeModel>? Nodes { get; set; }
    }
}