namespace ComfyUI.Scribe.Server
{
    public sealed record AssetPublishResult(byte[] Content, string MimeType, string FileName);
}
