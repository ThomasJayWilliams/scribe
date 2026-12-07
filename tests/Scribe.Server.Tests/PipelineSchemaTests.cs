using System.Text.Json;
using Microsoft.Data.Sqlite;
using Scribe.Server;
using static Scribe.Server.DataConstants;

namespace Scribe.Server.Tests;

public class PipelineSchemaTests : IDisposable
{
    private const string ApiPromptA = """
        {"9":{"class_type":"SaveImage","inputs":{"images":["8",0]}},
         "8":{"class_type":"VAEDecode","inputs":{"samples":["7",0],"vae":["4",2]}}}
        """;

    private const string ApiPromptB = """
        {"10":{"class_type":"LoadImage","inputs":{"image":"in.png"}},
         "11":{"class_type":"PreviewImage","inputs":{"images":["10",0]}}}
        """;

    private readonly string _dbPath;
    private readonly ScribeDBOptions _options;
    private readonly WorkflowCommands _workflowCommands;
    private readonly PipelineCommands _commands;
    private readonly PipelineQueries _queries;
    private readonly ProjectCommands _projectCommands;
    private readonly ProjectQueries _projectQueries;
    private readonly ComfyCloudJobCommands _jobCommands;
    private readonly ComfyCloudJobQueries _jobQueries;

    public PipelineSchemaTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"scribe-pipe-schema-{Guid.NewGuid():N}.db");
        _options = new ScribeDBOptions { DatabasePath = _dbPath };
        new ScribeDBContext(_options).Initialize();

        var tagCommands = new TagCommands(_options);
        _workflowCommands = new WorkflowCommands(
            _options,
            tagCommands,
            exiftool: null!,
            seaweed: null!,
            assetQueries: null!);
        _queries = new PipelineQueries(_options);
        _commands = new PipelineCommands(_options, _queries);
        _projectQueries = new ProjectQueries(_options);
        _projectCommands = new ProjectCommands(
            _options,
            _projectQueries,
            assetCommands: new Lazy<AssetCommands>(() =>
                throw new InvalidOperationException("Asset delete not used.")),
            workflowCommands: new Lazy<WorkflowCommands>(() => _workflowCommands),
            pipelineCommands: new Lazy<PipelineCommands>(() => _commands));
        _jobCommands = new ComfyCloudJobCommands(_options);
        _jobQueries = new ComfyCloudJobQueries(_options);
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
    public async Task Schema_PipelinesTables_Exist_WithoutPipelineRuns()
    {
        await using var connection = new SqliteConnection(
            SqliteHelper.BuildConnectionString(_options.DatabasePath));
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT name FROM sqlite_master
            WHERE type = 'table'
              AND name IN ('Pipelines', 'PipelineStages', 'ProjectPipelines', 'PipelineRuns')
            ORDER BY name
            """;
        var names = new List<string>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        Assert.Equal(["PipelineStages", "Pipelines", "ProjectPipelines"], names);

        await using var jobs = connection.CreateCommand();
        jobs.CommandText = "PRAGMA table_info(ComfyCloudJobs)";
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var jobReader = await jobs.ExecuteReaderAsync();
        while (await jobReader.ReadAsync())
        {
            columns.Add(jobReader.GetString(1));
        }

        Assert.Contains("PipelineId", columns);
        Assert.Contains("PipelineStageOrder", columns);
        Assert.Contains("PipelinePauseAfterEachStage", columns);
        Assert.DoesNotContain("PipelineRunId", columns);

        await using var pipes = connection.CreateCommand();
        pipes.CommandText = "PRAGMA table_info(Pipelines)";
        var pipeColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var pipeReader = await pipes.ExecuteReaderAsync();
        while (await pipeReader.ReadAsync())
        {
            pipeColumns.Add(pipeReader.GetString(1));
        }

        Assert.DoesNotContain("PauseAfterEachStage", pipeColumns);
    }

    [Fact]
    public async Task Create_UniqueName_ConflictIs409()
    {
        var (a, b) = await CreateTwoWorkflowsAsync("name-wf-a", "name-wf-b");
        var request = TwoStageRequest("unique-pipe-name", a.Id, b.Id);
        var first = await _commands.CreateAsync(request, CancellationToken.None);
        Assert.Equal("unique-pipe-name", first.Name);
        Assert.Equal(2, first.Stages.Count);

        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.CreateAsync(request, CancellationToken.None));
        Assert.Equal(ErrorCode.PipelineNameOccupied, ex.Code);
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Create_CaseInsensitiveUnique()
    {
        var (a, b) = await CreateTwoWorkflowsAsync("case-wf-a", "case-wf-b");
        await _commands.CreateAsync(TwoStageRequest("CasePipeName", a.Id, b.Id), CancellationToken.None);
        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.CreateAsync(TwoStageRequest("casepipename", a.Id, b.Id), CancellationToken.None));
        Assert.Equal(ErrorCode.PipelineNameOccupied, ex.Code);
    }

    [Fact]
    public async Task Create_StoresHandoffJsonPins_NotJunction()
    {
        var (a, b) = await CreateTwoWorkflowsAsync("hand-wf-a", "hand-wf-b");
        var created = await _commands.CreateAsync(
            TwoStageRequest("handoff-json-pipe", a.Id, b.Id),
            CancellationToken.None);

        Assert.Empty(created.Stages[0].HandoffPins);
        Assert.Single(created.Stages[1].HandoffPins);
        Assert.Equal("9", created.Stages[1].HandoffPins[0].From.NodeId);
        Assert.Equal("10", created.Stages[1].HandoffPins[0].To.NodeId);

        await using var connection = new SqliteConnection(
            SqliteHelper.BuildConnectionString(_options.DatabasePath));
        await connection.OpenAsync();
        await using var read = connection.CreateCommand();
        read.CommandText = """
            SELECT HandoffJson FROM PipelineStages
            WHERE PipelineId = $id AND StageOrder = 1
            """;
        read.Parameters.AddWithValue("$id", created.Id);
        var raw = Convert.ToString(await read.ExecuteScalarAsync());
        Assert.False(string.IsNullOrWhiteSpace(raw));
        using var doc = JsonDocument.Parse(raw!);
        Assert.Equal(JsonValueKind.Array, doc.RootElement.ValueKind);
        var pin = doc.RootElement[0];
        Assert.Equal("9", pin.GetProperty("from").GetProperty("nodeId").GetString());
        Assert.Equal(0, pin.GetProperty("from").GetProperty("slot").GetInt32());
        Assert.Equal("10", pin.GetProperty("to").GetProperty("nodeId").GetString());
        Assert.Equal(0, pin.GetProperty("to").GetProperty("slot").GetInt32());
    }

    [Fact]
    public async Task Create_RequiresPinBetweenStages()
    {
        var (a, b) = await CreateTwoWorkflowsAsync("nopin-a", "nopin-b");
        var ex = await Assert.ThrowsAsync<ServerException>(() =>
            _commands.CreateAsync(new PipelineCreateRequest
            {
                Name = "needs-pins-pipe",
                Stages =
                [
                    new PipelineStageWriteModel { WorkflowId = a.Id },
                    new PipelineStageWriteModel { WorkflowId = b.Id, HandoffPins = [] }
                ]
            }, CancellationToken.None));
        Assert.Equal(ErrorCode.PipelineHandoffInvalid, ex.Code);
    }

    [Fact]
    public async Task Validate_RejectsMissingFromNode()
    {
        var (a, b) = await CreateTwoWorkflowsAsync("badpin-a", "badpin-b");
        var result = await _commands.ValidateAsync(null, [
            new PipelineStageWriteModel { WorkflowId = a.Id },
            new PipelineStageWriteModel
            {
                WorkflowId = b.Id,
                HandoffPins =
                [
                    new PipelineHandoffPin
                    {
                        From = new PipelineHandoffEndpoint { NodeId = "999", Slot = 0 },
                        To = new PipelineHandoffEndpoint { NodeId = "10", Slot = 0 }
                    }
                ]
            }
        ], CancellationToken.None);

        Assert.False(result.Ok);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public async Task InsertJob_WithPipelineIdAndStageOrder_MapsOnQuery()
    {
        var (a, b) = await CreateTwoWorkflowsAsync("job-pipe-a", "job-pipe-b");
        var pipe = await _commands.CreateAsync(
            TwoStageRequest("job-pipe", a.Id, b.Id),
            CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            cloudJobId: "cloud-pipe-stage-0",
            sourceAssetId: null,
            status: "queued",
            ingestMetaJson: null,
            promptJson: ApiPromptA,
            cancellationToken: CancellationToken.None,
            sourceWorkflowId: a.Id,
            pipelineId: pipe.Id,
            pipelineStageOrder: 0,
            pipelinePauseAfterEachStage: true);

        var job = await _jobQueries.GetByIdAsync(jobId, CancellationToken.None);
        Assert.Equal(pipe.Id, job.PipelineId);
        Assert.Equal(0, job.PipelineStageOrder);
        Assert.Equal(a.Id, job.SourceWorkflowId);
        Assert.True(job.PipelinePauseAfterEachStage);
    }

    [Fact]
    public async Task GetRunFromJob_ExcludesPriorRunStageJobs()
    {
        var (a, b) = await CreateTwoWorkflowsAsync("run-scope-a", "run-scope-b");
        var pipe = await _commands.CreateAsync(
            TwoStageRequest("run-scope-pipe", a.Id, b.Id),
            CancellationToken.None);

        // Prior completed run: stage 0 + stage 1.
        var old0 = await _jobCommands.InsertAsync(
            "cloud-old-0", null, "succeeded", null, ApiPromptA, CancellationToken.None,
            sourceWorkflowId: a.Id, pipelineId: pipe.Id, pipelineStageOrder: 0,
            pipelinePauseAfterEachStage: false);
        await Task.Delay(5);
        var old1 = await _jobCommands.InsertAsync(
            "cloud-old-1", null, "succeeded", null, ApiPromptB, CancellationToken.None,
            sourceWorkflowId: b.Id, pipelineId: pipe.Id, pipelineStageOrder: 1,
            pipelinePauseAfterEachStage: false);
        await Task.Delay(5);

        // New run: only stage 0 so far.
        var new0 = await _jobCommands.InsertAsync(
            "cloud-new-0", null, "running", null, ApiPromptA, CancellationToken.None,
            sourceWorkflowId: a.Id, pipelineId: pipe.Id, pipelineStageOrder: 0,
            pipelinePauseAfterEachStage: true);

        var current = await _jobQueries.GetByIdAsync(new0, CancellationToken.None);
        var run = await _queries.GetRunFromJobAsync(current, CancellationToken.None);

        Assert.Equal(PipelineRunStatuses.Running, run.Status);
        Assert.True(run.PauseAfterEachStage);
        Assert.Equal(0, run.CurrentStageOrder);
        Assert.Equal(new0, run.CurrentJob!.Id);

        var stage0 = Assert.Single(run.Stages, s => s.StageOrder == 0);
        Assert.Equal(new0, stage0.JobId);
        var stage1 = Assert.Single(run.Stages, s => s.StageOrder == 1);
        Assert.Null(stage1.JobId);

        // Sanity: old jobs still exist but are not part of this run view.
        Assert.NotEqual(old0, new0);
        Assert.NotEqual(old1, new0);
    }

    [Fact]
    public async Task GetRunFromJob_WhenNextStageExists_ClearsCanContinue()
    {
        var (a, b) = await CreateTwoWorkflowsAsync("next-gate-a", "next-gate-b");
        var pipe = await _commands.CreateAsync(
            TwoStageRequest("next-gate-pipe", a.Id, b.Id),
            CancellationToken.None);

        var stage0 = await _jobCommands.InsertAsync(
            "cloud-next-0", null, "succeeded", null, ApiPromptA, CancellationToken.None,
            sourceWorkflowId: a.Id, pipelineId: pipe.Id, pipelineStageOrder: 0,
            pipelinePauseAfterEachStage: true);
        await Task.Delay(5);
        var stage1 = await _jobCommands.InsertAsync(
            "cloud-next-1", null, "running", null, ApiPromptB, CancellationToken.None,
            sourceWorkflowId: b.Id, pipelineId: pipe.Id, pipelineStageOrder: 1,
            pipelinePauseAfterEachStage: true);

        var current = await _jobQueries.GetByIdAsync(stage0, CancellationToken.None);
        var run = await _queries.GetRunFromJobAsync(current, CancellationToken.None);

        Assert.False(run.CanContinue);
        Assert.Equal(PipelineRunStatuses.Running, run.Status);
        Assert.Equal(stage1, run.Stages.Single(s => s.StageOrder == 1).JobId);
    }

    [Fact]
    public async Task FindLatestForPipelineStage_HonorsCreatedAtMin()
    {
        var (a, b) = await CreateTwoWorkflowsAsync("idem-a", "idem-b");
        var pipe = await _commands.CreateAsync(
            TwoStageRequest("idem-pipe", a.Id, b.Id),
            CancellationToken.None);

        var old1 = await _jobCommands.InsertAsync(
            "cloud-idem-old-1", null, "succeeded", null, ApiPromptB, CancellationToken.None,
            sourceWorkflowId: b.Id, pipelineId: pipe.Id, pipelineStageOrder: 1);
        await Task.Delay(5);
        var new0 = await _jobCommands.InsertAsync(
            "cloud-idem-new-0", null, "succeeded", null, ApiPromptA, CancellationToken.None,
            sourceWorkflowId: a.Id, pipelineId: pipe.Id, pipelineStageOrder: 0);
        var new0Job = await _jobQueries.GetByIdAsync(new0, CancellationToken.None);

        var latestAny = await _jobQueries.FindLatestForPipelineStageAsync(
            pipe.Id, 1, CancellationToken.None);
        Assert.NotNull(latestAny);
        Assert.Equal(old1, latestAny!.Id);

        var latestInRun = await _jobQueries.FindLatestForPipelineStageAsync(
            pipe.Id, 1, CancellationToken.None, createdAtMin: new0Job.CreatedAt);
        Assert.Null(latestInRun);
    }

    [Fact]
    public async Task ProjectLink_AndListScopedByProjectId()
    {
        var project = await _projectCommands.CreateAsync(
            new ProjectCreateRequest { Name = "pipe-project" },
            CancellationToken.None);
        var (a, b) = await CreateTwoWorkflowsAsync("scope-a", "scope-b");
        var inProj = await _commands.CreateAsync(
            TwoStageRequest("in-project-pipe", a.Id, b.Id),
            CancellationToken.None);
        var outProj = await _commands.CreateAsync(
            TwoStageRequest("out-project-pipe", a.Id, b.Id),
            CancellationToken.None);

        await _projectCommands.LinkPipelineAsync(
            project.Id,
            new ProjectLinkPipelineRequest { PipelineId = inProj.Id },
            CancellationToken.None);

        var detail = await _projectQueries.GetByIdAsync(project.Id, CancellationToken.None);
        Assert.Equal(1, detail.PipelineCount);

        var scoped = await _queries.ListAsync(new PipelineListRequest
        {
            ProjectId = project.Id,
            PageSize = 50,
            PageNumber = 1
        }, CancellationToken.None);

        Assert.Contains(scoped.Items!, p => p.Id == inProj.Id);
        Assert.DoesNotContain(scoped.Items!, p => p.Id == outProj.Id);
    }

    [Fact]
    public async Task FinishedProject_BlocksPipelineLink()
    {
        var project = await _projectCommands.CreateAsync(
            new ProjectCreateRequest { Name = "finished-pipe-proj" },
            CancellationToken.None);
        var (a, b) = await CreateTwoWorkflowsAsync("fin-a", "fin-b");
        var pipe = await _commands.CreateAsync(
            TwoStageRequest("fin-pipe", a.Id, b.Id),
            CancellationToken.None);

        await _projectCommands.FinishAsync(project.Id, CancellationToken.None);
        var blocked = await Assert.ThrowsAsync<ServerException>(() =>
            _projectCommands.LinkPipelineAsync(
                project.Id,
                new ProjectLinkPipelineRequest { PipelineId = pipe.Id },
                CancellationToken.None));
        Assert.Equal(ErrorCode.ProjectFinished, blocked.Code);
    }

    [Fact]
    public async Task AutoAttachJobFromPipeline_OnlyUnfinishedProjects()
    {
        var active = await _projectCommands.CreateAsync(
            new ProjectCreateRequest { Name = "pipe-active" },
            CancellationToken.None);
        var finished = await _projectCommands.CreateAsync(
            new ProjectCreateRequest { Name = "pipe-finished" },
            CancellationToken.None);
        var (a, b) = await CreateTwoWorkflowsAsync("attach-a", "attach-b");
        var pipe = await _commands.CreateAsync(
            TwoStageRequest("attach-pipe", a.Id, b.Id),
            CancellationToken.None);

        await _projectCommands.LinkPipelineAsync(
            active.Id, new ProjectLinkPipelineRequest { PipelineId = pipe.Id }, CancellationToken.None);
        await _projectCommands.LinkPipelineAsync(
            finished.Id, new ProjectLinkPipelineRequest { PipelineId = pipe.Id }, CancellationToken.None);
        await _projectCommands.FinishAsync(finished.Id, CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            "cloud-pipe-attach-1",
            null,
            "queued",
            null,
            ApiPromptA,
            CancellationToken.None,
            sourceWorkflowId: a.Id,
            pipelineId: pipe.Id,
            pipelineStageOrder: 0);

        await _projectCommands.AutoAttachJobFromPipelineAsync(
            jobId, pipe.Id, CancellationToken.None);

        var activeJobs = await _jobQueries.ListRecentAsync(20, CancellationToken.None, active.Id);
        Assert.Contains(activeJobs, j => j.Id == jobId);

        var finishedJobs = await _jobQueries.ListRecentAsync(20, CancellationToken.None, finished.Id);
        Assert.DoesNotContain(finishedJobs, j => j.Id == jobId);
    }

    [Fact]
    public async Task DeletePipeline_DropsStages_KeepsJobs()
    {
        var (a, b) = await CreateTwoWorkflowsAsync("del-a", "del-b");
        var pipe = await _commands.CreateAsync(
            TwoStageRequest("delete-pipe", a.Id, b.Id),
            CancellationToken.None);

        var jobId = await _jobCommands.InsertAsync(
            "cloud-pipe-delete-1",
            null,
            "queued",
            null,
            ApiPromptA,
            CancellationToken.None,
            sourceWorkflowId: a.Id,
            pipelineId: pipe.Id,
            pipelineStageOrder: 0);

        await _commands.DeleteAsync(pipe.Id, CancellationToken.None);

        var missing = await Assert.ThrowsAsync<ServerException>(() =>
            _queries.GetByIdAsync(pipe.Id, CancellationToken.None));
        Assert.Equal(ErrorCode.PipelineNotFound, missing.Code);

        var stillJob = await _jobQueries.GetByIdAsync(jobId, CancellationToken.None);
        Assert.Null(stillJob.PipelineId);
        Assert.Equal("queued", stillJob.Status);
    }

    [Fact]
    public void Handoff_SerializeRoundTrip()
    {
        var pins = new List<PipelineHandoffPin>
        {
            new()
            {
                From = new PipelineHandoffEndpoint { NodeId = "9", Slot = 0 },
                To = new PipelineHandoffEndpoint { NodeId = "10", Slot = 0 }
            }
        };
        var json = PipelineHandoff.Serialize(pins);
        Assert.Contains("\"from\"", json);
        Assert.Contains("\"nodeId\"", json);
        var back = PipelineHandoff.Deserialize(json);
        Assert.Single(back);
        Assert.Equal("9", back[0].From.NodeId);
        Assert.Equal("10", back[0].To.NodeId);
    }

    [Fact]
    public void PipelineNames_ValidateLength()
    {
        var shortName = Assert.Throws<ServerException>(() => PipelineNames.Validate("abc"));
        Assert.Equal(ErrorCode.PipelineNameInvalid, shortName.Code);
        Assert.Equal("valid-pipe", PipelineNames.Validate("  valid-pipe  "));
    }

    private async Task<(WorkflowViewModel A, WorkflowViewModel B)> CreateTwoWorkflowsAsync(
        string nameA,
        string nameB)
    {
        var a = await _workflowCommands.CreateAsync(new WorkflowCreateRequest
        {
            Name = nameA,
            Prompt = JsonDocument.Parse(ApiPromptA).RootElement.Clone()
        }, CancellationToken.None);
        var b = await _workflowCommands.CreateAsync(new WorkflowCreateRequest
        {
            Name = nameB,
            Prompt = JsonDocument.Parse(ApiPromptB).RootElement.Clone()
        }, CancellationToken.None);
        return (a, b);
    }

    private static PipelineCreateRequest TwoStageRequest(
        string name,
        long workflowA,
        long workflowB)
    {
        return new PipelineCreateRequest
        {
            Name = name,
            Stages =
            [
                new PipelineStageWriteModel { WorkflowId = workflowA },
                new PipelineStageWriteModel
                {
                    WorkflowId = workflowB,
                    HandoffPins =
                    [
                        new PipelineHandoffPin
                        {
                            From = new PipelineHandoffEndpoint { NodeId = "9", Slot = 0 },
                            To = new PipelineHandoffEndpoint { NodeId = "10", Slot = 0 }
                        }
                    ]
                }
            ]
        };
    }
}
