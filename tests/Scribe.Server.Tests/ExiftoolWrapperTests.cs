using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;

namespace Scribe.Server.Tests;

public sealed class ExiftoolWrapperTests
{
    [Theory]
    [InlineData(null, "", false)]
    [InlineData("", "", false)]
    [InlineData("[]", "[]", false)]
    [InlineData("[{}]\nScribeHasWorkflow=1", "[{}]", true)]
    [InlineData("[{}]\nScribeHasWorkflow=0\n", "[{}]", false)]
    [InlineData("[{}]\ntrailing\n", "[{}]\ntrailing", false)]
    public void SplitMetadataOutput_ParsesMarker(string? input, string expectedJson, bool hasWorkflow)
    {
        var (json, flag) = ExiftoolWrapper.SplitMetadataOutput(input);
        Assert.Equal(expectedJson, json);
        Assert.Equal(hasWorkflow, flag);
    }

    [Fact]
    public void ParseNodes_ReadsClassTypeTitleInputs()
    {
        using var scope = CreateWrapperWithFake();
        var nodes = scope.Wrapper.ParseNodes(
            """{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"},"_meta":{"title":"Load"}}}""")!
            .ToList();

        Assert.Single(nodes);
        Assert.Equal("1", nodes[0].ComfyUIId);
        Assert.Equal("Load", nodes[0].Title);
        Assert.Equal("CheckpointLoaderSimple", nodes[0].ClassType);
        Assert.NotNull(nodes[0].Inputs);
    }

    [Fact]
    public void ParseNodes_NullOrNonObject_ReturnsNull()
    {
        using var scope = CreateWrapperWithFake();
        Assert.Null(scope.Wrapper.ParseNodes(null));
        Assert.Null(scope.Wrapper.ParseNodes(" "));
        Assert.Null(scope.Wrapper.ParseNodes("[1,2]"));
        Assert.Null(scope.Wrapper.ParseNodes("""{"x":"skip"}"""));
    }

    [Theory]
    [InlineData("image/png", ".png")]
    [InlineData("image/jpeg", ".jpg")]
    [InlineData("video/mp4", ".mp4")]
    [InlineData("application/octet-stream", ".bin")]
    [InlineData(null, ".bin")]
    public void ExtensionFor_MapsContentTypes(string? contentType, string expected)
        => Assert.Equal(expected, ExiftoolWrapper.ExtensionFor(contentType));

