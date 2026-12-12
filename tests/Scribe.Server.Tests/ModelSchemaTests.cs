using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Scribe.Server;

namespace Scribe.Server.Tests;

public class ModelSchemaTests : IDisposable
{
    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly TagCommands _tagCommands;
    private readonly ModelQueries _queries;
    private readonly ModelCommands _commands;

    public ModelSchemaTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-model-schema-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();
        _tagCommands = new TagCommands(_options);
        _queries = new ModelQueries(_options);
        // Create/list/search/tags never touch Filer; image upload paths are out of scope here.
        _commands = new ModelCommands(
            _options,
            seaweedFSClient: null!,
            thumbnailGenerator: null!,
            queries: _queries,
            tagCommands: _tagCommands,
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
            // best-effort cleanup
        }
    }

    [Fact]
    public async Task Create_UniqueName_ConflictIs409()
    {
        var request = new ModelCreateRequest { Name = "alpha-model" };
        var first = await _commands.CreateAsync(request, CancellationToken.None);
        Assert.Equal("alpha-model", first.Name);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.CreateAsync(request, CancellationToken.None));
        Assert.Equal(ErrorCode.ModelNameOccupied, ex.Code);
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Create_UniqueCivitAiId_ConflictIs409()
    {
        await _commands.CreateAsync(new ModelCreateRequest
        {
            Name = "civit-one",
            CivitAIId = 4242
        }, CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.CreateAsync(new ModelCreateRequest
            {
                Name = "civit-two",
                CivitAIId = 4242
            }, CancellationToken.None));
        Assert.Equal(ErrorCode.ModelCivitAiIdOccupied, ex.Code);
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task VersionFilename_IsGloballyUnique()
    {
        var a = await _commands.CreateAsync(new ModelCreateRequest { Name = "model-a" }, CancellationToken.None);
        var b = await _commands.CreateAsync(new ModelCreateRequest { Name = "model-b" }, CancellationToken.None);

        await _commands.CreateVersionAsync(a.Id, new ModelVersionCreateRequest
        {
            Name = "v1",
            ModelType = "LORA",
            Filename = "shared.safetensors"
        }, CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.CreateVersionAsync(b.Id, new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "Checkpoint",
                Filename = "SHARED.safetensors"
            }, CancellationToken.None));
        Assert.Equal(ErrorCode.ModelVersionFilenameOccupied, ex.Code);
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task FindByFilenames_MatchesBasenameAndPath()
    {
        var model = await _commands.CreateAsync(new ModelCreateRequest { Name = "file-match" }, CancellationToken.None);
        var version = await _commands.CreateVersionAsync(model.Id, new ModelVersionCreateRequest
        {
            Name = "v1",
            ModelType = "LORA",
            Filename = "folder/cool-lora.safetensors"
        }, CancellationToken.None);

        var byBase = await _queries.FindByFilenamesAsync(
            ["cool-lora.safetensors"],
            CancellationToken.None);
        Assert.Contains(byBase, m => m.VersionId == version.Id && m.ModelId == model.Id);

        var byPath = await _queries.FindByFilenamesAsync(
            ["models/loras/cool-lora.safetensors"],
            CancellationToken.None);
        Assert.Contains(byPath, m => m.VersionId == version.Id);
    }

    [Fact]
    public async Task List_Search_MatchesNameFilenameTriggersAndTags()
    {
        var model = await _commands.CreateAsync(new ModelCreateRequest
        {
            Name = "searchable-portrait",
            Description = "soft light study",
            Tags = ["studio-look"]
        }, CancellationToken.None);
        await _commands.CreateVersionAsync(model.Id, new ModelVersionCreateRequest
        {
            Name = "v1",
            ModelType = "LORA",
            Filename = "portrait_v1.safetensors",
            TriggerWords = "neon fox motif"
        }, CancellationToken.None);

        await _commands.CreateAsync(new ModelCreateRequest { Name = "other-zzzz" }, CancellationToken.None);

        var byName = await _queries.ListAsync(
            new ModelListRequest { Search = "searchable-por" },
            CancellationToken.None);
        Assert.Contains(byName.Items!, m => m.Id == model.Id);

        var byFile = await _queries.ListAsync(
            new ModelListRequest { Search = "portrait_v1" },
            CancellationToken.None);
        Assert.Contains(byFile.Items!, m => m.Id == model.Id);

        var byTrigger = await _queries.ListAsync(
            new ModelListRequest { Search = "neon fox" },
            CancellationToken.None);
        Assert.Contains(byTrigger.Items!, m => m.Id == model.Id);

        var byTag = await _queries.ListAsync(
            new ModelListRequest { Search = "studio-look" },
            CancellationToken.None);
        Assert.Contains(byTag.Items!, m => m.Id == model.Id);

        var byDesc = await _queries.ListAsync(
            new ModelListRequest { Search = "soft light" },
            CancellationToken.None);
        Assert.Contains(byDesc.Items!, m => m.Id == model.Id);
    }

    [Fact]
    public async Task Update_ReplacesTags_AndClearsWhenOmitted()
    {
        var model = await _commands.CreateAsync(new ModelCreateRequest
        {
            Name = "taggable",
            Tags = ["alpha", "beta"]
        }, CancellationToken.None);
        Assert.Equal(2, model.Tags?.Count ?? 0);

        await _commands.UpdateAsync(model.Id, new ModelUpdateRequest
        {
            Name = "taggable",
            Tags = ["gamma"]
        }, CancellationToken.None);
        var after = await _queries.GetByIdAsync(model.Id, CancellationToken.None);
        Assert.Single(after.Tags!);
        Assert.Equal("gamma", after.Tags![0].Name);

        await _commands.UpdateAsync(model.Id, new ModelUpdateRequest
        {
            Name = "taggable",
            Tags = []
        }, CancellationToken.None);
        var cleared = await _queries.GetByIdAsync(model.Id, CancellationToken.None);
        Assert.Empty(cleared.Tags ?? []);
    }

    [Fact]
    public async Task CivitAiLocked_BlocksVersionMutations_AllowsNsfwAndTags()
    {
        var model = await _commands.CreateAsync(new ModelCreateRequest
        {
            Name = "locked-import",
            CivitAIId = 9001,
            Tags = ["keep-me"]
        }, CancellationToken.None);

        var lockedCreate = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.CreateVersionAsync(model.Id, new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "LORA",
                Filename = "locked.safetensors"
            }, CancellationToken.None));
        Assert.Equal(ErrorCode.ModelCivitAiLocked, lockedCreate.Code);

        await _commands.UpdateAsync(model.Id, new ModelUpdateRequest
        {
            Name = "should-be-ignored",
            IsNSFW = true,
            Tags = ["keep-me", "nsfw-tag"]
        }, CancellationToken.None);

        var updated = await _queries.GetByIdAsync(model.Id, CancellationToken.None);
        Assert.Equal("locked-import", updated.Name);
        Assert.True(updated.IsNSFW);
        Assert.Equal(2, updated.Tags?.Count ?? 0);
    }

    [Fact]
    public async Task CreateVersion_AllowCivitAiImport_BypassesLock()
    {
        var model = await _commands.CreateAsync(new ModelCreateRequest
        {
            Name = "import-path",
            CivitAIId = 9002
        }, CancellationToken.None);

        var version = await _commands.CreateVersionAsync(
            model.Id,
            new ModelVersionCreateRequest
            {
                Name = "v1",
                ModelType = "Checkpoint",
                Filename = "import-ok.safetensors",
                CivitAIId = 55
            },
            CancellationToken.None,
            allowCivitAiImport: true);

        Assert.Equal("import-ok.safetensors", version.Filename);
        Assert.Equal(55, version.CivitAIId);
    }

    [Fact]
    public async Task Delete_RemovesModelAndVersions()
    {
        var model = await _commands.CreateAsync(new ModelCreateRequest { Name = "doomed" }, CancellationToken.None);
        await _commands.CreateVersionAsync(model.Id, new ModelVersionCreateRequest
        {
            Name = "v1",
            ModelType = "Other",
            Filename = "doomed.safetensors"
        }, CancellationToken.None);

        await _commands.DeleteAsync(model.Id, CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetByIdAsync(model.Id, CancellationToken.None));
        Assert.Equal(ErrorCode.ModelNotFound, ex.Code);

        var matches = await _queries.FindByFilenamesAsync(["doomed.safetensors"], CancellationToken.None);
        Assert.Empty(matches);
    }

    [Fact]
    public async Task GetById_OrdersVersionsLatestFirst()
    {
        var model = await _commands.CreateAsync(new ModelCreateRequest { Name = "dated" }, CancellationToken.None);
        var older = await _commands.CreateVersionAsync(model.Id, new ModelVersionCreateRequest
        {
            Name = "old",
            ModelType = "LORA",
            Filename = "old.safetensors",
            ReleaseDate = "2020-01-01T00:00:00Z"
        }, CancellationToken.None);
        var newer = await _commands.CreateVersionAsync(model.Id, new ModelVersionCreateRequest
        {
            Name = "new",
            ModelType = "LORA",
            Filename = "new.safetensors",
            ReleaseDate = "2024-06-01T00:00:00Z"
        }, CancellationToken.None);

        var detail = await _queries.GetByIdAsync(model.Id, CancellationToken.None);
        Assert.Equal(2, detail.Versions?.Count);
        Assert.Equal(newer.Id, detail.Versions![0].Id);
        Assert.Equal(older.Id, detail.Versions![1].Id);
    }
}
