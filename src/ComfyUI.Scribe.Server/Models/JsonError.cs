namespace ComfyUI.Scribe.Server
{
    public sealed record JsonError
    {
        public ErrorCode? Code { get; init; }
        public string? Message { get; init; }

        public JsonError(ErrorCode? code, string? message = default)
        {
            Code = code;
            Message = message;
        }
    }
}
