namespace ComfyUI.Scribe.Server
{
    public static class GeneralConstants
    {
        public const long MaxUploadBytes = 1024L * 1024L * 1024L;
        public static readonly string[] SupportedMediaTypes = [
            "360", "3FR", "3G2", "3GP", "ACR", "AI", "ARQ", "ARW", "ASF",
            "AVI", "AVIF", "BMP", "BPG", "BTF", "CR2", "CR3", "CRM", "CRW",
            "CS1", "CUR", "CZI", "DCM", "DCP", "DCR", "DNG", "DPX", "DV", "DVB",
            "DVR-MS", "EPS", "ERF", "EXR", "EXIF", "EXV", "FFF", "FITS", "FLA",
            "FLIF", "FLV", "FPX", "GIF", "GLV", "GPR", "HDP", "HDR", "HEIC", "HEIF",
            "ICO", "IIQ", "INSP", "INSV", "J2C", "JNG", "JP2", "JPEG", "JXL", "K25",
            "KDC", "MEF", "MIE", "MIF3", "MIFF", "MNG", "MOS", "MOV", "MP4", "MPG",
            "MPO", "MRW", "M2TS", "M4A/V", "MKA", "MKS", "MKV", "MQV", "MXF", "NEF",
            "NRW", "ORF", "ORI", "PBM", "PCD", "PCX", "PEF", "PFM", "PGF", "PGM",
            "PICT", "PNG", "PPM", "PS", "PSB", "PSD", "PSP", "QTIF", "RAF", "RAW",
            "R3D", "RW2", "RWL", "SR2", "SRF", "SRW", "SVG", "THM", "TIFF", "WDP",
            "WEBP", "WEBM", "WMV", "WPG", "WTV", "X3F", "XCF", "XISF"
        ];
    }
}