using System.Diagnostics;
using System.Text.Json;

namespace ComfyUI.Scribe.Server
{
    public sealed class ExiftoolWrapper
    {
        public const string ConfigurationSectionName = "Exiftool";
        public const string ExecutableRelativePathPropertyName = "ExecutableRelativePath";

        public const string FileTypePropertyName = "FileType";
        public const string MIMETypePropertyName = "MIMEType";
        public const string DurationPropertyName = "MediaDuration";
        public const string VideoFrameRatePropertyName = "VideoFrameRate";
        public const string WidthPropertyName = "ImageWidth";
        public const string HeightPropertyName = "ImageHeight";
        public const string MegapixelsPropertyName = "Megapixels";
        public const string PromptPropertyName = "Prompt";
        public const string WorkflowPropertyName = "Workflow";

        private readonly string _executablePath;

        public ExiftoolWrapper(IConfiguration configuration, IWebHostEnvironment environment)
        {
            var exePath = configuration
                .GetSection(ConfigurationSectionName)
                .GetValue<string>(ExecutableRelativePathPropertyName);

            if (string.IsNullOrWhiteSpace(exePath))
            {
                throw new InvalidOperationException("Missing Exiftool configuration section or property.");
            }

            var path = Path.Combine(environment.ContentRootPath, exePath);

            if (!File.Exists(path))
            {
                throw new InvalidOperationException("exiftool.exe is not found.");
            }

            _executablePath = path;
        }

        public async Task<string> GetMetadataAsync(IFormFile file, CancellationToken cancellationToken)
        {
            var psi = new ProcessStartInfo
            {
                FileName = _executablePath,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            psi.ArgumentList.Add("-json");
            psi.ArgumentList.Add($"-{FileTypePropertyName}");
            psi.ArgumentList.Add($"-{MIMETypePropertyName}");
            psi.ArgumentList.Add($"-{MegapixelsPropertyName}");
            psi.ArgumentList.Add("-n");
            psi.ArgumentList.Add($"-{DurationPropertyName}");
            psi.ArgumentList.Add($"-{VideoFrameRatePropertyName}");
            psi.ArgumentList.Add($"-{PromptPropertyName}");
            psi.ArgumentList.Add($"-{WidthPropertyName}");
            psi.ArgumentList.Add($"-{HeightPropertyName}");
            psi.ArgumentList.Add("-");

            using var process = new Process { StartInfo = psi };

            process.Start();

            using var stream = file.OpenReadStream();

            var error = string.Empty;
            var output = string.Empty;

            try
            {
                await stream.CopyToAsync(process.StandardInput.BaseStream, cancellationToken);

                process.StandardInput.Close();

                output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
                error = await process.StandardError.ReadToEndAsync(cancellationToken);

                await process.WaitForExitAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                throw new ServerException(ErrorCode.FailedToExtractMetadata,
                    ex.Message, StatusCodes.Status400BadRequest);
            }

            if (process.ExitCode != 0)
            {
                throw new ServerException(ErrorCode.FailedToExtractMetadata,
                    error, StatusCodes.Status400BadRequest);
            }

            return output.Trim();
        }

        public async Task<AssetViewModel> PreviewAssetAsync(IFormFile file, CancellationToken cancellationToken)
        {
            var result = new AssetViewModel
            {
                FileName = file.FileName,
                SizeBytes = file.Length
            };

            var metadata = await GetMetadataAsync(file, cancellationToken);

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

            if (tags.TryGetProperty(FileTypePropertyName, out var fileTypeElem))
            {
                result.FileType = fileTypeElem.GetString();
            }

            if (tags.TryGetProperty(MIMETypePropertyName, out var mimeTypeElem))
            {
                result.MIMEType = mimeTypeElem.GetString();
            }

            if (tags.TryGetProperty(WidthPropertyName, out var widthElem))
            {
                result.PixelWidth = widthElem.GetInt32();
            }

            if (tags.TryGetProperty(HeightPropertyName, out var heightElem))
            {
                result.PixelHeight = heightElem.GetInt32();
            }

            if (tags.TryGetProperty(MegapixelsPropertyName, out var mpElem))
            {
                result.Megapixels = mpElem.GetDouble();
            }

            if (tags.TryGetProperty(DurationPropertyName, out var durationElem))
            {
                result.Duration = durationElem.GetDouble();
            }

            if (tags.TryGetProperty(VideoFrameRatePropertyName, out var frameRateElem))
            {
                result.FrameRate = frameRateElem.GetDouble();
            }

            if (tags.TryGetProperty(PromptPropertyName, out var promptElem))
            {
                result.ComfyUINodes = ParseNodes(promptElem.GetString());
            }

            return result;
        }

        public IEnumerable<AssetNodeModel>? ParseNodes(string? json)
        {
            if (!string.IsNullOrWhiteSpace(json))
            {
                using var document = JsonDocument.Parse(json);

                var nodes = new List<AssetNodeModel>();
                var jsonSettings = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                foreach (var property in document.RootElement.EnumerateObject())
                {
                    nodes.Add(new AssetNodeModel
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
                    });
                }

                return nodes;
            }

            return null;
        }
    }
}
