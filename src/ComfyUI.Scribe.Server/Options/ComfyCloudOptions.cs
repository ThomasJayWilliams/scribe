namespace ComfyUI.Scribe.Server
{
    public sealed class ComfyCloudOptions
    {
        public const string SectionName = "ComfyCloud";

        /// <summary>Base URL for Comfy Cloud (no trailing slash).</summary>
        public string BaseUrl { get; set; } = "https://cloud.comfy.org";
    }
}
