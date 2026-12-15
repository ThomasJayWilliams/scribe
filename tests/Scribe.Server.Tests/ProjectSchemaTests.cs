using System.Text.Json;
using Microsoft.Data.Sqlite;
using Scribe.Server;

namespace Scribe.Server.Tests;

public class ProjectSchemaTests : IDisposable
{
    private const string ApiPrompt = """{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"}}}""";

    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly ProjectCommands _commands;
    private readonly ProjectQueries _queries;
    private readonly WorkflowCommands _workflowCommands;
    private readonly WorkflowQueries _workflowQueries;
    private readonly ComfyCloudJobCommands _jobCommands;
    private readonly ComfyCloudJobQueries _jobQueries;
    private readonly AssetQueries _assetQueries;

    public ProjectSchemaTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-proj-schema-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();

        var tagCommands = new TagCommands(_options);
        _workflowCommands = new WorkflowCommands(
            _options,
            tagCommands,
            exiftool: null!,
            seaweed: null!,
            assetQueries: null!);
        _workflowQueries = new WorkflowQueries(_options);
        _jobCommands = new ComfyCloudJobCommands(_options);
        _jobQueries = new ComfyCloudJobQueries(_options);
        // AssetQueries needs tools for non-list paths; list/filter only hits SQLite.
        _assetQueries = new AssetQueries(
            exiftoolWrapper: null!,
            seaweedFSClient: null!,
            scribeDBOptions: _options);

