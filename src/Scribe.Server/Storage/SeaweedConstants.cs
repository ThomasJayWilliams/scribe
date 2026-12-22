namespace Scribe.Server
{
    public static class SeaweedConstants
    {
        public const string MasterStatusRoute = "cluster/status";
        public const string ReadyRoute = "readyz";
        public const string HealthRoute = "healthz";
        public const string ClusterRoute = "cluster";
        public const string StatusRoute = "status";

        /// <summary>Stable advertised address for the local desktop SeaweedFS process.</summary>
        public const string LoopbackIp = "127.0.0.1";
    }
}
