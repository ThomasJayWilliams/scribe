namespace Scribe.Server
{
    public sealed class ModelListRequest
    {
        public string? Search { get; set; }
        public bool HideNSFW { get; set; }
        public long? TagId { get; set; }
        public int PageSize { get; set; } = 50;
        public int PageNumber { get; set; } = 1;
    }

    public sealed class ModelFromCivitAiRequest
    {
        public string? Url { get; set; }
    }

    public sealed class ModelCreateRequest
    {
        public string? Name { get; set; }
        public bool IsNSFW { get; set; }
        public string? Description { get; set; }
        public long? CivitAIId { get; set; }
        public string? CivitAIURL { get; set; }
        /// <summary>Tag names; omitted/empty → no tags. Same catalog as assets/workflows.</summary>
        public string[]? Tags { get; set; }
    }

    /// <summary>
    /// Full replace of editable Model fields (SPA sends the complete form).
    /// Null/blank Description and CivitAI fields clear those columns.
    /// Tags omitted/empty clears ModelTags (same clearing semantics as assets).
    /// </summary>
    public sealed class ModelUpdateRequest
    {
        public string? Name { get; set; }
        public bool IsNSFW { get; set; }
        public string? Description { get; set; }
        public long? CivitAIId { get; set; }
        public string? CivitAIURL { get; set; }
        public string[]? Tags { get; set; }
    }

    public sealed class ModelVersionCreateRequest
    {
        public string? Name { get; set; }
        public string? ModelType { get; set; }
        public string? TriggerWords { get; set; }
        public string? Filename { get; set; }
        public long? CivitAIId { get; set; }
        public string? CivitAIURL { get; set; }
        public string? ReleaseDate { get; set; }
    }

    /// <summary>
    /// Full replace of editable version fields (SPA sends the complete form).
    /// Null/blank optional fields clear those columns. Thumbnail is separate (upload/clear).
    /// </summary>
    public sealed class ModelVersionUpdateRequest
    {
        public string? Name { get; set; }
        public string? ModelType { get; set; }
        public string? TriggerWords { get; set; }
        public string? Filename { get; set; }
        public long? CivitAIId { get; set; }
        public string? CivitAIURL { get; set; }
        public string? ReleaseDate { get; set; }
        public bool ClearThumbnail { get; set; }
    }
}
