using Microsoft.Data.Sqlite;
using MetadataExtractor;
using System.Text;
using static ComfyUI.Scribe.Server.DataConstants;
using MetadataExtractor.Formats.Exif;
using System.Text.Json;

namespace ComfyUI.Scribe.Server
{
    public sealed class AssetQueries
    {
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
                FileName = file.FileName,
                FileType = file.ContentType,
                SizeBytes = file.Length
            };
            
            string? prompt = null;

            foreach (var directory in ImageMetadataReader.ReadMetadata(file.OpenReadStream()))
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

            if (!string.IsNullOrWhiteSpace(prompt))
            {
                result.Nodes = ParseNodes(prompt);
            }

            return result;
        }

        private static List<AssetNodeViewModel> ParseNodes(string json)
        {
            using var document = JsonDocument.Parse(json);

            var nodes = new List<AssetNodeViewModel>();
            var jsonSettings = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            foreach (var property in document.RootElement.EnumerateObject())
            {
                var node = new AssetNodeViewModel();

                node.ComfyUIId = long.Parse(property.Name);
                node.Title = property.Value
                    .GetProperty("_meta")
                    .GetProperty("title")
                    .GetString();
                node.ClassType = property.Value
                    .GetProperty("class_type")
                    .GetString();
                node.Inputs = property.Value
                    .GetProperty("inputs")
                    .GetRawText();

                nodes.Add(node);
            }

            return nodes;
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
    }
}
