namespace ComfyUI.Scribe.Server
{
    public sealed record AssetNodeViewModel
    {
        public long Id { get; set; }
        public long AssetId { get; set; }
        public long ComfyUIId { get; set; }
        public string? Title { get; set; }
        public string? ClassType { get; set; }
        public string? Inputs { get; set; }
    }
}