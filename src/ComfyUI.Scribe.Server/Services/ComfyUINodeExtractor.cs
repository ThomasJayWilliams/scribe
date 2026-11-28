using System.Text.Json;
using MetadataExtractor;

namespace ComfyUI.Scribe.Server
{
    public static class ComfyUINodeExtractor
    {
        public static IEnumerable<AssetNodeModel>? ExtractNodes(byte[] content)
        {
            ArgumentNullException.ThrowIfNull(content);

            if (content.Length < 8)
            {
                return null;
            }

            try
            {
                using var stream = new MemoryStream(content, writable: false);
                var directories = ImageMetadataReader.ReadMetadata(stream);

                foreach (var directory in directories)
                {
                    // Generic metadata and XMP tags.
                    foreach (var tag in directory.Tags)
                    {
                        if (!string.IsNullOrWhiteSpace(tag.Description) &&
                            ContainsPrompt(tag.Description))
                        {
                            // trim "prompt: " before sending
                            return ParseNodes(tag.Description.Substring(8));
                        }
                    }
                }
            }
            catch (Exception e)
            {
                throw new ServerException(ErrorCode.FailedToParseComfyUIPrompt, e.Message);
            }

            return null;
        }

        private static bool ContainsPrompt(string? description)
        {
            if (string.IsNullOrWhiteSpace(description))
                return false;

            return description.Trim().Contains(
                "prompt:",
                StringComparison.OrdinalIgnoreCase);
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
                    Inputs = property.Value
                        .GetProperty("inputs")
                        .GetRawText()
                };
            }
        }
    }
}
