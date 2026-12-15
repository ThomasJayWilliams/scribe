using System.Diagnostics;
using System.Text.Json;

namespace Scribe.Server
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

        /// <summary>
        /// Marker printed by the second <c>-execute</c> pass so Add can set
        /// <see cref="AssetViewModel.HasWorkflow"/> without dumping the full Workflow JSON.
        /// </summary>
        public const string HasWorkflowMarkerPrefix = "ScribeHasWorkflow=";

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

        /// <summary>
        /// Materialize <paramref name="file"/> once, then run the path-based preview
        /// (HasWorkflow via flag, not full Workflow JSON on stdout).
        /// </summary>
        public async Task<AssetViewModel> PreviewAssetAsync(IFormFile file, CancellationToken cancellationToken)
        {
            var tempPath = Path.Combine(Path.GetTempPath(), $"scribe-exif-{Guid.NewGuid():N}");
            try
            {
                await using (var input = file.OpenReadStream())
                await using (var output = File.Create(tempPath))
                {
                    await input.CopyToAsync(output, cancellationToken);
                }

                return await PreviewAssetAsync(tempPath, file.FileName, file.Length, cancellationToken);
            }
            finally
            {
                TryDelete(tempPath);
            }
        }

        /// <summary>
        /// Read Add-path metadata from an on-disk file. Requests Prompt (for nodes) but only a
        /// boolean HasWorkflow marker — avoids shipping multi‑MB Workflow JSON through stdout/JSON parse.
        /// </summary>
        public async Task<AssetViewModel> PreviewAssetAsync(
            string filePath,
            string? fileName,
            long sizeBytes,
            CancellationToken cancellationToken)
        {
            var result = new AssetViewModel
            {
                FileName = fileName,
                SizeBytes = sizeBytes
            };

            var (metadata, hasWorkflow) = await GetMetadataAsync(filePath, cancellationToken);
            result.HasWorkflow = hasWorkflow;

            if (string.IsNullOrWhiteSpace(metadata))
            {
                return result;
            }

            using var fileMetadata = JsonDocument.Parse(metadata);

            var tags = fileMetadata.RootElement
                .EnumerateArray()
                .FirstOrDefault();

            ApplyCommonMetadataTags(result, tags);

            if (TryGetMetadataTag(tags, PromptPropertyName, out var promptElem))
            {
                var prompt = MetadataTagText(promptElem);
                result.HasPrompt = !string.IsNullOrWhiteSpace(prompt);
                result.ComfyUINodes = ParseNodes(prompt);
            }

            return result;
        }

        /// <summary>
        /// ExifTool JSON (no Workflow) plus a trailing <c>ScribeHasWorkflow=0|1</c> line from <c>-execute</c>.
        /// </summary>
        public async Task<(string Json, bool HasWorkflow)> GetMetadataAsync(
            string filePath,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                throw new ServerException(ErrorCode.FailedToExtractMetadata,
                    "ExifTool could not read this asset.", StatusCodes.Status400BadRequest);
            }

            var psi = new ProcessStartInfo
            {
                FileName = _executablePath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            // Pass 1: structural tags + Prompt (needed for AssetNodes). No -Workflow.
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
            psi.ArgumentList.Add(filePath);

            // Pass 2: presence only — print 0/1, never the Workflow body.
            psi.ArgumentList.Add("-execute");
            psi.ArgumentList.Add("-q");
            psi.ArgumentList.Add("-q");
            psi.ArgumentList.Add("-f");
            psi.ArgumentList.Add("-p");
            // Print 0/1 only — never the Workflow body (can be multi‑MB Comfy JSON).
            psi.ArgumentList.Add(
                HasWorkflowMarkerPrefix + "${Workflow;$_=($_ and length($_) and $_ ne '-')?1:0}");
            psi.ArgumentList.Add(filePath);

            using var process = new Process { StartInfo = psi };

            if (!process.Start())
            {
                throw new ServerException(ErrorCode.FailedToExtractMetadata,
                    "ExifTool could not be started.", StatusCodes.Status400BadRequest);
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                TryKill(process);
                throw;
            }
            catch (Exception)
            {
                TryKill(process);
                throw new ServerException(ErrorCode.FailedToExtractMetadata,
                    "ExifTool failed while reading this asset.", StatusCodes.Status400BadRequest);
            }

            var output = await stdoutTask;
            var error = await stderrTask;

            if (process.ExitCode != 0)
            {
                var detail = SummarizeExiftoolError(error);
                throw new ServerException(ErrorCode.FailedToExtractMetadata,
                    detail, StatusCodes.Status400BadRequest);
            }

            return SplitMetadataOutput(output);
        }

        /// <summary>
        /// Split ExifTool stdout from GetMetadataAsync into JSON + HasWorkflow flag.
        /// Internal for tests.
        /// </summary>
        internal static (string Json, bool HasWorkflow) SplitMetadataOutput(string? output)
        {
            var text = (output ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return (string.Empty, false);
            }

            var hasWorkflow = false;
            var jsonEnd = text.Length;

            // Walk trailing lines for ScribeHasWorkflow=0|1 (from the -execute pass).
            var lineStart = text.Length;
            while (lineStart > 0)
            {
                var prevNl = text.LastIndexOf('\n', lineStart - 1);
                var start = prevNl + 1;
                var line = text[start..lineStart].Trim();
                lineStart = prevNl;

                if (line.Length == 0)
                {
                    continue;
                }

                if (line.StartsWith(HasWorkflowMarkerPrefix, StringComparison.Ordinal))
                {
                    var value = line[HasWorkflowMarkerPrefix.Length..].Trim();
                    hasWorkflow = value == "1";
                    jsonEnd = start;
                    // Continue in case of blank lines after the marker; stop at first marker.
                    break;
                }

                // Non-marker trailing line — leave attached to JSON region.
                break;
            }

            var json = text[..jsonEnd].Trim();
            return (json, hasWorkflow);
        }

        private static void ApplyCommonMetadataTags(AssetViewModel result, JsonElement tags)
        {
            if (tags.ValueKind != JsonValueKind.Object)
            {
                return;
            }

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
        }

        /// <summary>
        /// ExifTool JSON keys may be bare (<c>Workflow</c>) or group-qualified (<c>PNG:Workflow</c>).
        /// </summary>
        private static bool TryGetMetadataTag(JsonElement tags, string name, out JsonElement value)
        {
            if (tags.ValueKind != JsonValueKind.Object)
            {
                value = default;
                return false;
            }

            if (tags.TryGetProperty(name, out value))
            {
                return true;
            }

            foreach (var property in tags.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase) ||
                    property.Name.EndsWith(":" + name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }

            value = default;
            return false;
        }

        private static string? MetadataTagText(JsonElement elem)
        {
            if (elem.ValueKind == JsonValueKind.Null || elem.ValueKind == JsonValueKind.Undefined)
            {
                return null;
            }

            if (elem.ValueKind == JsonValueKind.String)
            {
                return elem.GetString();
            }

            // Structured Workflow/Prompt blobs still count as present metadata.
            var raw = elem.GetRawText();
            return string.IsNullOrWhiteSpace(raw) || raw is "null" or "{}" or "[]"
                ? null
                : raw;
        }

        /// <summary>
        /// Reads the ExifTool <c>Workflow</c> tag from raw asset bytes (stdin).
        /// </summary>
        public Task<string?> ReadWorkflowAsync(byte[] content, CancellationToken cancellationToken)
        {
            return ReadTagAsync(content, WorkflowPropertyName, cancellationToken);
        }

        /// <summary>
        /// Reads the ExifTool <c>Prompt</c> tag (API-format graph) from raw asset bytes (stdin).
        /// </summary>
        public Task<string?> ReadPromptAsync(byte[] content, CancellationToken cancellationToken)
        {
            return ReadTagAsync(content, PromptPropertyName, cancellationToken);
        }

        private async Task<string?> ReadTagAsync(
            byte[] content,
            string tagName,
            CancellationToken cancellationToken)
        {
            if (content.Length == 0)
            {
                return null;
            }

            var output = await RunExiftoolStdinAsync(
                content,
                [
                    "-json",
                    $"-{tagName}",
                    "-"
                ],
                cancellationToken,
                $"ExifTool could not read the {tagName} tag.");

            if (string.IsNullOrWhiteSpace(output))
            {
                return null;
            }

            using var document = JsonDocument.Parse(output);
            var tags = document.RootElement.EnumerateArray().FirstOrDefault();
            if (!TryGetMetadataTag(tags, tagName, out var tagElem))
            {
                return null;
            }

            return MetadataTagText(tagElem);
        }

        public IEnumerable<AssetNodeModel>? ParseNodes(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            using var document = JsonDocument.Parse(json);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var nodes = new List<AssetNodeModel>();

            foreach (var property in document.RootElement.EnumerateObject())
            {
                // Comfy prompt graphs are non-deterministic per node type — keep
                // whatever fields are present and skip nodes we cannot identify.
                if (property.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                string? classType = null;
                if (property.Value.TryGetProperty("class_type", out var classTypeElem) &&
                    classTypeElem.ValueKind == JsonValueKind.String)
                {
                    classType = classTypeElem.GetString();
                }

                string? title = null;
                if (property.Value.TryGetProperty("_meta", out var metaElem) &&
                    metaElem.ValueKind == JsonValueKind.Object &&
                    metaElem.TryGetProperty("title", out var titleElem) &&
                    titleElem.ValueKind == JsonValueKind.String)
                {
                    title = titleElem.GetString();
                }

                JsonElement? inputs = null;
                if (property.Value.TryGetProperty("inputs", out var inputsElem) &&
                    inputsElem.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                {
                    // Clone so the node outlives the parent JsonDocument dispose.
                    inputs = inputsElem.Clone();
                }

                if (string.IsNullOrWhiteSpace(classType) &&
                    string.IsNullOrWhiteSpace(title) &&
                    inputs is null)
                {
                    continue;
                }

                nodes.Add(new AssetNodeModel
                {
                    ComfyUIId = property.Name,
                    Title = string.IsNullOrWhiteSpace(title)
                        ? (classType ?? property.Name)
                        : title,
                    ClassType = classType ?? string.Empty,
                    Inputs = inputs
                });
            }

            return nodes.Count == 0 ? null : nodes;
        }

        /// <summary>
        /// Probe whether Prompt / Workflow tags are present (case-insensitive ExifTool keys).
        /// Single ExifTool process — previously spawned two.
        /// </summary>
        public async Task<(bool HasPrompt, bool HasWorkflow)> ProbeComfyTagsAsync(
            byte[] content,
            CancellationToken cancellationToken)
        {
            if (content.Length == 0)
            {
                return (false, false);
            }

            var output = await RunExiftoolStdinAsync(
                content,
                [
                    "-json",
                    $"-{PromptPropertyName}",
                    $"-{WorkflowPropertyName}",
                    "-"
                ],
                cancellationToken,
                "ExifTool could not probe ComfyUI tags.");

            if (string.IsNullOrWhiteSpace(output))
            {
                return (false, false);
            }

            using var document = JsonDocument.Parse(output);
            var tags = document.RootElement.EnumerateArray().FirstOrDefault();
            var hasPrompt = TryGetMetadataTag(tags, PromptPropertyName, out var promptElem)
                && !string.IsNullOrWhiteSpace(MetadataTagText(promptElem));
            var hasWorkflow = TryGetMetadataTag(tags, WorkflowPropertyName, out var workflowElem)
                && !string.IsNullOrWhiteSpace(MetadataTagText(workflowElem));
            return (hasPrompt, hasWorkflow);
        }

        /// <summary>
        /// Run ExifTool with stdin bytes and concurrent stdout/stderr drain.
        /// </summary>
        private async Task<string> RunExiftoolStdinAsync(
            byte[] content,
            IEnumerable<string> arguments,
            CancellationToken cancellationToken,
            string failureMessage)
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
            foreach (var argument in arguments)
            {
                psi.ArgumentList.Add(argument);
            }

            using var process = new Process { StartInfo = psi };
            if (!process.Start())
            {
                throw new InvalidOperationException("ExifTool could not be started.");
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

            try
            {
                await process.StandardInput.BaseStream.WriteAsync(content, cancellationToken);
                process.StandardInput.Close();
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                TryKill(process);
                throw;
            }

            var output = await stdoutTask;
            var error = await stderrTask;

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(error) ? failureMessage : error.Trim());
            }

            return output.Trim();
        }

        /// <summary>
        /// Write missing ComfyUI Prompt / Workflow PNG text (or format-equivalent) tags via ExifTool.
        /// Existing tags are left alone; pass null to skip a field.
        /// </summary>
        public async Task<byte[]> WriteComfyTagsAsync(
            byte[] content,
            string contentType,
            string? promptJson,
            string? workflowJson,
            CancellationToken cancellationToken)
        {
            if (content.Length == 0)
            {
                throw new InvalidOperationException("The asset is empty.");
            }

            var writePrompt = !string.IsNullOrWhiteSpace(promptJson);
            var writeWorkflow = !string.IsNullOrWhiteSpace(workflowJson);
            if (!writePrompt && !writeWorkflow)
            {
                return content;
            }

            var folder = Path.Combine(Path.GetTempPath(), "scribe-comfy-tags");
            Directory.CreateDirectory(folder);
            var stem = Guid.NewGuid().ToString("N");
            var extension = ExtensionFor(contentType);
            var input = Path.Combine(folder, stem + extension);
            var output = Path.Combine(folder, stem + "-tagged" + extension);
            string? promptFile = null;
            string? workflowFile = null;

            try
            {
                await File.WriteAllBytesAsync(input, content, cancellationToken);
                if (writePrompt)
                {
                    promptFile = Path.Combine(folder, stem + "-prompt.json");
                    await File.WriteAllTextAsync(promptFile, promptJson, cancellationToken);
                }

                if (writeWorkflow)
                {
                    workflowFile = Path.Combine(folder, stem + "-workflow.json");
                    await File.WriteAllTextAsync(workflowFile, workflowJson, cancellationToken);
                }

                var start = new ProcessStartInfo
                {
                    FileName = _executablePath,
                    WorkingDirectory = Path.GetDirectoryName(_executablePath)!,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                // -o writes a new file so the source bytes stay intact on failure.
                start.ArgumentList.Add("-o");
                start.ArgumentList.Add(output);
                if (writePrompt)
                {
                    start.ArgumentList.Add($"-{PromptPropertyName}<={promptFile}");
                }

                if (writeWorkflow)
                {
                    start.ArgumentList.Add($"-{WorkflowPropertyName}<={workflowFile}");
                }

                start.ArgumentList.Add(input);

                using var process = new Process { StartInfo = start };
                if (!process.Start())
                {
                    throw new InvalidOperationException("ExifTool could not be started.");
                }

                var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
                var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
                try
                {
                    await process.WaitForExitAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    TryKill(process);
                    throw;
                }

                await stdout;
                var error = await stderr;
                if (process.ExitCode != 0 || !File.Exists(output))
                {
                    throw new InvalidOperationException(
                        string.IsNullOrWhiteSpace(error)
                            ? "ExifTool could not write ComfyUI metadata."
                            : error.Trim());
                }

                var tagged = await File.ReadAllBytesAsync(output, cancellationToken);
                if (tagged.Length == 0)
                {
                    throw new InvalidOperationException("ExifTool wrote an empty file.");
                }

                return tagged;
            }
            finally
            {
                TryDelete(input);
                TryDelete(output);
                TryDelete(input + "_original");
                TryDelete(output + "_original");
                if (promptFile is not null)
                {
                    TryDelete(promptFile);
                }

                if (workflowFile is not null)
                {
                    TryDelete(workflowFile);
                }
            }
        }

        /// <summary>
        /// Strips embedded metadata for publish downloads (v1 FilesController publish intent).
        /// </summary>
        public async Task<byte[]> StripAllAsync(byte[] content, string contentType, CancellationToken cancellationToken)
        {
            if (content.Length == 0)
            {
                throw new InvalidOperationException("The asset is empty.");
            }

            var folder = Path.Combine(Path.GetTempPath(), "scribe-publish");
            Directory.CreateDirectory(folder);
            var stem = Guid.NewGuid().ToString("N");
            var extension = ExtensionFor(contentType);
            var input = Path.Combine(folder, stem + extension);
            var output = Path.Combine(folder, stem + "-clean" + extension);

            try
            {
                await File.WriteAllBytesAsync(input, content, cancellationToken);

                var start = new ProcessStartInfo
                {
                    FileName = _executablePath,
                    WorkingDirectory = Path.GetDirectoryName(_executablePath)!,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                start.ArgumentList.Add("-all=");
                start.ArgumentList.Add("-o");
                start.ArgumentList.Add(output);
                start.ArgumentList.Add(input);

                using var process = new Process { StartInfo = start };
                if (!process.Start())
                {
                    throw new InvalidOperationException("ExifTool could not be started.");
                }

                var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
                var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
                try
                {
                    await process.WaitForExitAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    TryKill(process);
                    throw;
                }

                await stdout;
                await stderr;
                if (process.ExitCode != 0 || !File.Exists(output))
                {
                    throw new InvalidOperationException("ExifTool could not remove the metadata.");
                }

                var cleaned = await File.ReadAllBytesAsync(output, cancellationToken);
                if (cleaned.Length == 0)
                {
                    throw new InvalidOperationException("ExifTool wrote an empty file.");
                }

                return cleaned;
            }
            finally
            {
                TryDelete(input);
                TryDelete(output);
                TryDelete(input + "_original");
                TryDelete(output + "_original");
            }
        }

        public static string ExtensionFor(string? contentType)
        {
            var mime = contentType?.Split(';', 2)[0].Trim().ToLowerInvariant() ?? "";
            return mime switch
            {
                "image/jpeg" => ".jpg",
                "image/png" => ".png",
                "image/webp" => ".webp",
                "image/gif" => ".gif",
                "image/bmp" => ".bmp",
                "image/tiff" => ".tif",
                "video/mp4" => ".mp4",
                "video/webm" => ".webm",
                "video/quicktime" => ".mov",
                "video/x-matroska" => ".mkv",
                _ => ".bin"
            };
        }

        private static string SummarizeExiftoolError(string? error)
        {
            var trimmed = (error ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return "ExifTool could not read this asset.";
            }

            var firstLine = trimmed
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault() ?? trimmed;

            if (firstLine.Length > 180)
            {
                firstLine = firstLine[..177] + "...";
            }

            return "ExifTool error: " + firstLine;
        }

        private static void TryKill(Process process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException)
            {
            }
            catch (System.ComponentModel.Win32Exception)
            {
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
