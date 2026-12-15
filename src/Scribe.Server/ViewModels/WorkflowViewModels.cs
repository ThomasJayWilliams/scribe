using System.Text.Json;

namespace Scribe.Server
{
    public sealed class WorkflowViewModel
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public IReadOnlyList<TagViewModel> Tags { get; set; } = [];
        public bool HasPrompt { get; set; }
        public bool HasWorkflow { get; set; }
        public string? Prompt { get; set; }
        public string? Workflow { get; set; }
        public long CreatedAt { get; set; }
        public long UpdatedAt { get; set; }
    }

    public sealed class WorkflowShortViewModel
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public IReadOnlyList<TagViewModel> Tags { get; set; } = [];
        public bool HasPrompt { get; set; }
        public bool HasWorkflow { get; set; }
        public long CreatedAt { get; set; }
        public long UpdatedAt { get; set; }
    }

    public sealed class WorkflowCreateRequest
    {
        public string? Name { get; set; }
        /// <summary>Optional API-format prompt. Provide Prompt and/or Workflow.</summary>
        public JsonElement? Prompt { get; set; }
        /// <summary>Optional UI workflow. Provide Prompt and/or Workflow.</summary>
        public JsonElement? Workflow { get; set; }
        public string[]? Tags { get; set; }
    }

    public sealed class WorkflowUpdateRequest
    {
        public string? Name { get; set; }
        /// <summary>When omitted, Prompt is left unchanged.</summary>
        public JsonElement? Prompt { get; set; }
        /// <summary>When omitted, Workflow is left unchanged.</summary>
        public JsonElement? Workflow { get; set; }
        public string[]? Tags { get; set; }
    }

    public sealed class WorkflowSaveFromAssetRequest
    {
        public string? Name { get; set; }
    }

    public sealed class WorkflowListRequest
    {
        public string? Search { get; set; }
        public long? TagId { get; set; }
        public long? ProjectId { get; set; }
        public int PageSize { get; set; } = 50;
        public int PageNumber { get; set; } = 1;
    }

    /// <summary>
    /// API-format Prompt for Run / Compare from a library workflow.
    /// </summary>
    public sealed record WorkflowPromptViewModel
    {
        public long WorkflowId { get; init; }
        public JsonElement Prompt { get; init; }
    }

    public sealed class WorkflowBatchAddRequest
    {
        public List<IFormFile> Files { get; set; } = [];
        public string[]? Tags { get; set; }
    }

    public sealed class WorkflowBatchUploadResult
    {
        public IReadOnlyList<WorkflowShortViewModel> Items { get; init; } = [];
        public IReadOnlyList<WorkflowBatchItemError> Errors { get; init; } = [];
    }

    public sealed class WorkflowBatchItemError
    {
        public string FileName { get; init; } = string.Empty;
        public ErrorCode Code { get; init; }
        public string Message { get; init; } = string.Empty;
    }
}
