using System.Text.Json;

namespace ComfyUI.Scribe.Server
{
    public sealed class AssetQueries
    {
        private readonly ExiftoolWrapper _exiftoolWrapper;

        public AssetQueries(ExiftoolWrapper exiftoolWrapper)
        {
            _exiftoolWrapper = exiftoolWrapper;
        }

        public async Task<AssetViewModel> PreviewAssetAsync(IFormFile file, CancellationToken cancellationToken)
        {
            var result = new AssetViewModel
            {
                FileName = file.FileName,
                SizeBytes = file.Length
            };

            var metadata = await _exiftoolWrapper.GetMetadataAsync(file, cancellationToken);

            if (string.IsNullOrWhiteSpace(metadata))
            {
                return result;
            }

            var fileMetadata = JsonDocument.Parse(metadata);

            if (fileMetadata is null)
            {
                return result;
            }

            var tags = fileMetadata.RootElement
                .EnumerateArray()
                .FirstOrDefault();

            result.FileType = tags.GetProperty(ExiftoolWrapper.FileTypePropertyName).GetString();
            result.MIMEType = tags.GetProperty(ExiftoolWrapper.MIMETypePropertyName).GetString();
            result.PixelWidth = tags.GetProperty(ExiftoolWrapper.WidthPropertyName).GetInt32();
            result.PixelHeight = tags.GetProperty(ExiftoolWrapper.HeightPropertyName).GetInt32();
            result.Megapixels = tags.GetProperty(ExiftoolWrapper.MegapixelsPropertyName).GetDouble();

            if (tags.TryGetProperty(ExiftoolWrapper.DurationPropertyName, out var durationElem))
            {
                result.DurationSeconds = durationElem.GetDouble();
            }

            if (tags.TryGetProperty(ExiftoolWrapper.VideoFrameRatePropertyName, out var frameRateElem))
            {
                result.FrameRate = frameRateElem.GetDouble();
            }

            if (tags.TryGetProperty(ExiftoolWrapper.PromptPropertyName, out var promptElem))
            {
                var prompt = promptElem.GetString();

                if (!string.IsNullOrWhiteSpace(prompt))
                {
                    result.ComfyUINodes = ParseNodes(prompt);
                }
            }

            return result;
        }

        private static IEnumerable<AssetNodeModel> ParseNodes(string json)
        {
            using var document = JsonDocument.Parse(json);

            var nodes = new List<AssetNodeModel>();
            var jsonSettings = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            foreach (var property in document.RootElement.EnumerateObject())
            {
                yield return new AssetNodeModel
                {
                    ComfyUIId = property.Name,
                    Title = property.Value
                        .GetProperty("_meta")
                        .GetProperty("title")
                        .GetString(),
                    ClassType = property.Value
                        .GetProperty("class_type")
                        .GetString(),
                    Inputs = JsonDocument.Parse(property.Value
                        .GetProperty("inputs")
                        .GetRawText())
                };
            }
        }
    }
}
