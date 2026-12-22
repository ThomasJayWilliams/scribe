namespace Scribe.Server
{
    public sealed class SeaweedFSOptions
    {
        public string? ContentRootPath { get; set; }

        /// <summary>%LocalAppData%\Scribe — volume data + process registry (not the weed.exe folder).</summary>
        public string? UserDataRootPath { get; set; }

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

        /// <summary>Directory that contains weed.exe (install / publish tree).</summary>
        public string ResolveWeedWorkingDirectory()
        {
            if (Path.IsPathRooted(WeedWorkingDirName))
            {
                return WeedWorkingDirName;
            }

            var root = ContentRootPath ?? ProcessDirectory.GetCurrentOrBase();
            return Path.Combine(root, WeedWorkingDirName);
        }

        /// <summary>Seaweed volume/raft data under LocalAppData (migrated from install folder).</summary>
        public string ResolveDataDirectory()
        {
            if (!string.IsNullOrWhiteSpace(UserDataRootPath))
            {
                return Path.Combine(UserDataRootPath, "seaweed", DataDirName);
            }

            return Path.Combine(ResolveWeedWorkingDirectory(), DataDirName);
        }

        public string ResolveProcessRegistryPath()
        {
            if (Path.IsPathRooted(ProcessRegistryPath))
            {
                return ProcessRegistryPath;
            }

            if (!string.IsNullOrWhiteSpace(UserDataRootPath))
            {
                return Path.Combine(UserDataRootPath, "seaweed", ProcessRegistryPath);
            }

            return Path.Combine(ResolveWeedWorkingDirectory(), ProcessRegistryPath);
        }
    }
}
