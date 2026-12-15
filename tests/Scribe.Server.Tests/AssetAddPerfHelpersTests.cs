using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using Scribe.Server;

namespace Scribe.Server.Tests;

public class AssetAddPerfHelpersTests
{
    [Theory]
    [InlineData("[{ \"FileType\": \"PNG\" }]\nScribeHasWorkflow=1", true)]
    [InlineData("[{ \"FileType\": \"PNG\" }]\nScribeHasWorkflow=0", false)]
    [InlineData("[{ \"FileType\": \"PNG\" }]\r\nScribeHasWorkflow=1\r\n", true)]
    [InlineData("[{ \"FileType\": \"JPEG\" }]", false)]
    [InlineData("", false)]
    public void SplitMetadataOutput_ReadsHasWorkflowMarker(string output, bool expected)
    {
        var (json, hasWorkflow) = ExiftoolWrapper.SplitMetadataOutput(output);
        Assert.Equal(expected, hasWorkflow);
        if (output.Contains("FileType", StringComparison.Ordinal))
        {
            Assert.Contains("FileType", json, StringComparison.Ordinal);
            Assert.DoesNotContain("ScribeHasWorkflow=", json, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void SplitMetadataOutput_DoesNotTreatWorkflowJsonAsMarker()
    {
        // A Prompt/Workflow-sized JSON blob must not be mistaken for the flag line.
        var huge = new string('x', 8_000);
        var output = $"[{{\"Prompt\":\"{huge}\"}}]\nScribeHasWorkflow=1";
        var (json, hasWorkflow) = ExiftoolWrapper.SplitMetadataOutput(output);
        Assert.True(hasWorkflow);
        Assert.StartsWith("[", json);
        Assert.DoesNotContain("ScribeHasWorkflow=", json, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseNodes_StillBuildsComfyNodesFromPrompt()
    {
        const string prompt = """
            {
              "1": {
                "class_type": "CheckpointLoaderSimple",
                "inputs": { "ckpt_name": "a.safetensors" },
                "_meta": { "title": "Load Checkpoint" }
              }
            }
            """;

        var wrapper = CreateExiftoolWrapperForParseOnly();
        var nodes = wrapper.ParseNodes(prompt)?.ToList();
        Assert.NotNull(nodes);
        Assert.Single(nodes!);
        Assert.Equal("1", nodes![0].ComfyUIId);
        Assert.Equal("CheckpointLoaderSimple", nodes[0].ClassType);
        Assert.Equal("Load Checkpoint", nodes[0].Title);
        Assert.NotNull(nodes[0].Inputs);
    }

    [Theory]
    [InlineData(1920, 1080, 320, 180)]
    [InlineData(100, 100, 100, 100)]
    [InlineData(640, 320, 320, 160)]
    [InlineData(0, 0, 1, 1)]
    public void FitMaxEdge_CapsLongestSide(int width, int height, int expectedW, int expectedH)
    {
        var (w, h) = ThumbnailGenerator.FitMaxEdge(width, height);
        Assert.Equal(expectedW, w);
        Assert.Equal(expectedH, h);
        Assert.True(Math.Max(w, h) <= ThumbnailGenerator.MaxEdge);
    }

    [Fact]
    public void CreateThumbEncoder_UsesLossyWebpNotNearLossless()
    {
        var encoder = ThumbnailGenerator.CreateThumbEncoder();
        Assert.Equal(WebpFileFormatType.Lossy, encoder.FileFormat);
        Assert.False(encoder.NearLossless);
        Assert.Equal(ThumbnailGenerator.WebpQuality, encoder.Quality);
        Assert.Equal(WebpEncodingMethod.Level3, encoder.Method);
    }

    [Fact]
    public async Task GenerateThumbnailForImageAsync_WritesLossyWebpUnderMaxEdge()
    {
        await using var source = new MemoryStream();
        using (var image = new Image<Rgba32>(800, 600))
        {
            await image.SaveAsPngAsync(source);
        }

        source.Position = 0;
        var generator = new ThumbnailGenerator();
        await using var thumb = await generator.GenerateThumbnailForImageAsync(
            source, 800, 600, CancellationToken.None);

        Assert.True(thumb.Length > 0);
        thumb.Position = 0;
        var format = await Image.DetectFormatAsync(thumb);
        Assert.Equal("WEBP", format.Name.ToUpperInvariant());

        thumb.Position = 0;
        using var loaded = await Image.LoadAsync(thumb);
        Assert.True(Math.Max(loaded.Width, loaded.Height) <= ThumbnailGenerator.MaxEdge);
    }

    /// <summary>
    /// ExiftoolWrapper ctor requires a real exe path; point at any existing file for ParseNodes-only use.
    /// </summary>
    private static ExiftoolWrapper CreateExiftoolWrapperForParseOnly()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"scribe-exif-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        var fakeExe = Path.Combine(tempRoot, "exiftool.exe");
        File.WriteAllText(fakeExe, "stub");

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Exiftool:ExecutableRelativePath"] = "exiftool.exe"
            })
            .Build();

        var env = new FakeWebHostEnvironment { ContentRootPath = tempRoot };
        return new ExiftoolWrapper(config, env);
    }

    private sealed class FakeWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Scribe.Server.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = null!;
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
