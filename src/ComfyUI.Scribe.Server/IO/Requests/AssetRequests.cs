namespace ComfyUI.Scribe.Server
{
    public sealed record AssetAddRequest
    {
        public required IFormFile File { get; init; }
        public string? Comment { get; set; }
        public bool IsNSFW { get; set; }
        public string[]? Tags { get; set; }
    }

    /// <summary>
    /// Multipart batch upload. Shared Comment/IsNSFW/Tags apply to every file.
    /// Form field name for files: <c>Files</c> (repeated). Cap: <see cref="GeneralConstants.MaxBatchUploadFiles"/>.
    /// </summary>
    public sealed class AssetBatchAddRequest
    {
        public List<IFormFile> Files { get; set; } = [];
        public string? Comment { get; set; }
        public bool IsNSFW { get; set; }
        public string[]? Tags { get; set; }
    }

    public sealed record AssetUpdateRequest
    {
        public string? Comment { get; set; }
        public bool? IsNSFW { get; set; }
        public string[]? Tags { get; set; }
    }

    public sealed class AssetShortGetRequest
    {
        public string? Search { get; set; } = null;
        public AssetFilter? Filter { get; set; } = null;
        public int PageSize { get; set; } = 50;
        public int PageNumber { get; set; } = 1;
    }

    public sealed record AssetFilter
    {
        public long? TagId { get; set; } = null;
        public bool HideNSFW { get; set; } = false;
        public MediaKind? MediaKind { get; set; } = null;
        public long? From { get; set; } = null;
        public long? To { get; set; } = null;
    }
}
