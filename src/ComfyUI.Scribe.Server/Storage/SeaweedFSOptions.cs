namespace ComfyUI.Scribe.Server
{
    public sealed class SeaweedFSOptions
    {
        public string? ContentRootPath { get; set; }

        public required string Host { get; init; }
        public int MasterPort { get; init; }
        public int VolumePort { get; init; }
        public int FilerPort { get; init; }
        public required string WeedPath { get; init; }
        public required string DataDir { get; init; }
        public required string ModelsDirName { get; init; }
        public required string AssetsDirName { get; init; }
        public required string ProcessRegistryPath { get; init; }
        public int MaxVolumes { get; init; }

        public string MasterUrl => Host + ":" + MasterPort;
        public string VolumeUrl => Host + ":" + VolumePort;
        public string FilerUrl => Host + ":" + FilerPort;
    }
}
