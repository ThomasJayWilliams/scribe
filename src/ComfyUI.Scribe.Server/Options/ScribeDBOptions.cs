namespace ComfyUI.Scribe.Server
{
    public sealed record ScribeDBOptions
    {
        public required string DatabasePath { get; init; }
    }
}