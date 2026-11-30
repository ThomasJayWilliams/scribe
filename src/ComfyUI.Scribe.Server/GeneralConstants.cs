namespace ComfyUI.Scribe.Server
{
    public static class GeneralConstants
    {
        public const long MaxUploadBytes = 1024L * 1024L * 1024L;

        public static readonly string[] SupportedMediaTypes = [
            "BMP", "CUR", "EXR", "GIF", "ICO", "JPEG", "PBM", "PGM",
            "PPM", "PNG", "TIFF", "WEBP", "3GP", "3G2", "ASF", "AVI",
            "DV", "FLV", "F4V", "M2TS", "M4V", "MKV", "MOV", "MP4",
            "MPG", "MXF", "OGV", "WEBM"
        ];
    }
}