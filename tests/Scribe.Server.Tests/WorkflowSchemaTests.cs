using System.Text.Json;
using Microsoft.Data.Sqlite;
using Scribe.Server;

namespace Scribe.Server.Tests;

public class WorkflowSchemaTests : IDisposable
{
    private const string ApiPrompt = """{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"}}}""";
    private const string UiWorkflow = """{"nodes":[{"id":1,"type":"CheckpointLoaderSimple"}],"links":[]}""";

    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly TagCommands _tagCommands;
    private readonly WorkflowCommands _commands;
    private readonly WorkflowQueries _queries;

    public WorkflowSchemaTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-wf-schema-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();
        _tagCommands = new TagCommands(_options);
        // Create/list/FTS/jobs never touch Seaweed/Exif; Lazy Value is unused in these tests.
        _commands = new WorkflowCommands(
            _options,
            _tagCommands,
            exiftool: null!,
            seaweed: null!,
            assetQueries: null!);
        _queries = new WorkflowQueries(_options);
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
        var request = new WorkflowCreateRequest
        {
            Name = "unique-wf-name",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        };
        var first = await _commands.CreateAsync(request, CancellationToken.None);
        Assert.Equal("unique-wf-name", first.Name);
        Assert.True(first.HasPrompt);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.CreateAsync(request, CancellationToken.None));
        Assert.Equal(ErrorCode.WorkflowNameOccupied, ex.Code);
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task List_Fts_MatchesNameAndPrompt()
    {
        await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "alpha-searchable",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);

        await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "other-name-zzzz",
            Prompt = JsonDocument.Parse(
                """{"9":{"class_type":"CLIPTextEncode","inputs":{"text":"neon fox motif"}}}""")
                .RootElement.Clone()
        }, CancellationToken.None);

        var byName = await _queries.ListAsync(new WorkflowListRequest { Search = "alpha-search" }, CancellationToken.None);
        Assert.Contains(byName.Items!, w => w.Name == "alpha-searchable");

        var byPrompt = await _queries.ListAsync(new WorkflowListRequest { Search = "neon fox" }, CancellationToken.None);
        Assert.Contains(byPrompt.Items!, w => w.Name == "other-name-zzzz");
    }

    [Fact]
    public async Task InsertJob_WithSourceWorkflowId_MapsOnQuery()
    {
        var wf = await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "job-source-wf",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone(),
            Workflow = JsonDocument.Parse(UiWorkflow).RootElement.Clone()
        }, CancellationToken.None);

        var jobCommands = new ComfyCloudJobCommands(_options);
        var jobId = await jobCommands.InsertAsync(
            cloudJobId: "cloud-wf-src-1",
            sourceAssetId: null,
            status: "queued",
            ingestMetaJson: null,
            promptJson: ApiPrompt,
            cancellationToken: CancellationToken.None,
            sourceWorkflowId: wf.Id);

        var jobQueries = new ComfyCloudJobQueries(_options);
        var job = await jobQueries.GetByIdAsync(jobId, CancellationToken.None);
        Assert.Null(job.SourceAssetId);
        Assert.Null(job.SourceThumbnailStorageKey);
        Assert.Equal(wf.Id, job.SourceWorkflowId);
        Assert.Equal("job-source-wf", job.SourceWorkflowName);
        Assert.True(job.HasPrompt);
    }

    [Fact]
    public async Task InsertJob_FromSaveFromAssetWorkflow_DoesNotLeakSourceAsset()
    {
        // Save-from-asset is fire-and-forget (no SourceAssetId). Jobs from that workflow
        // stay output-only — null SourceAssetId / no source thumb.
        var wf = await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "saved-from-asset-wf",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);
        var jobCommands = new ComfyCloudJobCommands(_options);
        var jobId = await jobCommands.InsertAsync(
            cloudJobId: "cloud-wf-no-leak",
            sourceAssetId: null,
            status: "queued",
            ingestMetaJson: null,
            promptJson: ApiPrompt,
            cancellationToken: CancellationToken.None,
            sourceWorkflowId: wf.Id);

        var jobQueries = new ComfyCloudJobQueries(_options);
        var job = await jobQueries.GetByIdAsync(jobId, CancellationToken.None);
        Assert.Equal(wf.Id, job.SourceWorkflowId);
        Assert.Null(job.SourceAssetId);
        Assert.Null(job.SourceThumbnailStorageKey);
        Assert.Null(job.SourceFileName);
    }

    [Fact]
    public async Task Update_RenamesTagsAndPrompt()
    {
        var created = await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "edit-before-name",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone(),
            Tags = ["wf-edit-a"]
        }, CancellationToken.None);

        var editedPrompt = """{"1":{"class_type":"CLIPTextEncode","inputs":{"text":"edited prompt text"}}}""";
        await _commands.UpdateAsync(created.Id, new WorkflowUpdateRequest
        {
            Name = "edit-after-name",
            Prompt = JsonDocument.Parse(editedPrompt).RootElement.Clone(),
            Tags = ["wf-edit-b", "wf-edit-c"]
        }, CancellationToken.None);

        var detail = await _queries.GetByIdAsync(created.Id, CancellationToken.None);
        Assert.Equal("edit-after-name", detail.Name);
        Assert.Contains("edited prompt text", detail.Prompt);
        Assert.Equal(2, detail.Tags.Count);
        Assert.Contains(detail.Tags, t => t.Name == "wf-edit-b");
        Assert.Contains(detail.Tags, t => t.Name == "wf-edit-c");
        Assert.DoesNotContain(detail.Tags, t => t.Name == "wf-edit-a");
    }

    [Fact]
    public async Task DeleteBatch_RemovesSelectedWorkflows()
    {
        var a = await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "batch-del-a",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);
        var b = await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "batch-del-b",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);
        var keep = await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "batch-del-keep",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);

        await _commands.DeleteBatchAsync([a.Id, b.Id], CancellationToken.None);

        await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetByIdAsync(a.Id, CancellationToken.None));
        await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetByIdAsync(b.Id, CancellationToken.None));
        var still = await _queries.GetByIdAsync(keep.Id, CancellationToken.None);
        Assert.Equal("batch-del-keep", still.Name);
    }

    [Fact]
    public async Task GetPrompt_RequiresPrompt_UiOnlyFails()
    {
        var wf = await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "ui-only-workflow",
            Workflow = JsonDocument.Parse(UiWorkflow).RootElement.Clone()
        }, CancellationToken.None);

        Assert.False(wf.HasPrompt);
        Assert.True(wf.HasWorkflow);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetPromptAsync(wf.Id, CancellationToken.None));
        Assert.Equal(ErrorCode.WorkflowHasNoPrompt, ex.Code);
    }

    [Fact]
    public async Task ExportEnvelope_IncludesPresentPartsOnly()
    {
        var wf = await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "envelope-export",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);

        var (json, fileName) = await _queries.ExportScribeEnvelopeAsync(wf.Id, CancellationToken.None);
        Assert.EndsWith(".json", fileName);
        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement.TryGetProperty("Prompt", out _));
        Assert.False(doc.RootElement.TryGetProperty("Workflow", out _));
    }

    [Fact]
    public async Task Create_RequiresPromptOrWorkflow()
    {
        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.CreateAsync(new WorkflowCreateRequest { Name = "needs-json" }, CancellationToken.None));
        Assert.Equal(ErrorCode.WorkflowJsonInvalid, ex.Code);
    }

    [Fact]
    public async Task Schema_WorkflowsTable_HasNoSourceAssetIdOrAssetId()
    {
        await using var connection = new SqliteConnection(SqliteHelper.BuildConnectionString(_dbPath));
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA table_info(Workflows)";
        await using var reader = await cmd.ExecuteReaderAsync();
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadAsync())
        {
            columns.Add(reader.GetString(1));
        }

        Assert.Contains("Id", columns);
        Assert.Contains("Name", columns);
        Assert.Contains("PromptJson", columns);
        Assert.Contains("WorkflowJson", columns);
        Assert.DoesNotContain("SourceAssetId", columns);
        Assert.DoesNotContain("AssetId", columns);
    }

    [Fact]
    public async Task Create_CaseInsensitiveNameConflict()
    {
        await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "CaseFoldName",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.CreateAsync(new WorkflowCreateRequest
            {
                Name = "casefoldname",
                Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
            }, CancellationToken.None));
        Assert.Equal(ErrorCode.WorkflowNameOccupied, ex.Code);
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task DeleteWorkflow_SetsJobSourceWorkflowIdNull()
    {
        var wf = await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "delete-sets-null-wf",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);

        var jobCommands = new ComfyCloudJobCommands(_options);
        var jobId = await jobCommands.InsertAsync(
            cloudJobId: "cloud-wf-delete-src",
            sourceAssetId: null,
            status: "queued",
            ingestMetaJson: null,
            promptJson: ApiPrompt,
            cancellationToken: CancellationToken.None,
            sourceWorkflowId: wf.Id);

        await _commands.DeleteAsync(wf.Id, CancellationToken.None);

        var jobQueries = new ComfyCloudJobQueries(_options);
        var job = await jobQueries.GetByIdAsync(jobId, CancellationToken.None);
        Assert.Null(job.SourceWorkflowId);
        Assert.Null(job.SourceWorkflowName);
        Assert.Null(job.SourceAssetId);
        Assert.Equal("queued", job.Status);
    }

    [Fact]
    public async Task ExportEnvelope_BothParts_WhenPresent()
    {
        var wf = await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "envelope-both-parts",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone(),
            Workflow = JsonDocument.Parse(UiWorkflow).RootElement.Clone()
        }, CancellationToken.None);

        var (json, fileName) = await _queries.ExportScribeEnvelopeAsync(wf.Id, CancellationToken.None);
        Assert.Equal("envelope-both-parts.json", fileName);
        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement.TryGetProperty("Prompt", out var prompt));
        Assert.True(WorkflowJson.IsApiPrompt(prompt));
        Assert.True(doc.RootElement.TryGetProperty("Workflow", out var workflow));
        Assert.True(WorkflowJson.IsUiWorkflow(workflow));
        // Scribe↔Scribe envelope — never a bare Prompt/UI-only root for library export.
        Assert.Equal(2, doc.RootElement.EnumerateObject().Count());
    }

    [Fact]
    public async Task GetPrompt_ReturnsApiPromptGraph()
    {
        var edited = """{"7":{"class_type":"CLIPTextEncode","inputs":{"text":"compare left"},"_meta":{"title":"Positive"}}}""";
        var wf = await _commands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "prompt-graph-wf",
            Prompt = JsonDocument.Parse(edited).RootElement.Clone()
        }, CancellationToken.None);

        var model = await _queries.GetPromptAsync(wf.Id, CancellationToken.None);
        Assert.Equal(wf.Id, model.WorkflowId);
        Assert.True(WorkflowJson.IsApiPrompt(model.Prompt));
        Assert.True(model.Prompt.TryGetProperty("7", out var node));
        Assert.Equal("CLIPTextEncode", node.GetProperty("class_type").GetString());
    }
}
