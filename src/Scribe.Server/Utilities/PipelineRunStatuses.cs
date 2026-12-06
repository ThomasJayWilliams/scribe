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
}
