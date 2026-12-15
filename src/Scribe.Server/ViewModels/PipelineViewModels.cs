using System.Text.Json;
using System.Text.Json.Serialization;

namespace Scribe.Server
{
    public sealed class PipelineViewModel
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public long CreatedAt { get; set; }
        public long UpdatedAt { get; set; }
        public IReadOnlyList<PipelineStageViewModel> Stages { get; set; } = [];
    }

    public sealed class PipelineShortViewModel
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public long CreatedAt { get; set; }
        public long UpdatedAt { get; set; }
        public int StageCount { get; set; }
        /// <summary>Ordered workflow names for each stage (list-row subtitle).</summary>
        public IReadOnlyList<string> StageWorkflowNames { get; set; } = [];
    }

    public sealed class PipelineStageViewModel
    {
        public int StageOrder { get; set; }
        public long WorkflowId { get; set; }
        public string? WorkflowName { get; set; }
        public bool WorkflowHasPrompt { get; set; }

        /// <summary>
        /// Pins from the previous stage into this stage (empty for stage 0).
        /// Stored as HandoffJson on PipelineStages — not a junction table (Jerry 2026-12-06).
        /// </summary>
        public IReadOnlyList<PipelineHandoffPin> HandoffPins { get; set; } = [];
    }

    /// <summary>
    /// Manual output→input pin between consecutive stages.
    /// Wire shape: <c>{ from: { nodeId, slot }, to: { nodeId, slot } }</c>.
    /// Persisted as JSON array in <c>PipelineStages.HandoffJson</c> (no handoff junction table
    /// unless Jerry asks for one).
    /// </summary>
    public sealed class PipelineHandoffPin
    {
        [JsonPropertyName("from")]
        public PipelineHandoffEndpoint From { get; set; } = new();

        [JsonPropertyName("to")]
        public PipelineHandoffEndpoint To { get; set; } = new();
    }

    /// <summary>One end of a handoff pin (Prompt node id + slot index).</summary>
    public sealed class PipelineHandoffEndpoint
    {
        [JsonPropertyName("nodeId")]
        public string NodeId { get; set; } = string.Empty;

        /// <summary>
        /// Output slot on <c>from</c>, or input slot/index on <c>to</c>.
        /// For common LoadImage-style receivers, slot 0 maps to the primary filename widget
        /// (resolved at apply time from the Prompt node inputs).
        /// </summary>
        [JsonPropertyName("slot")]
        public int Slot { get; set; }
    }

    public sealed class PipelineStageWriteModel
    {
        public long WorkflowId { get; set; }

        /// <summary>
        /// Handoff pins into this stage from the previous one. Serialized to HandoffJson.
        /// </summary>
        public List<PipelineHandoffPin>? HandoffPins { get; set; }
    }

    public sealed class PipelineCreateRequest
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
        public List<PipelineStageWriteModel>? Stages { get; set; }
    }

    public sealed class PipelineUpdateRequest
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
        public List<PipelineStageWriteModel>? Stages { get; set; }
    }

    public sealed class PipelineListRequest
    {
        public string? Search { get; set; }
        public long? ProjectId { get; set; }
        public int PageSize { get; set; } = 50;
        public int PageNumber { get; set; } = 1;
    }

    public sealed class PipelineValidateResult
    {
        public bool Ok { get; set; }
        public IReadOnlyList<string> Errors { get; set; } = [];
    }

    /// <summary>
    /// Progress for a sequential pipeline chain keyed by the latest stage job
    /// (confirmed schema: no PipelineRuns table — use job PipelineId + StageOrder).
    /// PauseAfterEachStage comes from the run/start (stored on the stage job).
    /// </summary>
    public sealed class PipelineRunViewModel
    {
        public long PipelineId { get; set; }
        public string? PipelineName { get; set; }
        /// <summary>Per-run flag from start; not a Pipeline column.</summary>
        public bool PauseAfterEachStage { get; set; }
        public int StageCount { get; set; }
        public int CurrentStageOrder { get; set; }
        /// <summary>See <see cref="PipelineRunStatuses"/>.</summary>
        public string Status { get; set; } = PipelineRunStatuses.Running;
        public ComfyCloudJobViewModel? CurrentJob { get; set; }
        public IReadOnlyList<PipelineRunStageStatus> Stages { get; set; } = [];
        /// <summary>True when another stage remains after the current succeeded job.</summary>
        public bool CanContinue { get; set; }
    }

    public sealed class PipelineRunStageStatus
    {
        public int StageOrder { get; set; }
        public long WorkflowId { get; set; }
        public string? WorkflowName { get; set; }
        public string Status { get; set; } = "queued";
        public long? JobId { get; set; }
    }

    public sealed class PipelineStartRunRequest
    {
        /// <summary>
        /// Per-run: after each stage job finishes, wait for Continue (wizard Run option).
        /// Not stored on the Pipeline entity.
        /// </summary>
        [JsonRequired]
        public bool PauseAfterEachStage { get; set; }

        /// <summary>
        /// Optional bindings for stage 0 (library assets → first workflow inputs).
        /// </summary>
        public List<ComfyCloudJobInputBinding>? Inputs { get; set; }

        public string[]? Tags { get; set; }
        public bool? IsNsfw { get; set; }
        public string? Comment { get; set; }
        public long? ProjectId { get; set; }

        /// <summary>
        /// Optional edited Prompt for stage 0. When omitted, uses the workflow Prompt.
        /// </summary>
        public JsonElement? Workflow { get; set; }
    }

    public sealed class PipelineContinueRunRequest
    {
        /// <summary>
        /// Local job id of the completed stage to continue from (chain key).
        /// </summary>
        [JsonRequired]
        public long AfterJobId { get; set; }

        /// <summary>
        /// Optional explicit Comfy output id from that stage. Defaults to first output.
        /// </summary>
        public string? OutputId { get; set; }

        /// <summary>
        /// Optional edited Prompt for the next stage (from the Run wizard).
        /// When omitted, uses that stage's workflow Prompt. Handoff pins apply after.
        /// </summary>
        public JsonElement? Workflow { get; set; }

        /// <summary>
        /// Optional library asset bindings for the next stage (applied before handoff pins).
        /// </summary>
        public List<ComfyCloudJobInputBinding>? Inputs { get; set; }

        public string[]? Tags { get; set; }
        public bool? IsNsfw { get; set; }
        public string? Comment { get; set; }
        public long? ProjectId { get; set; }
    }

    public sealed class PipelineCancelRunRequest
    {
        /// <summary>
        /// Local job id of the active (or last) stage — cancels that Cloud job and stops the chain.
        /// </summary>
        [JsonRequired]
        public long JobId { get; set; }
    }
}
