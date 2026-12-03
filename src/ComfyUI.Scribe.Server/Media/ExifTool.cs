using System.Diagnostics;

namespace ComfyUI.Scribe.Server.Media;

/// <summary>
/// Strips embedded metadata for publish downloads (v1 FilesController publish intent).
/// Uses the same Exiftool config path as <see cref="ExiftoolWrapper"/>.
/// </summary>
public sealed class ExifTool
{
    private readonly string _executablePath;

    public ExifTool(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var exePath = configuration
            .GetSection(ExiftoolWrapper.ConfigurationSectionName)
            .GetValue<string>(ExiftoolWrapper.ExecutableRelativePathPropertyName);

        if (string.IsNullOrWhiteSpace(exePath))
        {
            throw new InvalidOperationException("Missing Exiftool configuration section or property.");
        }

        var path = Path.Combine(environment.ContentRootPath, exePath);
        if (!File.Exists(path))
        {
            throw new InvalidOperationException("ExifTool is not available.");
        }

        _executablePath = path;
    }

    public async Task<byte[]> StripAllAsync(byte[] content, string contentType, CancellationToken cancellationToken)
    {
        if (content.Length == 0)
            throw new InvalidOperationException("The asset is empty.");

        var folder = Path.Combine(Path.GetTempPath(), "comfyui-scribe-publish");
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
                throw new InvalidOperationException("ExifTool could not be started.");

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
                throw new InvalidOperationException("ExifTool could not remove the metadata.");

            var cleaned = await File.ReadAllBytesAsync(output, cancellationToken);
            if (cleaned.Length == 0)
                throw new InvalidOperationException("ExifTool wrote an empty file.");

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

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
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
                File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
