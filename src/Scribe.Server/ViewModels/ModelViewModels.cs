namespace Scribe.Server
{
    public sealed record ModelShortViewModel
    {
        public long Id { get; init; }
        public string Name { get; init; } = "";
        public bool IsNSFW { get; init; }
        public string? ThumbnailStorageKey { get; init; }
        public string? LatestVersionName { get; init; }
        public string? LatestModelType { get; init; }
        public long? LatestVersionId { get; init; }
        public IReadOnlyList<TagViewModel> Tags { get; set; } = [];
    }

    public sealed record ModelVersionViewModel
    {
        public long Id { get; init; }
        public long ModelId { get; init; }
        public string Name { get; init; } = "";
        /// <summary>Full preview image (Filer), parallel to asset primary blob.</summary>
        public string? ImageStorageKey { get; init; }
        public string? ThumbnailStorageKey { get; init; }
        public string ModelType { get; init; } = "";
        public string? TriggerWords { get; init; }
        public string Filename { get; init; } = "";
        public long? CivitAIId { get; init; }
        public string? CivitAIURL { get; init; }
        /// <summary>ISO-8601 UTC when set (CivitAI publishedAt / manual).</summary>
        public string? ReleaseDate { get; init; }
        /// <summary>Raw CivitAI modelVersion JSON when imported.</summary>
        public string? CivitAIPayload { get; init; }
    }

    public sealed record ModelViewModel
    {
        public long Id { get; init; }
        public string Name { get; init; } = "";
        public bool IsNSFW { get; init; }
        /// <summary>May contain CivitAI HTML; SPA sanitizes on render.</summary>
        public string? Description { get; init; }
        public long? CivitAIId { get; init; }
        public string? CivitAIURL { get; init; }
        /// <summary>Raw CivitAI GET /models/{id} JSON when imported.</summary>
        public string? CivitAIPayload { get; init; }
        public IReadOnlyList<TagViewModel> Tags { get; set; } = [];
        public IReadOnlyList<ModelVersionViewModel> Versions { get; init; } = [];
        public string? ThumbnailStorageKey { get; init; }
        public string? ImageStorageKey { get; init; }
        public long? LatestVersionId { get; init; }
    }

    /// <summary>Asset Links “Used models” match: version Filename → library model.</summary>
    public sealed record ModelFilenameMatchViewModel
    {
        public long ModelId { get; init; }
        public string ModelName { get; init; } = "";
        public long VersionId { get; init; }
        public string VersionName { get; init; } = "";
        public string Filename { get; init; } = "";
        public string ModelType { get; init; } = "";
        public bool IsNSFW { get; init; }
    }

    public sealed class ModelFilenamesRequest
    {
        public string[]? Filenames { get; set; }
    }

    public sealed record CivitAiSettingsStatus
    {
        public bool Configured { get; init; }
        public string? MaskedKey { get; init; }
    }

    public sealed record CivitAiApiKeyRequest
    {
        public string? ApiKey { get; init; }
    }
}
