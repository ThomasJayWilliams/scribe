using System.Net;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

public sealed class CivitAiImportServiceTests : IDisposable
{
    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly AppSettingsCommands _settingsCommands;
    private readonly AppSettingsQueries _settingsQueries;
    private readonly ModelCommands _modelCommands;
    private readonly ModelQueries _modelQueries;

    public CivitAiImportServiceTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-civit-import-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();
        _settingsCommands = new AppSettingsCommands(_options);
        _settingsQueries = new AppSettingsQueries(_options);
        _modelQueries = new ModelQueries(_options);
        _modelCommands = new ModelCommands(
            _options,
            seaweedFSClient: null!,
            thumbnailGenerator: null!,
            queries: _modelQueries,
            tagCommands: new TagCommands(_options),
            logger: NullLogger<ModelCommands>.Instance);
    }

    public void Dispose()
    {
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

    [Fact]
    public async Task ImportFromUrl_RedHostWithoutKey_Throws()
    {
        var (http, _) = TestHttp.Create();
        var service = new CivitAiImportService(
            new CivitAiClient(http, NullLogger<CivitAiClient>.Instance),
            _modelCommands,
            _modelQueries,
            _settingsQueries,
            NullLogger<CivitAiImportService>.Instance);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            service.ImportFromUrlAsync(
                "https://civitai.red/models/123",
                CancellationToken.None));
        Assert.Equal(ErrorCode.CivitAiApiKeyRequired, ex.Code);
    }

    [Fact]
    public async Task ImportFromUrl_PublicModel_CreatesLocalModel()
    {
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """
            {
              "id": 555,
              "name": "Coverage Checkpoint",
              "type": "Checkpoint",
              "nsfw": false,
              "description": "<p>hi</p>",
              "modelVersions": [
                {
                  "id": 901,
                  "name": "v1.0",
                  "files": [
                    { "id": 1, "name": "model.safetensors", "type": "Model", "primary": true }
                  ],
                  "images": []
                }
              ]
            }
            """);
        var service = new CivitAiImportService(
            new CivitAiClient(http, NullLogger<CivitAiClient>.Instance),
            _modelCommands,
            _modelQueries,
            _settingsQueries,
            NullLogger<CivitAiImportService>.Instance);

        var model = await service.ImportFromUrlAsync(
            "https://civitai.com/models/555",
            CancellationToken.None);

        Assert.Equal(555, model.CivitAIId);
        Assert.Equal("Coverage Checkpoint", model.Name);
        Assert.NotEmpty(model.Versions!);
        Assert.Equal(901, model.Versions![0].CivitAIId);
    }

    [Fact]
    public async Task ImportFromUrl_Duplicate_Throws409()
    {
        var payload = """
            {
              "id": 556,
              "name": "Dup Model",
              "type": "LORA",
              "nsfw": false,
              "modelVersions": [
                { "id": 902, "name": "v1", "files": [{ "name": "dup.safetensors", "type": "Model", "primary": true }], "images": [] }
              ]
            }
            """;
        var (http1, handler1) = TestHttp.Create();
        handler1.Enqueue(HttpStatusCode.OK, payload);
        var service1 = new CivitAiImportService(
            new CivitAiClient(http1, NullLogger<CivitAiClient>.Instance),
            _modelCommands,
            _modelQueries,
            _settingsQueries,
            NullLogger<CivitAiImportService>.Instance);
        await service1.ImportFromUrlAsync("https://civitai.com/models/556", CancellationToken.None);

        var (http2, handler2) = TestHttp.Create();
        handler2.Enqueue(HttpStatusCode.OK, payload);
        var service2 = new CivitAiImportService(
            new CivitAiClient(http2, NullLogger<CivitAiClient>.Instance),
            _modelCommands,
            _modelQueries,
            _settingsQueries,
            NullLogger<CivitAiImportService>.Instance);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            service2.ImportFromUrlAsync("https://civitai.com/models/556", CancellationToken.None));
        Assert.Equal(ErrorCode.DuplicateModel, ex.Code);
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task ImportFromUrl_WithStoredKey_UsesRedApi()
    {
        await _settingsCommands.SetAsync(AppSetting_CivitAiApiKey, "secret-key", CancellationToken.None);
        var (http, handler) = TestHttp.Create();
        handler.Enqueue(HttpStatusCode.OK, """
            {
              "id": 700,
              "name": "Keyed",
              "type": "Checkpoint",
              "nsfw": false,
              "modelVersions": [
                { "id": 701, "name": "v1", "files": [{ "name": "k.safetensors", "type": "Model", "primary": true }], "images": [] }
              ]
            }
            """);
        var service = new CivitAiImportService(
            new CivitAiClient(http, NullLogger<CivitAiClient>.Instance),
            _modelCommands,
            _modelQueries,
            _settingsQueries,
            NullLogger<CivitAiImportService>.Instance);

        await service.ImportFromUrlAsync("https://civitai.com/models/700", CancellationToken.None);
        Assert.StartsWith("https://civitai.red/", handler.Requests[0].RequestUri!.AbsoluteUri);
    }
}
