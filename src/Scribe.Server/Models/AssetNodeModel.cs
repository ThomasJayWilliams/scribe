using System.Text.Json;

namespace Scribe.Server
{
    public class AssetNodeModel
    {
        public long Id { get; set; }
        public string? ComfyUIId { get; set; }
        public string? Title { get; set; }
        public string? ClassType { get; set; }
        /// <summary>
        /// Cloned JsonElement (not a living JsonDocument) so readers can dispose parse buffers.
        /// </summary>
        public JsonElement? Inputs { get; set; }
    }
}