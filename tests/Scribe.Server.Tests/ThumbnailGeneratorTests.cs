using SixLabors.ImageSharp;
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
}