        _queries = new ProjectQueries(_options);
        var pipelineQueries = new PipelineQueries(_options);
        var pipelineCommands = new PipelineCommands(_options, pipelineQueries);
        _commands = new ProjectCommands(
            _options,
            _queries,
            assetCommands: new Lazy<AssetCommands>(() =>
                throw new InvalidOperationException("Asset delete not used in this fixture.")),
            workflowCommands: new Lazy<WorkflowCommands>(() => _workflowCommands),
            pipelineCommands: new Lazy<PipelineCommands>(() => pipelineCommands));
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
        var request = new ProjectCreateRequest { Name = "alpha-project" };
        var first = await _commands.CreateAsync(request, CancellationToken.None);
        Assert.Equal("alpha-project", first.Name);
        Assert.False(first.IsFinished);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.CreateAsync(request, CancellationToken.None));
        Assert.Equal(ErrorCode.ProjectNameOccupied, ex.Code);
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Create_CaseInsensitiveUnique()
    {
        await _commands.CreateAsync(new ProjectCreateRequest { Name = "CaseProject" }, CancellationToken.None);
        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.CreateAsync(new ProjectCreateRequest { Name = "caseproject" }, CancellationToken.None));
        Assert.Equal(ErrorCode.ProjectNameOccupied, ex.Code);
    }

    [Fact]
    public async Task Finish_BlocksManualLink_UnfreezeAllows()
    {
        var project = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "finish-gate" },
            CancellationToken.None);
        var wf = await _workflowCommands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "finish-wf-source",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);

        await _commands.LinkWorkflowAsync(
            project.Id,
            new ProjectLinkWorkflowRequest { WorkflowId = wf.Id },
            CancellationToken.None);

        await _commands.FinishAsync(project.Id, CancellationToken.None);

        var blocked = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.LinkWorkflowAsync(
                project.Id,
                new ProjectLinkWorkflowRequest { WorkflowId = wf.Id },
                CancellationToken.None));
        Assert.Equal(ErrorCode.ProjectFinished, blocked.Code);

        await _commands.UnfreezeAsync(project.Id, CancellationToken.None);
        await _commands.LinkWorkflowAsync(
            project.Id,
            new ProjectLinkWorkflowRequest { WorkflowId = wf.Id },
            CancellationToken.None);
    }

    [Fact]
    public async Task GetById_ReportsSourceAndOutputAssetCounts()
    {
        var project = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "count-roles", Description = "role counts" },
            CancellationToken.None);
        var sourceId = await InsertStubAssetAsync("count-source-hash", "src.png");
        var outputId = await InsertStubAssetAsync("count-output-hash", "out.png");
        await _commands.LinkAssetAsync(
            project.Id,
            new ProjectLinkAssetRequest { AssetId = sourceId, Role = "Source" },
            CancellationToken.None);
        await _commands.LinkAssetAsync(
            project.Id,
            new ProjectLinkAssetRequest { AssetId = outputId, Role = "Output" },
            CancellationToken.None);

        var detail = await _queries.GetByIdAsync(project.Id, CancellationToken.None);
        Assert.Equal("role counts", detail.Description);
        Assert.False(detail.IsFinished);
        Assert.Equal(2, detail.AssetCount);
        Assert.Equal(1, detail.SourceAssetCount);
        Assert.Equal(1, detail.OutputAssetCount);
        Assert.Equal(0, detail.WorkflowCount);
        Assert.Equal(0, detail.JobCount);
    }

    [Fact]
    public async Task AutoAttachJob_FromWorkflow_OnlyUnfinishedProjects()
    {
        var active = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "active-attach" },
            CancellationToken.None);
        var finished = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "finished-attach" },
            CancellationToken.None);

        var wf = await _workflowCommands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "attach-source-wf",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);

        await _commands.LinkWorkflowAsync(
            active.Id,
            new ProjectLinkWorkflowRequest { WorkflowId = wf.Id },
            CancellationToken.None);
        await _commands.LinkWorkflowAsync(
            finished.Id,
            new ProjectLinkWorkflowRequest { WorkflowId = wf.Id },
            CancellationToken.None);
        await _commands.FinishAsync(finished.Id, CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            "cloud-job-attach-1",
            sourceAssetId: null,
            status: "queued",
            ingestMetaJson: null,
            promptJson: ApiPrompt,
            CancellationToken.None,
            sourceWorkflowId: wf.Id);

        await _commands.AutoAttachJobAsync(jobId, null, wf.Id, CancellationToken.None);

        var activeJobs = await _jobQueries.ListRecentAsync(20, CancellationToken.None, active.Id);
        Assert.Contains(activeJobs, j => j.Id == jobId);

        var finishedJobs = await _jobQueries.ListRecentAsync(20, CancellationToken.None, finished.Id);
        Assert.DoesNotContain(finishedJobs, j => j.Id == jobId);
    }

    [Fact]
    public async Task AutoAttachJob_ExplicitProjectId_PinsUnfinishedOnly()
    {
        var active = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "pin-active" },
            CancellationToken.None);
        var finished = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "pin-finished" },
            CancellationToken.None);
        await _commands.FinishAsync(finished.Id, CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            "cloud-job-pin-1",
            sourceAssetId: null,
            status: "queued",
            ingestMetaJson: null,
            promptJson: ApiPrompt,
            CancellationToken.None,
            sourceWorkflowId: null);

        await _commands.AutoAttachJobAsync(
            jobId, null, null, CancellationToken.None, active.Id);
        await _commands.AutoAttachJobAsync(
            jobId, null, null, CancellationToken.None, finished.Id);

        var activeJobs = await _jobQueries.ListRecentAsync(20, CancellationToken.None, active.Id);
        Assert.Contains(activeJobs, j => j.Id == jobId);

        var finishedJobs = await _jobQueries.ListRecentAsync(20, CancellationToken.None, finished.Id);
        Assert.DoesNotContain(finishedJobs, j => j.Id == jobId);
    }

    [Fact]
    public async Task AutoAttachOutputAssets_LinksRoleOutput()
    {
        var project = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "output-attach" },
            CancellationToken.None);
        var wf = await _workflowCommands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "output-attach-wf",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);
        await _commands.LinkWorkflowAsync(
            project.Id,
            new ProjectLinkWorkflowRequest { WorkflowId = wf.Id },
            CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            "cloud-job-output-1",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: ApiPrompt,
            CancellationToken.None,
            sourceWorkflowId: wf.Id);
        await _commands.AutoAttachJobAsync(jobId, null, wf.Id, CancellationToken.None);

        var assetId = await InsertStubAssetAsync("output-hash-1", "out-a.png");
        await _commands.AutoAttachOutputAssetsAsync(jobId, [assetId], CancellationToken.None);

        var listed = await _assetQueries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter
            {
                ProjectId = project.Id,
                ProjectAssetRole = "Output"
            }
        }, CancellationToken.None);

        Assert.Contains(listed.Items!, a => a.Id == assetId);

        var asSource = await _assetQueries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter
            {
                ProjectId = project.Id,
                ProjectAssetRole = "Source"
            }
        }, CancellationToken.None);
        Assert.DoesNotContain(asSource.Items!, a => a.Id == assetId);
    }

    [Fact]
    public async Task AutoAttachOutputAssets_ExplicitProjectId_PinsOutput()
    {
        var project = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "output-pin" },
            CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            "cloud-job-output-pin-1",
            sourceAssetId: null,
            status: "succeeded",
            ingestMetaJson: null,
            promptJson: ApiPrompt,
            CancellationToken.None,
            sourceWorkflowId: null);

        var assetId = await InsertStubAssetAsync("output-pin-hash", "out-pin.png");
        await _commands.AutoAttachOutputAssetsAsync(
            jobId, [assetId], CancellationToken.None, project.Id);

        var listed = await _assetQueries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter
            {
                ProjectId = project.Id,
                ProjectAssetRole = "Output"
            }
        }, CancellationToken.None);

        Assert.Contains(listed.Items!, a => a.Id == assetId);
    }

    [Fact]
    public async Task WorkflowList_ProjectId_ScopesMembers()
    {
        var project = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "wf-scope" },
            CancellationToken.None);
        var inProj = await _workflowCommands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "in-project-wf",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);
        var outProj = await _workflowCommands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "out-project-wf",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);
        await _commands.LinkWorkflowAsync(
            project.Id,
            new ProjectLinkWorkflowRequest { WorkflowId = inProj.Id },
            CancellationToken.None);

        var scoped = await _workflowQueries.ListAsync(new WorkflowListRequest
        {
            ProjectId = project.Id,
            PageSize = 50,
            PageNumber = 1
        }, CancellationToken.None);

        Assert.Contains(scoped.Items!, w => w.Id == inProj.Id);
        Assert.DoesNotContain(scoped.Items!, w => w.Id == outProj.Id);
    }

    [Fact]
    public async Task Delete_RemovesLinks_KeepsJobs()
    {
        var project = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "delete-links" },
            CancellationToken.None);
        var wf = await _workflowCommands.CreateAsync(new WorkflowCreateRequest
        {
            Name = "delete-links-wf",
            Prompt = JsonDocument.Parse(ApiPrompt).RootElement.Clone()
        }, CancellationToken.None);
        await _commands.LinkWorkflowAsync(
            project.Id,
            new ProjectLinkWorkflowRequest { WorkflowId = wf.Id },
            CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            "cloud-job-delete-1",
            sourceAssetId: null,
            status: "queued",
            ingestMetaJson: null,
            promptJson: ApiPrompt,
            CancellationToken.None,
            sourceWorkflowId: wf.Id);
        await _commands.AutoAttachJobAsync(jobId, null, wf.Id, CancellationToken.None);

        await _commands.DeleteAsync(project.Id, new ProjectDeleteRequest(), CancellationToken.None);

        var missing = await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetByIdAsync(project.Id, CancellationToken.None));
        Assert.Equal(ErrorCode.ProjectNotFound, missing.Code);

        // Workflow and job rows remain (isolation / never delete jobs).
        var stillWf = await _workflowQueries.GetByIdAsync(wf.Id, CancellationToken.None);
        Assert.Equal(wf.Id, stillWf.Id);
        var stillJob = await _jobQueries.GetByIdAsync(jobId, CancellationToken.None);
        Assert.Equal(jobId, stillJob.Id);
    }

    [Fact]
    public void NormalizeRole_AcceptsSourceOutput_RejectsOther()
    {
        Assert.Equal("Source", ProjectNames.NormalizeRole("source"));
        Assert.Equal("Output", ProjectNames.NormalizeRole("OUTPUT"));
        var ex = Assert.Throws<ServerException>(() => ProjectNames.NormalizeRole("All"));
        Assert.Equal(ErrorCode.ProjectAssetRoleInvalid, ex.Code);
    }

    [Fact]
    public void ValidateName_EnforcesLength()
    {
        var shortName = Assert.Throws<ServerException>(() => ProjectNames.Validate("abc"));
        Assert.Equal(ErrorCode.ProjectNameInvalid, shortName.Code);
        var longName = Assert.Throws<ServerException>(() =>
            ProjectNames.Validate(new string('p', 51)));
        Assert.Equal(ErrorCode.ProjectNameInvalid, longName.Code);
        Assert.Equal("valid-name", ProjectNames.Validate("  valid-name  "));
    }

    [Fact]
    public async Task UnlinkAsset_RemovesOnlyRequestedRole()
    {
        var project = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "unlink-role" },
            CancellationToken.None);
        var assetId = await InsertStubAssetAsync("unlink-role-hash", "both.png");
        await _commands.LinkAssetAsync(
            project.Id,
            new ProjectLinkAssetRequest { AssetId = assetId, Role = "Source" },
            CancellationToken.None);
        await _commands.LinkAssetAsync(
            project.Id,
            new ProjectLinkAssetRequest { AssetId = assetId, Role = "Output" },
            CancellationToken.None);

        await _commands.UnlinkAssetAsync(project.Id, assetId, "Source", CancellationToken.None);

        var detail = await _queries.GetByIdAsync(project.Id, CancellationToken.None);
        Assert.Equal(0, detail.SourceAssetCount);
        Assert.Equal(1, detail.OutputAssetCount);
        Assert.Equal(1, detail.AssetCount);
    }

    [Fact]
    public async Task LinkAssetsBatch_LinksAllIdsAsSource()
    {
        var project = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "batch-link" },
            CancellationToken.None);
        var a = await InsertStubAssetAsync("batch-link-a", "a.png");
        var b = await InsertStubAssetAsync("batch-link-b", "b.png");
        var missing = a + b + 999_999;

        await _commands.LinkAssetsBatchAsync(
            project.Id,
            new ProjectLinkAssetsBatchRequest
            {
                AssetIds = [a, b, missing, a],
                Role = "Source"
            },
            CancellationToken.None);

        var detail = await _queries.GetByIdAsync(project.Id, CancellationToken.None);
        Assert.Equal(2, detail.SourceAssetCount);
        Assert.Equal(0, detail.OutputAssetCount);
        Assert.Equal(2, detail.AssetCount);

        // Idempotent second call.
        await _commands.LinkAssetsBatchAsync(
            project.Id,
            new ProjectLinkAssetsBatchRequest { AssetIds = [a, b], Role = "Source" },
            CancellationToken.None);
        detail = await _queries.GetByIdAsync(project.Id, CancellationToken.None);
        Assert.Equal(2, detail.AssetCount);
    }

    [Fact]
    public async Task AssetList_OmittingRole_ReturnsAllMemberships()
    {
        var project = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "all-roles" },
            CancellationToken.None);
        var sourceId = await InsertStubAssetAsync("all-src-hash", "s.png");
        var outputId = await InsertStubAssetAsync("all-out-hash", "o.png");
        await _commands.LinkAssetAsync(
            project.Id,
            new ProjectLinkAssetRequest { AssetId = sourceId, Role = "Source" },
            CancellationToken.None);
        await _commands.LinkAssetAsync(
            project.Id,
            new ProjectLinkAssetRequest { AssetId = outputId, Role = "Output" },
            CancellationToken.None);

        var all = await _assetQueries.GetShortAssetsAsync(new AssetShortGetRequest
        {
            PageNumber = 1,
            PageSize = 50,
            Filter = new AssetFilter { ProjectId = project.Id }
        }, CancellationToken.None);

        Assert.Contains(all.Items!, a => a.Id == sourceId);
        Assert.Contains(all.Items!, a => a.Id == outputId);
    }

    [Fact]
    public async Task AutoAttachJob_FromSourceAsset_LinksUnfinished()
    {
        var project = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "asset-attach" },
            CancellationToken.None);
        var assetId = await InsertStubAssetAsync("asset-attach-hash", "src-run.png");
        await _commands.LinkAssetAsync(
            project.Id,
            new ProjectLinkAssetRequest { AssetId = assetId, Role = "Source" },
            CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            "cloud-job-asset-attach-1",
            sourceAssetId: assetId,
            status: "queued",
            ingestMetaJson: null,
            promptJson: ApiPrompt,
            CancellationToken.None,
            sourceWorkflowId: null);
        await _commands.AutoAttachJobAsync(jobId, assetId, null, CancellationToken.None);

        var jobs = await _jobQueries.ListRecentAsync(20, CancellationToken.None, project.Id);
        Assert.Contains(jobs, j => j.Id == jobId);
    }

    [Fact]
    public async Task List_FinishedFilter_ScopesRows()
    {
        var active = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "list-active" },
            CancellationToken.None);
        var finished = await _commands.CreateAsync(
            new ProjectCreateRequest { Name = "list-finished" },
            CancellationToken.None);
        await _commands.FinishAsync(finished.Id, CancellationToken.None);

        var activeOnly = await _queries.ListAsync(new ProjectListRequest
        {
            Finished = false,
            PageSize = 50,
            PageNumber = 1
        }, CancellationToken.None);
        Assert.Contains(activeOnly.Items!, p => p.Id == active.Id);
        Assert.DoesNotContain(activeOnly.Items!, p => p.Id == finished.Id);

        var finishedOnly = await _queries.ListAsync(new ProjectListRequest
        {
            Finished = true,
            PageSize = 50,
            PageNumber = 1
        }, CancellationToken.None);
        Assert.Contains(finishedOnly.Items!, p => p.Id == finished.Id);
        Assert.DoesNotContain(finishedOnly.Items!, p => p.Id == active.Id);
    }

    [Fact]
    public async Task Schema_ProjectsTables_Exist()
    {
        await using var connection = new SqliteConnection(
            SqliteHelper.BuildConnectionString(_options.DatabasePath));
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT name FROM sqlite_master
            WHERE type = 'table'
              AND name IN ('Projects', 'ProjectAssets', 'ProjectWorkflows', 'ProjectJobs', 'ProjectPipelines')
            ORDER BY name
            """;
        var names = new List<string>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        Assert.Equal(
            ["ProjectAssets", "ProjectJobs", "ProjectPipelines", "ProjectWorkflows", "Projects"],
            names);
    }

    private async Task<long> InsertStubAssetAsync(string hash, string fileName)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        await using var connection = new SqliteConnection(
            SqliteHelper.BuildConnectionString(_options.DatabasePath));
        await connection.OpenAsync();
        await using var insert = connection.CreateCommand();
        insert.CommandText = """
            INSERT INTO Assets (
                FileName, FileType, MIMEType, ContentHash, IsNSFW, SizeBytes, Comment,
                AssetStorageKey, ThumbnailStorageKey, PixelWidth, PixelHeight,
                Duration, Megapixels, FrameRate, UploadDate, HasWorkflow, HasPrompt
            ) VALUES (
                $fileName, 'png', 'image/png', $hash, 0, 12, NULL,
                $assetKey, $thumbKey, 8, 8,
                NULL, 0.000064, NULL, $upload, 0, 0
            )
            RETURNING Id
            """;
        insert.Parameters.AddWithValue("$fileName", fileName);
        insert.Parameters.AddWithValue("$hash", hash);
        insert.Parameters.AddWithValue("$assetKey", "assets/" + hash);
        insert.Parameters.AddWithValue("$thumbKey", "thumbs/" + hash);
        insert.Parameters.AddWithValue("$upload", now);
        var id = await insert.ExecuteScalarAsync();
        return Convert.ToInt64(id);
    }
}
