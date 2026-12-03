namespace ComfyUI.Scribe.Server
{
    public sealed record TagViewModel
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Color { get; set; }
    }
}
