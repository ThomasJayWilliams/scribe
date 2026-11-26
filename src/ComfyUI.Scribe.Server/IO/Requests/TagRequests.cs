namespace ComfyUI.Scribe.Server
{
    public sealed class TagAddUpdateRequest
    {
        public string? Name { get; set; }
    }

    public sealed class TagBatchAddRequest
    {
        public TagAddUpdateRequest[]? Tags { get; set; }
    }

    public sealed class TagGetRequest
    {
        public string? Name { get; set; } = null;
        public int PageSize { get; set; } = 50;
        public int PageNumber { get; set; } = 1;

        public TagGetRequest(string? name, int? pageSize, int? pageNumber)
        {
            Name = name;
            PageSize = pageSize.HasValue ? pageSize.Value : PageSize;
            PageNumber = pageNumber.HasValue ? pageNumber.Value : PageNumber;
        }
    }
}