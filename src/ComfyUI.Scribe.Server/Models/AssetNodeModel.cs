using System.Text.Json;

namespace ComfyUI.Scribe.Server
{
    public class AssetNodeModel
    {
        public long Id { get; set; }
        public string? ComfyUIId { get; set; }
        public string? Title { get; set; }
        public string? ClassType { get; set; }
        public JsonDocument? Inputs { get; set; }
    }
}