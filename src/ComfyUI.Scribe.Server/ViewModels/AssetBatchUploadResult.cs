namespace ComfyUI.Scribe.Server
{
    public sealed record AssetBatchUploadResult
    {
        public required IReadOnlyList<AssetBatchItemResult> Results { get; init; }
        public int Succeeded { get; init; }
        public int Failed { get; init; }
    }

    public sealed record AssetBatchItemResult
    {
        public int Index { get; init; }
        public string? FileName { get; init; }
        public bool Ok { get; init; }
        public AssetViewModel? Asset { get; init; }
        public JsonError? Error { get; init; }
    }
}
