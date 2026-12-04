namespace ComfyUI.Scribe.Server
{
    public sealed class ComfyCloudOptions
    {
        public const string SectionName = "ComfyCloud";

        public const string DefaultBaseUrl = "https://cloud.comfy.org";

        /// <summary>Default / fallback base URL (no trailing slash). Overridden by Settings.</summary>
        public string BaseUrl { get; set; } = DefaultBaseUrl;
    }
}
