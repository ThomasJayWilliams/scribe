using FFMpegCore;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace Scribe.Server
{
    /// <summary>Extracts one video frame to a JPEG path (production: FFmpeg).</summary>
    public interface IVideoFrameExtractor
    {
        Task ExtractFrameAsync(
            string inputPath,
            string outputJpegPath,
            int width,
            int height,
            TimeSpan position,
            CancellationToken cancellationToken);
    }

    public sealed class FfmpegVideoFrameExtractor : IVideoFrameExtractor
    {
        public Task ExtractFrameAsync(
            string inputPath,
            string outputJpegPath,
            int width,
            int height,
            TimeSpan position,
            CancellationToken cancellationToken)
        {
            return FFMpeg
                .Snapshot(
                    inputPath,
                    outputJpegPath,
                    new System.Drawing.Size(width, height),
                    position)
                .ProcessAsynchronously(cancellationToken: cancellationToken);
        }
    }

    public sealed class ThumbnailGenerator
    {
        public const int MaxEdge = 320;

        /// <summary>
        /// Lossy WebP quality for library thumbs. NearLossless was much slower for little gain at ≤320px.
        /// </summary>
        public const int WebpQuality = 70;

        private readonly IVideoFrameExtractor _frameExtractor;

        public ThumbnailGenerator()
            : this(new FfmpegVideoFrameExtractor())
        {
        }

        public ThumbnailGenerator(IVideoFrameExtractor frameExtractor)
        {
            _frameExtractor = frameExtractor ?? throw new ArgumentNullException(nameof(frameExtractor));
        }

        public static WebpEncoder CreateThumbEncoder() => new()
        {
            FileFormat = WebpFileFormatType.Lossy,
            Quality = WebpQuality,
            Method = WebpEncodingMethod.Level3,
            NearLossless = false
        };

        public async Task<Stream> GenerateThumbnailForImageAsync(Stream input, int width, int height, CancellationToken cancellationToken)
        {
            var (thumbnailWidth, thumbnailHeight) = FitMaxEdge(width, height);

            if (input.CanSeek)
            {
                input.Position = 0;
            }

            using var image = await Image.LoadAsync(input, cancellationToken);

            // Respect EXIF orientation.
            image.Mutate(x => x
                .AutoOrient()
                .Resize(new ResizeOptions
                {
                    Size = new Size(thumbnailWidth, thumbnailHeight),
                    Mode = ResizeMode.Max
                }));

            var output = new MemoryStream();

            await image.SaveAsync(output, CreateThumbEncoder(), cancellationToken);

            output.Position = 0;

            return output;
        }

        /// <summary>
        /// Snapshot from an on-disk video path (avoids an extra full-file temp copy when the caller
        /// already materialized the ingest file). FFmpeg scales to ≤<see cref="MaxEdge"/>.
        /// </summary>
        public Task<Stream> GenerateThumbnailForVideoAsync(
            string videoPath,
            int width,
            int height,
            CancellationToken cancellationToken)
        {
            return GenerateThumbnailForVideoPathAsync(videoPath, width, height, cancellationToken);
        }

        private async Task<Stream> GenerateThumbnailForVideoPathAsync(
            string inputPath,
            int width,
            int height,
            CancellationToken cancellationToken)
        {
            var framePath = Path.Combine(
                Path.GetTempPath(),
                $"{Guid.NewGuid():N}.jpg");

            try
            {
                var (thumbnailWidth, thumbnailHeight) = FitMaxEdge(width, height);
                var capturePosition = TimeSpan.FromSeconds(1);

                // Extract one frame already scaled to thumb size — avoid full-res decode.
                await _frameExtractor.ExtractFrameAsync(
                    inputPath,
                    framePath,
                    thumbnailWidth,
                    thumbnailHeight,
                    capturePosition,
                    cancellationToken);

                using var image = await Image.LoadAsync(
                    framePath,
                    cancellationToken);

                // Guard against odd FFmpeg aspect rounding; still ≤ MaxEdge.
                image.Mutate(x => x
                    .Resize(new ResizeOptions
                    {
                        Size = new Size(thumbnailWidth, thumbnailHeight),
                        Mode = ResizeMode.Max
                    }));

                var output = new MemoryStream();

                await image.SaveAsync(
                    output,
                    CreateThumbEncoder(),
                    cancellationToken);

                output.Position = 0;

                return output;
            }
            finally
            {
                TryDelete(framePath);
            }
        }

        public static (int Width, int Height) FitMaxEdge(int width, int height)
        {
            var safeWidth = Math.Max(1, width);
            var safeHeight = Math.Max(1, height);
            var scale = Math.Min(1d, MaxEdge / (double)Math.Max(safeWidth, safeHeight));
            return (
                Math.Max(1, (int)Math.Round(safeWidth * scale)),
                Math.Max(1, (int)Math.Round(safeHeight * scale)));
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch { }
        }
    }
}
