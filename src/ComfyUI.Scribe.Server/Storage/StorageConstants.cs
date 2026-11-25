namespace ComfyUI.Scribe.Server
{
    public static class StorageConstants
    {
        public const string MasterHealthRoute = "/cluster/status";
        public const string MasterHealthResponse = "Leader";
        public const string MasterHealthAltResponse = "IsLeader";
        public const string VolumeStatusRoute = "/dir/status";
        public const string ModelsCollection = "scribe-models";
        public const string AssetsCollection = "scribe-assets";

    }
}