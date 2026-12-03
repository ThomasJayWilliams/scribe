namespace ComfyUI.Scribe.Server
{
    public sealed record ComfyCloudSettingsStatus
    {
        public bool Configured { get; init; }
        public string? MaskedKey { get; init; }
    }

    public sealed record ComfyCloudApiKeyRequest
    {
        public string? ApiKey { get; init; }
    }

    public sealed record ComfyCloudConnectionTestResult
    {
        public bool Ok { get; init; }
        public string? Message { get; init; }
    }

    public sealed record ComfyCloudJobViewModel
    {
        public long Id { get; init; }
        public string CloudJobId { get; init; } = string.Empty;
        public long SourceAssetId { get; init; }
        public string Status { get; init; } = string.Empty;
        public double? Progress { get; init; }
        public string? ProgressMessage { get; init; }
        public string? ErrorMessage { get; init; }
        public long CreatedAt { get; init; }
        public long UpdatedAt { get; init; }
        public IReadOnlyList<long>? IngestedAssetIds { get; init; }
    }
}
