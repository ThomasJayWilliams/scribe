namespace ComfyUI.Scribe.Server.Storage;

public sealed class VolumeStorageException : Exception
{
    public VolumeStorageException(string message, int statusCode = StatusCodes.Status503ServiceUnavailable)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }
}
