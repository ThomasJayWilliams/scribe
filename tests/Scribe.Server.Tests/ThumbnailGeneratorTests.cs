using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;

namespace Scribe.Server.Tests;

public sealed class ThumbnailGeneratorTests
{
    [Theory]
    [InlineData(640, 480, 320, 240)]
    [InlineData(100, 50, 100, 50)]
    [InlineData(0, 0, 1, 1)]
    [InlineData(1000, 100, 320, 32)]
    public void FitMaxEdge_Scales(int w, int h, int ew, int eh)
    {
        var (rw, rh) = ThumbnailGenerator.FitMaxEdge(w, h);
        Assert.Equal(ew, rw);
        Assert.Equal(eh, rh);
        Assert.True(Math.Max(rw, rh) <= ThumbnailGenerator.MaxEdge);
    }

    [Fact]
    public void CreateThumbEncoder_IsLossyWebp()
    {
        var encoder = ThumbnailGenerator.CreateThumbEncoder();
        Assert.Equal(ThumbnailGenerator.WebpQuality, encoder.Quality);
    }

    [Fact]
    public async Task GenerateThumbnailForImageAsync_ProducesWebpStream()
    {
        await using var png = new MemoryStream();
        using (var image = new Image<Rgba32>(80, 60))
        {
            await image.SaveAsPngAsync(png);
        }

        png.Position = 0;
        var gen = new ThumbnailGenerator();
        await using var thumb = await gen.GenerateThumbnailForImageAsync(png, 80, 60, CancellationToken.None);
        Assert.True(thumb.Length > 0);

        thumb.Position = 0;
        using var loaded = await Image.LoadAsync(thumb);
        Assert.True(Math.Max(loaded.Width, loaded.Height) <= ThumbnailGenerator.MaxEdge);
    }

    [Fact]
    public async Task GenerateThumbnailForVideoAsync_UsesFrameExtractor_NoFfmpeg()
    {
        var videoPath = Path.Combine(Path.GetTempPath(), $"scribe-vid-{Guid.NewGuid():N}.mp4");
        await File.WriteAllBytesAsync(videoPath, [0, 1, 2, 3]);
        try
        {
            var extractor = new FakeFrameExtractor();
            var gen = new ThumbnailGenerator(extractor);
            await using var thumb = await gen.GenerateThumbnailForVideoAsync(
                videoPath,
                640,
                360,
                CancellationToken.None);

            Assert.True(extractor.Called);
            Assert.Equal(videoPath, extractor.InputPath);
            Assert.Equal(TimeSpan.FromSeconds(1), extractor.Position);
            Assert.Equal(320, extractor.Width);
            Assert.Equal(180, extractor.Height);
            Assert.True(thumb.Length > 0);

            thumb.Position = 0;
            using var loaded = await Image.LoadAsync(thumb);
            Assert.True(Math.Max(loaded.Width, loaded.Height) <= ThumbnailGenerator.MaxEdge);
        }
        finally
        {
            try { File.Delete(videoPath); } catch { /* best-effort */ }
        }
    }

    private sealed class FakeFrameExtractor : IVideoFrameExtractor
    {
        public bool Called { get; private set; }
        public string? InputPath { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        public TimeSpan Position { get; private set; }

        public async Task ExtractFrameAsync(
            string inputPath,
            string outputJpegPath,
            int width,
            int height,
            TimeSpan position,
            CancellationToken cancellationToken)
        {
            Called = true;
            InputPath = inputPath;
            Width = width;
            Height = height;
            Position = position;
            using var image = new Image<Rgba32>(Math.Max(1, width), Math.Max(1, height));
            await image.SaveAsync(outputJpegPath, new JpegEncoder(), cancellationToken);
        }
    }
}