    [Fact]
    public async Task GetMetadataAsync_WithFakeExe_ParsesPreviewFields()
    {
        using var scope = CreateWrapperWithFake();
        var path = Path.Combine(Path.GetTempPath(), $"scribe-exif-{Guid.NewGuid():N}.bin");
        await File.WriteAllBytesAsync(path, [1, 2, 3, 4]);
        try
        {
            var preview = await scope.Wrapper.PreviewAssetAsync(path, "shot.png", 4, CancellationToken.None);
            Assert.Equal("shot.png", preview.FileName);
            Assert.Equal(4, preview.SizeBytes);
            Assert.Equal("PNG", preview.FileType);
            Assert.Equal("image/png", preview.MIMEType);
            Assert.Equal(64, preview.PixelWidth);
            Assert.Equal(48, preview.PixelHeight);
            Assert.True(preview.HasWorkflow);
            Assert.True(preview.HasPrompt);
            Assert.NotNull(preview.ComfyUINodes);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task GetMetadataAsync_MissingFile_Throws()
    {
        using var scope = CreateWrapperWithFake();
        await Assert.ThrowsAsync<ServerException>(
            () => scope.Wrapper.GetMetadataAsync("/no/such/file.bin", CancellationToken.None));
    }

    [Fact]
    public async Task PreviewAssetAsync_FormFile_UsesFakeExe()
    {
        using var scope = CreateWrapperWithFake();
        var form = new FormFile(new MemoryStream([9, 9, 9]), 0, 3, "file", "a.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };

        var preview = await scope.Wrapper.PreviewAssetAsync(form, CancellationToken.None);
        Assert.Equal("a.png", preview.FileName);
        Assert.True(preview.HasWorkflow);
    }

    [Fact]
    public async Task ReadPromptAndWorkflow_Probe_WithFakeStdin()
    {
        using var scope = CreateWrapperWithFake();
        var bytes = "not-empty"u8.ToArray();

        var prompt = await scope.Wrapper.ReadPromptAsync(bytes, CancellationToken.None);
        Assert.Contains("CheckpointLoaderSimple", prompt);

        var workflow = await scope.Wrapper.ReadWorkflowAsync(bytes, CancellationToken.None);
        Assert.Contains("nodes", workflow);

        var probe = await scope.Wrapper.ProbeComfyTagsAsync(bytes, CancellationToken.None);
        Assert.True(probe.HasPrompt);
        Assert.True(probe.HasWorkflow);

        Assert.Null(await scope.Wrapper.ReadPromptAsync([], CancellationToken.None));
        Assert.Equal((false, false), await scope.Wrapper.ProbeComfyTagsAsync([], CancellationToken.None));
    }

    [Fact]
    public async Task StripAllAsync_WithFakeExe_ReturnsBytes()
    {
        using var scope = CreateWrapperWithFake();
        var input = "payload-bytes"u8.ToArray();
        var stripped = await scope.Wrapper.StripAllAsync(input, "image/png", CancellationToken.None);
        Assert.NotEmpty(stripped);
    }

    [Fact]
    public async Task WriteComfyTagsAsync_WithFakeExe_ReturnsBytes()
    {
        using var scope = CreateWrapperWithFake();
        var input = "payload-bytes"u8.ToArray();
        var written = await scope.Wrapper.WriteComfyTagsAsync(
            input,
            "image/png",
            """{"1":{"class_type":"X","inputs":{}}}""",
            """{"nodes":[],"links":[]}""",
            CancellationToken.None);
        Assert.NotEmpty(written);
    }

    [Fact]
    public async Task StripAllAsync_Empty_Throws()
    {
        using var scope = CreateWrapperWithFake();
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => scope.Wrapper.StripAllAsync([], "image/png", CancellationToken.None));
    }

    private static WrapperScope CreateWrapperWithFake()
    {
        var root = Path.Combine(Path.GetTempPath(), $"scribe-exif-root-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        var fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures");
        var py = Path.Combine(fixtures, "fake-exiftool.py");
        var sh = Path.Combine(fixtures, "fake-exiftool.sh");
        if (!File.Exists(py) || !File.Exists(sh))
        {
            throw new FileNotFoundException(
                $"Fake ExifTool fixtures missing under {fixtures}");
        }

        var destRel = Path.Combine("tools", FakeExiftoolLauncher.FileName);
        var destDir = Path.Combine(root, "tools");
        Directory.CreateDirectory(destDir);
        File.Copy(py, Path.Combine(destDir, "fake-exiftool.py"), overwrite: true);
        File.WriteAllText(Path.Combine(root, destRel), FakeExiftoolLauncher.Script);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(
                Path.Combine(root, destRel),
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Exiftool:ExecutableRelativePath"] = destRel
            })
            .Build();

        var env = new FakeWebHostEnvironment { ContentRootPath = root };
        return new WrapperScope(new ExiftoolWrapper(config, env), root);
    }

    private sealed class WrapperScope : IDisposable
    {
        public ExiftoolWrapper Wrapper { get; }
        private readonly string _root;

        public WrapperScope(ExiftoolWrapper wrapper, string root)
        {
            Wrapper = wrapper;
            _root = root;
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_root))
                {
                    Directory.Delete(_root, recursive: true);
                }
            }
            catch
            {
                // best-effort
            }
        }

    }

    private sealed class FakeWebHostEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Scribe.Server.Tests";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
