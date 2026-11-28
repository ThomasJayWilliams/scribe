using MetadataExtractor;
using MetadataExtractor.Formats.Png;
using MetadataExtractor.Formats.QuickTime;
using MetadataExtractor.Util;
using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace ComfyUI.Scribe.Server
{
    sealed record CommonMetadata
    {
        public int Width { get; init; }
        public int Height { get; init; }
        public double? Duration { get; init; }
        public string? FileType { get; init; }
    }

    public sealed class AssetQueries
    {
        private readonly FileType[] AllowedTypes =
        [
            FileType.Mp4, FileType.Png
        ];

        private readonly string _connectionString;

        public AssetQueries(ScribeDBOptions options)
        {
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = options.DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true
            }.ConnectionString;
        }

        public async Task<AssetViewModel> PreviewAssetAsync(IFormFile file, CancellationToken cancellationToken)
        {
            var result = new AssetViewModel
            {
                FileName = file.FileName
            };

            using var stream = file.OpenReadStream();
            var commonMetadata = ExtractCommonMetadata(stream);

            if (commonMetadata is null)
            {
                return result;
            }

            result.FileType = commonMetadata.FileType;
            result.PixelWidth = commonMetadata.Width;
            result.PixelHeight = commonMetadata.Height;
            result.DurationSeconds = commonMetadata.Duration;
            result.Megapixels = ((commonMetadata.Width * commonMetadata.Height) / 1000000).ToString();

            var prompt = ExtractPrompt(stream);

            if (!string.IsNullOrWhiteSpace(prompt))
            {
                result.Nodes = ParseNodes(prompt);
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
                    Inputs = property.Value
                        .GetProperty("inputs")
                        .GetRawText()
                };
            }
        }

        private static bool TryTextChunk(string? description, string prefix, out string? text)
        {
            text = null;

            if (description is null || !description.StartsWith(prefix, StringComparison.Ordinal))
            {
                return false;
            }

            var value = description[prefix.Length..];

            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            text = value;

            return true;
        }

        private string? ExtractPrompt(Stream stream)
        {
            stream.Position = 0;

            var contentType = FileTypeDetector.DetectFileType(stream);

            if (!AllowedTypes.Contains(contentType))
            {
                return null;
            }

            string? prompt = null;
            var directories = ImageMetadataReader.ReadMetadata(stream);

            if (contentType == FileType.Mp4)
            {
                foreach (var directory in directories)
                {
                    foreach (var tag in directory.Tags)
                    {
                        if (tag.Name.Equals("prompt",
                            StringComparison.OrdinalIgnoreCase))
                        {
                            return tag.Description;
                        }
                    }
                }

                return null;
            }

            else if (contentType == FileType.Png)
            {
                foreach (var directory in directories)
                {
                    if (!string.Equals(directory.Name, "PNG-tEXt", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    foreach (var tag in directory.Tags)
                    {
                        var description = tag.Description;

                        if (prompt is null && TryTextChunk(description, "prompt: ", out var promptText))
                        {
                            prompt = promptText;
                        }
                    }

                    if (prompt is not null)
                    {
                        break;
                    }
                }
            }

            return prompt;
        }

        private CommonMetadata? ExtractCommonMetadata(Stream stream)
        {
            stream.Position = 0;

            var contentType = FileTypeDetector.DetectFileType(stream);

            if (!AllowedTypes.Contains(contentType))
            {
                return null;
            }

            if (contentType == FileType.Png)
            {
                var directories = ImageMetadataReader.ReadMetadata(stream);
                var png = directories.OfType<PngDirectory>().FirstOrDefault()
                    ?? throw new InvalidDataException("Invalid PNG file.");

                return new CommonMetadata
                {
                    Width = png.GetInt32(PngDirectory.TagImageWidth),
                    Height = png.GetInt32(PngDirectory.TagImageHeight),
                    FileType = contentType.ToString().ToUpperInvariant()
                };
            }

            if (contentType == FileType.Mp4)
            {
                var directories = ImageMetadataReader.ReadMetadata(stream);
                var movie = directories
                    .OfType<QuickTimeMovieHeaderDirectory>()
                    .FirstOrDefault()
                    ?? throw new InvalidDataException("Invalid MP4 file.");
                var videoTrack = directories
                    .OfType<QuickTimeTrackHeaderDirectory>()
                    .FirstOrDefault()
                    ?? throw new InvalidDataException("Video track not found.");

                return new CommonMetadata
                {
                    Width = (int)videoTrack.GetDouble(
                        QuickTimeTrackHeaderDirectory.TagWidth),
                    Height = (int)videoTrack.GetDouble(
                        QuickTimeTrackHeaderDirectory.TagHeight),
                    Duration = ((TimeSpan)movie.GetObject(
                        QuickTimeMovieHeaderDirectory.TagDuration)!).TotalSeconds,
                    FileType = contentType.ToString().ToUpperInvariant()
                };
            }

            return null;
        }
    }
}
