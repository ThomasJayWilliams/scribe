namespace ComfyUI.Scribe.Server
{
    public sealed record AssetBatchUploadResult
    {
        public required IReadOnlyList<AssetBatchItemResult> Results { get; init; }
        public int Succeeded { get; init; }
        public int Failed { get; init; }
        public int SkippedDuplicates { get; init; }
        /// <summary>
        /// Filenames skipped because they matched an existing content hash
        /// when <c>IgnoreDuplicates</c> was set on the request.
        /// </summary>
        public IReadOnlyList<string> DuplicateFileNames { get; init; } = [];
    }

    public sealed record AssetBatchItemResult
    {
        public int Index { get; init; }
        public string? FileName { get; init; }
        public bool Ok { get; init; }
        public bool SkippedDuplicate { get; init; }
        /// <summary>Id of the existing library asset when this item was a content-hash duplicate.</summary>
        public long ExistingAssetId { get; init; }
        public AssetViewModel? Asset { get; init; }
        public JsonError? Error { get; init; }
    }
}
