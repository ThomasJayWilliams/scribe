namespace ComfyUI.Scribe.Server
{
    public sealed class TagGetRequest
    {
        public string? Name { get; set; } = null;
        public int PageSize { get; set; } = 50;
        public int PageNumber { get; set; } = 1;
    }
}