using System.Diagnostics;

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
    }
}
