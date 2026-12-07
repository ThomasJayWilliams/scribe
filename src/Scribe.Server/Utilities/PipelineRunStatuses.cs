namespace Scribe.Server
{
    /// <summary>
    /// Chain status strings returned on <see cref="PipelineRunViewModel.Status"/>.
    /// </summary>
    public static class PipelineRunStatuses
    {
        public const string Running = "running";
        public const string Paused = "paused";
        public const string Completed = "completed";
        public const string Failed = "failed";
        public const string Cancelled = "cancelled";
    }

    /// <summary>Named limits for pipeline CRUD / progress queries.</summary>
    public static class PipelineLimits
    {
        public const int MaxStages = 32;
        /// <summary>Max jobs scanned when resolving a run window around an anchor job.</summary>
        public const int RunJobWindowLimit = 64;
        public const int DescriptionMaxLength = 500;
    }
}
