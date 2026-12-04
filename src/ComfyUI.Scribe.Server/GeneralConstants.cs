namespace ComfyUI.Scribe.Server
{
    public static class GeneralConstants
    {
        public const long MaxUploadBytes = 1024L * 1024L * 1024L;

        /// <summary>
        /// Max files accepted in one <c>POST /api/assets/batch</c> request.
        /// Clients should chunk larger selections (recommended chunk size: 25).
        /// </summary>
        public const int MaxBatchUploadFiles = 30;

        /// <summary>
        /// Max files the Add modal will queue client-side before upload.
        /// </summary>
        public const int MaxClientUploadQueue = 1000;

        public static readonly string[] SupportedMediaTypes = [
            "BMP", "CUR", "EXR", "GIF", "ICO", "JPEG", "PBM", "PGM",
            "PPM", "PNG", "TIFF", "WEBP", "3GP", "3G2", "ASF", "AVI",
            "DV", "FLV", "F4V", "M2TS", "M4V", "MKV", "MOV", "MP4",
            "MPG", "MXF", "OGV", "WEBM"
        ];

        /// <summary>
        /// Case-insensitive O(1) lookup used on the upload hot path.
        /// </summary>
        public static readonly HashSet<string> SupportedMediaTypeSet =
            new(SupportedMediaTypes, StringComparer.InvariantCultureIgnoreCase);
    }
}