using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using FFmpeg.NET;
using FFmpeg.NET.Exceptions;

namespace ComfyUI.Scribe.Server.Media;

public sealed class ImageThumbnails
{
    public const int MaxEdge = 320;

    private readonly ConcurrentDictionary<long, byte[]> _cache = new();
    private readonly SemaphoreSlim _video = new(1, 1);
    private readonly object _engineLock = new();
    private Engine? _engine;

    public async Task<byte[]?> EnsureAsync(long id, string contentType, byte[] content, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(id, out var cached))
            return cached;

        if (contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
        {
            await _video.WaitAsync(cancellationToken);
            try
            {
                if (_cache.TryGetValue(id, out cached))
                    return cached;

                var frame = await CreateVideoThumbnailAsync(content, contentType, cancellationToken);
                if (frame is null || frame.Length == 0)
                    return null;

                return _cache.GetOrAdd(id, frame);
            }
            finally
            {
                _video.Release();
            }
        }

        if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return null;

        if (!OperatingSystem.IsWindows() || !TryEncode(content, out var jpeg))
            return null;

        return _cache.GetOrAdd(id, jpeg);
    }

    public bool TryGet(long id, out byte[] jpeg)
    {
        return _cache.TryGetValue(id, out jpeg!);
    }

    public void Forget(long id)
    {
        _cache.TryRemove(id, out _);
    }

    private Engine? TryEngine()
    {
        if (_engine is not null)
            return _engine;

        var path = Path.Combine(AppContext.BaseDirectory, "ffmpeg", "ffmpeg.exe");
        if (!File.Exists(path))
            return null;

        lock (_engineLock)
        {
            if (_engine is not null)
                return _engine;

            try
            {
                _engine = new Engine(path);
            }
            catch (ArgumentException)
            {
                return null;
            }

            return _engine;
        }
    }

    private async Task<byte[]?> CreateVideoThumbnailAsync(byte[] content, string contentType, CancellationToken cancellationToken)
    {
        var engine = TryEngine();
        if (engine is null || content.Length == 0)
            return null;

        var folder = Path.Combine(AppContext.BaseDirectory, "thumbwork");
        Directory.CreateDirectory(folder);
        var name = Guid.NewGuid().ToString("N");
        var inputPath = Path.Combine(folder, name + ExtensionFor(contentType));
        var outputPath = Path.Combine(folder, name + ".jpg");
        try
        {
            await File.WriteAllBytesAsync(inputPath, content, cancellationToken);
            var input = new InputFile(inputPath);
            var metadata = await engine.GetMetaDataAsync(input, cancellationToken);
            if (metadata is null || !TryMiddle(metadata.Duration, out var seek))
                return null;

            await engine.GetThumbnailAsync(input, new OutputFile(outputPath), new ConversionOptions { Seek = seek }, cancellationToken);
            if (!File.Exists(outputPath))
                return null;

            var frame = await File.ReadAllBytesAsync(outputPath, cancellationToken);
            if (frame.Length == 0)
                return null;

            if (OperatingSystem.IsWindows() && TryEncode(frame, out var jpeg))
                return jpeg;

            return frame;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception error) when (error is FFmpegException or IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            TryDelete(inputPath);
            TryDelete(outputPath);
        }
    }

    private static bool TryMiddle(TimeSpan duration, out TimeSpan seek)
    {
        seek = default;
        if (duration <= TimeSpan.Zero)
            return false;

        seek = TimeSpan.FromTicks(duration.Ticks / 2);
        if (seek <= TimeSpan.Zero)
            return false;

        if (seek >= duration)
        {
            seek = TimeSpan.FromTicks(duration.Ticks - 1);
            if (seek <= TimeSpan.Zero)
                return false;
        }

        return true;
    }

    private static string ExtensionFor(string contentType)
    {
        return contentType.Split(';', 2)[0].Trim().ToLowerInvariant() switch
        {
            "video/webm" => ".webm",
            "video/quicktime" => ".mov",
            "video/x-msvideo" or "video/avi" => ".avi",
            "video/ogg" => ".ogv",
            "video/mp2t" => ".ts",
            "video/x-matroska" => ".mkv",
            _ => ".mp4"
        };
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    [SupportedOSPlatform("windows")]
    private static bool TryEncode(byte[] content, out byte[] jpeg)
    {
        jpeg = [];
        if (content.Length == 0)
            return false;

        try
        {
            using var input = new MemoryStream(content, writable: false);
            using var source = Image.FromStream(input);
            var longest = Math.Max(source.Width, source.Height);
            if (longest <= 0)
                return false;

            var scale = Math.Min(1d, MaxEdge / (double)longest);
            var width = Math.Max(1, (int)Math.Round(source.Width * scale));
            var height = Math.Max(1, (int)Math.Round(source.Height * scale));
            using var bitmap = new Bitmap(width, height);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.Clear(Color.Black);
                graphics.DrawImage(source, new Rectangle(0, 0, width, height));
            }

            var codec = Array.Find(
                ImageCodecInfo.GetImageEncoders(),
                encoder => encoder.FormatID == ImageFormat.Jpeg.Guid);
            if (codec is null)
                return false;

            using var parameters = new EncoderParameters(1);
            parameters.Param[0] = new EncoderParameter(Encoder.Quality, 75L);
            using var output = new MemoryStream();
            bitmap.Save(output, codec, parameters);
            jpeg = output.ToArray();
            return jpeg.Length > 0;
        }
        catch (Exception error) when (error is ArgumentException or ExternalException or OutOfMemoryException or PlatformNotSupportedException)
        {
            return false;
        }
    }
}
