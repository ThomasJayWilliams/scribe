using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Scribe.Server.Tests;

/// <summary>
/// ModelCommands paths that need Seaweed/thumbnails — mocked HTTP + ImageSharp.
/// </summary>
public sealed class ModelCommandsCoverageTests : IDisposable
{
    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly ModelQueries _queries;
    private readonly ModelCommands _commands;
    private readonly HttpClient _seaweedHttp;
    private readonly QueueHttpHandler _seaweedHandler;
    private readonly SeaweedFSClient _seaweed;

    public ModelCommandsCoverageTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-model-cov-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();
        _queries = new ModelQueries(_options);
        (_seaweedHttp, _seaweedHandler) = TestHttp.Create();
        _seaweed = new SeaweedFSClient(new SeaweedFSOptions
        {
            Host = "127.0.0.1",
            FilerPort = 8888,
            MasterPort = 9333,
            VolumePort = 8080,
            WeedExecutableName = "weed",
            WeedWorkingDirName = "seaweed",
            DataDirName = "data",
            AssetsDirName = "assets",
            ProcessRegistryPath = "process-registry.json"
        }, _seaweedHttp);
        _commands = new ModelCommands(
            _options,
            _seaweed,
            new ThumbnailGenerator(),
            _queries,
            new TagCommands(_options),
            NullLogger<ModelCommands>.Instance);
    }

    public void Dispose()
    {
        _seaweed.Dispose();
        try
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath))
            {
                File.Delete(_dbPath);
            }
        }
        catch
        {
            // best-effort
        }
    }

    private void EnqueueModelImageUpload()
    {
        // RefreshModelDirCache: image dir count + thumb dir count
        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.OK, """{"Entries":[]}""");
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
        _seaweedHandler.Enqueue(HttpStatusCode.Created);
    }

    private static async Task<byte[]> PngBytesAsync()
    {
        await using var ms = new MemoryStream();
        using (var image = new Image<Rgba32>(48, 32))
        {
            await image.SaveAsPngAsync(ms);
        }

        return ms.ToArray();
    }

    [Fact]
    public async Task SetVersionImageFromStreamAsync_UploadsImageAndThumb()
    {
        var model = await _commands.CreateAsync(
            new ModelCreateRequest { Name = "img-model" },
            CancellationToken.None);
        var version = await _commands.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "LORA",
                Filename = "img-model.safetensors"
            },
            CancellationToken.None);

        EnqueueModelImageUpload();
        var bytes = await PngBytesAsync();
        await using var stream = new MemoryStream(bytes);
        await _commands.SetVersionImageFromStreamAsync(
            model.Id,
            version.Id,
            stream,
            CancellationToken.None);

        var stored = await _queries.GetVersionAsync(model.Id, version.Id, CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(stored.ImageStorageKey));
        Assert.False(string.IsNullOrWhiteSpace(stored.ThumbnailStorageKey));
        Assert.Equal(4, _seaweedHandler.Requests.Count);
    }

    [Fact]
    public async Task UploadVersionImageAsync_FormFile_Works()
    {
        var model = await _commands.CreateAsync(
            new ModelCreateRequest { Name = "form-model" },
            CancellationToken.None);
        var version = await _commands.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "Checkpoint",
                Filename = "form-model.safetensors"
            },
            CancellationToken.None);

        EnqueueModelImageUpload();
        var bytes = await PngBytesAsync();
        var form = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "cover.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };

        var updated = await _commands.UploadVersionImageAsync(
            model.Id,
            version.Id,
            form,
            CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(updated.ImageStorageKey));
    }

    [Fact]
    public async Task UploadVersionImageAsync_NonImage_Throws()
    {
        var model = await _commands.CreateAsync(
            new ModelCreateRequest { Name = "bad-img" },
            CancellationToken.None);
        var version = await _commands.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "Other",
                Filename = "bad-img.safetensors"
            },
            CancellationToken.None);

        var form = new FormFile(new MemoryStream([1, 2, 3]), 0, 3, "file", "a.bin")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/octet-stream"
        };

        var ex = await Assert.ThrowsAsync<ServerException>(
            () => _commands.UploadVersionImageAsync(model.Id, version.Id, form, CancellationToken.None));
        Assert.Equal(ErrorCode.ModelImageInvalid, ex.Code);
    }

    [Fact]
    public async Task UpdateVersionAsync_ClearImage_DeletesSeaweedKeys()
    {
        var model = await _commands.CreateAsync(
            new ModelCreateRequest { Name = "clear-img" },
            CancellationToken.None);
        var version = await _commands.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "LORA",
                Filename = "clear-img.safetensors"
            },
            CancellationToken.None);

        EnqueueModelImageUpload();
        var bytes = await PngBytesAsync();
        await _commands.SetVersionImageFromStreamAsync(
            model.Id, version.Id, new MemoryStream(bytes), CancellationToken.None);

        // ClearImage deletes old keys (best-effort)
        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);
        _seaweedHandler.Enqueue(HttpStatusCode.NoContent);

        await _commands.UpdateVersionAsync(
            model.Id,
            version.Id,
            new ModelVersionUpdateRequest
            {
                Name = "v1",
                ModelType = "LORA",
                Filename = "clear-img.safetensors",
                ClearImage = true
            },
            CancellationToken.None);

        var stored = await _queries.GetVersionAsync(model.Id, version.Id, CancellationToken.None);
        Assert.True(string.IsNullOrWhiteSpace(stored.ImageStorageKey));
        Assert.True(string.IsNullOrWhiteSpace(stored.ThumbnailStorageKey));
    }

    [Fact]
    public async Task DeleteVersionAsync_RemovesRow()
    {
        var model = await _commands.CreateAsync(
            new ModelCreateRequest { Name = "del-ver" },
            CancellationToken.None);
        var version = await _commands.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "LORA",
                Filename = "del-ver.safetensors"
            },
            CancellationToken.None);

        await _commands.DeleteVersionAsync(model.Id, version.Id, CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => _queries.GetVersionAsync(model.Id, version.Id, CancellationToken.None));
    }

    [Fact]
    public async Task DeleteBatchAsync_RemovesModels()
    {
        var a = await _commands.CreateAsync(new ModelCreateRequest { Name = "batch-a" }, CancellationToken.None);
        var b = await _commands.CreateAsync(new ModelCreateRequest { Name = "batch-b" }, CancellationToken.None);
        await _commands.DeleteBatchAsync([a.Id, b.Id], CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(() => _queries.GetByIdAsync(a.Id, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(() => _queries.GetByIdAsync(b.Id, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateVersionAsync_RenamesFilename()
    {
        var model = await _commands.CreateAsync(
            new ModelCreateRequest { Name = "rename-ver" },
            CancellationToken.None);
        var version = await _commands.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "LORA",
                Filename = "old-name.safetensors"
            },
            CancellationToken.None);

        await _commands.UpdateVersionAsync(
            model.Id,
            version.Id,
            new ModelVersionUpdateRequest
            {
                Name = "v2",
                ModelType = "LORA",
                Filename = "new-name.safetensors",
                TriggerWords = "cat"
            },
            CancellationToken.None);

        var stored = await _queries.GetVersionAsync(model.Id, version.Id, CancellationToken.None);
        Assert.Equal("v2", stored.Name);
        Assert.Equal("new-name.safetensors", stored.Filename);
        Assert.Equal("cat", stored.TriggerWords);
    }
}
