using Microsoft.Data.Sqlite;
using Scribe.Server;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

public sealed class TagAndSettingsCommandsTests : IDisposable
{
    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly TagCommands _tagCommands;
    private readonly TagQueries _tagQueries;
    private readonly AppSettingsCommands _settingsCommands;
    private readonly AppSettingsQueries _settingsQueries;

    public TagAndSettingsCommandsTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-tag-settings-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();
        _tagCommands = new TagCommands(_options);
        _tagQueries = new TagQueries(_options);
        _settingsCommands = new AppSettingsCommands(_options);
        _settingsQueries = new AppSettingsQueries(_options);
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
    public async Task Tags_Insert_List_Update_Delete()
    {
        var created = await _tagCommands.InsertTagAsync("alpha-tag", CancellationToken.None);
        Assert.True(created.Id > 0);
        Assert.Equal("alpha-tag", created.Name);
        Assert.False(string.IsNullOrWhiteSpace(created.Color));

        var occupied = await Assert.ThrowsAsync<ServerException>(() =>
            _tagCommands.InsertTagAsync("alpha-tag", CancellationToken.None));
        Assert.Equal(ErrorCode.TagNameIsOccupied, occupied.Code);
        Assert.Equal(409, occupied.StatusCode);

        var many = await _tagCommands.InsertManyTagsAsync(
            ["beta-tag", "alpha-tag", "gamma-tag"],
            CancellationToken.None);
        Assert.Contains(many, t => t.Name == "beta-tag");
        Assert.Contains(many, t => t.Name == "alpha-tag");
        Assert.Contains(many, t => t.Name == "gamma-tag");

        var listed = await _tagQueries.GetAsync(
            new TagGetRequest { Name = "beta", PageNumber = 1, PageSize = 50 },
            CancellationToken.None);
        Assert.Contains(listed.Items!, t => t.Name == "beta-tag");
        Assert.DoesNotContain(listed.Items!, t => t.Name == "gamma-tag");

        await _tagCommands.UpdateTagAsync(created.Id, "alpha-renamed", CancellationToken.None);
        var afterRename = await _tagQueries.GetAsync(
            new TagGetRequest { Name = "alpha-renamed", PageNumber = 1, PageSize = 50 },
            CancellationToken.None);
        Assert.Contains(afterRename.Items!, t => t.Id == created.Id && t.Name == "alpha-renamed");

        var conflict = await Assert.ThrowsAsync<ServerException>(() =>
            _tagCommands.UpdateTagAsync(created.Id, "beta-tag", CancellationToken.None));
        Assert.Equal(ErrorCode.TagNameIsOccupied, conflict.Code);
        Assert.Equal(409, conflict.StatusCode);

        var missing = await Assert.ThrowsAsync<ServerException>(() =>
            _tagCommands.UpdateTagAsync(999_999, "nope", CancellationToken.None));
        Assert.Equal(ErrorCode.TagDoesNotExist, missing.Code);

        await _tagCommands.DeleteTagAsync(created.Id, CancellationToken.None);
        var gone = await Assert.ThrowsAsync<ServerException>(() =>
            _tagCommands.DeleteTagAsync(created.Id, CancellationToken.None));
        Assert.Equal(ErrorCode.TagDoesNotExist, gone.Code);
    }

    [Fact]
    public async Task AppSettings_Set_Get_Delete()
    {
        Assert.Null(await _settingsQueries.GetAsync(AppSetting_TabCloseMode, CancellationToken.None));

        await _settingsCommands.SetAsync(AppSetting_TabCloseMode, TabCloseMode_Ask, CancellationToken.None);
        Assert.Equal(
            TabCloseMode_Ask,
            await _settingsQueries.GetAsync(AppSetting_TabCloseMode, CancellationToken.None));

        await _settingsCommands.SetAsync(AppSetting_TabCloseMode, TabCloseMode_Shutdown, CancellationToken.None);
        Assert.Equal(
            TabCloseMode_Shutdown,
            await _settingsQueries.GetAsync(AppSetting_TabCloseMode, CancellationToken.None));

        await _settingsCommands.DeleteAsync(AppSetting_TabCloseMode, CancellationToken.None);
        Assert.Null(await _settingsQueries.GetAsync(AppSetting_TabCloseMode, CancellationToken.None));
    }
}
