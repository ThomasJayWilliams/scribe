namespace ComfyUI.Scribe.Server
{
    public sealed class PagedResponse<TItem>
    {
        public IEnumerable<TItem>? Items { get; set; }
        public int TotalCount { get; set; }
    }
}
