namespace ComfyUI.Scribe.Server
{
    /// <summary>
    /// Position of an asset in the current filtered gallery order, plus optional neighbor cards.
    /// Matches v1 GET /api/files/{id}/place shape (index/total/previous/next).
    /// </summary>
    public sealed record AssetPlaceViewModel
    {
        public long? Index { get; init; }
        public long Total { get; init; }
        public AssetShortViewModel? Previous { get; init; }
        public AssetShortViewModel? Next { get; init; }
    }
}
