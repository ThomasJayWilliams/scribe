using FFMpegCore;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace ComfyUI.Scribe.Server
{
    public sealed class ThumbnailGenerator
    {
        public const int MaxEdge = 320;

        public async Task<Stream> GenerateThumbnailForImageAsync(Stream input, int width, int height, CancellationToken cancellationToken)
        {
            var scale = Math.Min(1d, MaxEdge / (double)Math.Max(width, height));
            var thumbnailWidth = Math.Max(1, (int)Math.Round(width * scale));
            var thumbnailHeight = Math.Max(1, (int)Math.Round(height * scale));

            input.Position = 0;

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

            await image.SaveAsync(output, new WebpEncoder
            {
                Quality = 0,
                NearLossless = true,
                NearLosslessQuality = 100
            }, cancellationToken);

            output.Position = 0;

            return output;
        }

        public async Task<Stream> GenerateThumbnailForVideoAsync(Stream videoStream, int width, int height,
            CancellationToken cancellationToken)
        {
            var inputPath = Path.Combine(
                Path.GetTempPath(),
                $"{Guid.NewGuid():N}.video");

            var framePath = Path.Combine(
                Path.GetTempPath(),
                $"{Guid.NewGuid():N}.jpg");

            try
            {
                // FFmpegCore requires a file path.
                await using (var file = File.Create(inputPath))
                {
                    videoStream.Position = 0;

                    await videoStream.CopyToAsync(
                        file,
                        cancellationToken);
                }

                var capturePosition = TimeSpan.FromSeconds(1);

                // Extract one frame.
                await FFMpeg
                    .Snapshot(inputPath, framePath, new System.Drawing.Size(width, height), capturePosition)
                    .ProcessAsynchronously(cancellationToken: cancellationToken);

                // Resize and encode as WebP.
                using var image = await Image.LoadAsync(
                    framePath,
                    cancellationToken);

                var scale = Math.Min(1d, MaxEdge / (double)Math.Max(width, height));
                var thumbnailWidth = Math.Max(1, (int)Math.Round(width * scale));
                var thumbnailHeight = Math.Max(1, (int)Math.Round(height * scale));

                image.Mutate(x => x
                    .Resize(new ResizeOptions
                    {
                        Size = new Size(thumbnailWidth, thumbnailHeight),
                        Mode = ResizeMode.Max
                    }));

                var output = new MemoryStream();

                await image.SaveAsync(
                    output,
                    new WebpEncoder
                    {
                        Quality = 0,
                        NearLossless = true,
                        NearLosslessQuality = 100
                    },
                    cancellationToken);

                output.Position = 0;

                return output;
            }
            finally
            {
                TryDelete(inputPath);
                TryDelete(framePath);
            }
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
