namespace ComfyUI.Scribe.Server.Media;

public sealed class ModelThumbnails
{
    private readonly ImageThumbnails _inner = new();

    public Task<byte[]?> EnsureAsync(long id, string contentType, byte[] content, CancellationToken cancellationToken)
    {
        return _inner.EnsureAsync(id, contentType, content, cancellationToken);
    }

    public bool TryGet(long id, out byte[] jpeg)
    {
        return _inner.TryGet(id, out jpeg);
    }

    public void Forget(long id)
    {
        _inner.Forget(id);
    }
}
