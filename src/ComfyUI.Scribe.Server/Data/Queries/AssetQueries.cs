namespace ComfyUI.Scribe.Server
{
    public sealed class AssetQueries
    {
        private readonly ExiftoolWrapper _exiftoolWrapper;

        public AssetQueries(ExiftoolWrapper exiftoolWrapper)
        {
            _exiftoolWrapper = exiftoolWrapper;
        }

        public Task<AssetViewModel> PreviewAssetAsync(IFormFile file, CancellationToken cancellationToken)
        {
            return _exiftoolWrapper.PreviewAssetAsync(file, cancellationToken);
        }
    }
}
