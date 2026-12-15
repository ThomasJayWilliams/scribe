namespace Scribe.Server
{
    public sealed class SeaweedFSOptions
    {
        public string? ContentRootPath { get; set; }

        public required string Host { get; init; }
        public int MasterPort { get; init; }
        public int VolumePort { get; init; }
        public int FilerPort { get; init; }
        public required string WeedExecutableName { get; init; }
        public required string WeedWorkingDirName { get; init; }
        public required string DataDirName { get; init; }
        public required string AssetsDirName { get; init; }
        public required string ProcessRegistryPath { get; init; }
        public int MaxVolumes { get; init; }

        public string MasterUrl => Host + ":" + MasterPort;
        public string VolumeUrl => Host + ":" + VolumePort;
        public string FilerUrl => Host + ":" + FilerPort;

        // Local desktop Filer is HTTP-only (loopback / LAN); not a public TLS endpoint.
        public string FilerBaseUrl =>
            new UriBuilder("http", Host, FilerPort).Uri.GetLeftPart(UriPartial.Authority); // NOSONAR S5332
    }
}
