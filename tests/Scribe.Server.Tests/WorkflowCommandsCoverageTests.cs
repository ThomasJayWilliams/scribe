using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;

namespace Scribe.Server.Tests;

public sealed class WorkflowCommandsCoverageTests : IDisposable
{
    private const string ApiPrompt = """{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"}}}""";

    private readonly string _dbPath;
    private readonly WorkflowCommands _commands;
    private readonly WorkflowQueries _queries;

    public WorkflowCommandsCoverageTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-wf-cov-{Guid.NewGuid():N}.db");
        var options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(options).Initialize();
        _commands = new WorkflowCommands(
            options,
            new TagCommands(options),
            exiftool: null!,
            seaweed: null!,
            assetQueries: null!);
        _queries = new WorkflowQueries(options);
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
    public async Task CreateBatchAsync_CreatesAndReportsErrors()
    {
        var good = Encoding.UTF8.GetBytes(ApiPrompt);
        var bad = Encoding.UTF8.GetBytes("{not-json");
        var request = new WorkflowBatchAddRequest
        {
            Tags = ["batch-tag"],
            Files =
            [
                new FormFile(new MemoryStream(good), 0, good.Length, "Files", "good.json")
                {
                    Headers = new HeaderDictionary(),
                    ContentType = "application/json"
                },
                new FormFile(new MemoryStream(bad), 0, bad.Length, "Files", "bad.json")
                {
                    Headers = new HeaderDictionary(),
                    ContentType = "application/json"
                }
            ]
        };

        var result = await _commands.CreateBatchAsync(request, CancellationToken.None);
        Assert.Single(result.Items!);
        Assert.Single(result.Errors!);
        Assert.Equal("bad.json", result.Errors![0].FileName);

        var detail = await _queries.GetByIdAsync(result.Items![0].Id, CancellationToken.None);
        Assert.Contains(detail.Tags!, t => t.Name == "batch-tag");
    }

    [Fact]
    public async Task CreateBatchAsync_Empty_Throws()
    {
        await Assert.ThrowsAsync<ServerException>(
            () => _commands.CreateBatchAsync(
                new WorkflowBatchAddRequest { Files = [] },
                CancellationToken.None));
    }

    [Fact]
    public async Task DeleteAsync_RemovesWorkflow()
    {
        var created = await _commands.CreateAsync(
            new WorkflowCreateRequest
            {
                Name = "delete-me-wf",
                Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
            },
            CancellationToken.None);

        await _commands.DeleteAsync(created.Id, CancellationToken.None);
        await Assert.ThrowsAsync<ServerException>(
            () => _queries.GetByIdAsync(created.Id, CancellationToken.None));
    }
}
