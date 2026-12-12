namespace Scribe.Server
{
    /// <summary>
    /// Shared Filer object-key naming used by asset and model-version thumbnails.
    /// Pattern: <c>{folder}/{activeDir}/{last3}_t_{prev3}_{8hexGuid}</c>
    /// (assets use <c>_a_</c> for the primary blob key).
    /// </summary>
    public static class StorageKeyNaming
    {
        public static string BuildFileName(string kindMarker)
        {
            var unixTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
            var firstPart = unixTime.AsSpan(unixTime.Length - 3, 3);
            var secondPart = unixTime.AsSpan(unixTime.Length - 6, 3);
            var unique = Guid.NewGuid().ToString("N")[..8];
            return $"{firstPart}_{kindMarker}_{secondPart}_{unique}";
        }

        public static string BuildKey(string folder, long activeDir, string kindMarker)
            => $"{folder}/{activeDir}/{BuildFileName(kindMarker)}";
    }
}
