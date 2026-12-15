using System.Text.Json.Serialization;

namespace Scribe.Server
{
    public sealed class ProjectViewModel
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsFinished { get; set; }
        public long CreatedAt { get; set; }
        public long UpdatedAt { get; set; }
        public int AssetCount { get; set; }
        public int SourceAssetCount { get; set; }
        public int OutputAssetCount { get; set; }
        public int WorkflowCount { get; set; }
        public int PipelineCount { get; set; }
        public int JobCount { get; set; }
    }

    public sealed class ProjectShortViewModel
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsFinished { get; set; }
        public long CreatedAt { get; set; }
        public long UpdatedAt { get; set; }
        public int AssetCount { get; set; }
        public int SourceAssetCount { get; set; }
        public int OutputAssetCount { get; set; }
        public int WorkflowCount { get; set; }
        public int PipelineCount { get; set; }
        public int JobCount { get; set; }
    }

    public sealed class ProjectCreateRequest
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
    }

    public sealed class ProjectUpdateRequest
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
    }

    public sealed class ProjectDeleteRequest
    {
        public bool? DeleteSourceAssets { get; set; }
        public bool? DeleteOutputAssets { get; set; }
        public bool? DeleteWorkflows { get; set; }
        public bool? DeletePipelines { get; set; }
    }

    public sealed class ProjectLinkPipelineRequest
    {
        [JsonRequired]
        public long PipelineId { get; set; }
    }

    public sealed class ProjectListRequest
    {
        public string? Search { get; set; }
        public bool? Finished { get; set; }
        public int PageSize { get; set; } = 50;
        public int PageNumber { get; set; } = 1;
    }

    public sealed class ProjectLinkAssetRequest
    {
        [JsonRequired]
        public long AssetId { get; set; }
        public string? Role { get; set; }
    }

    /// <summary>
    /// Link many assets to a project in one request (Project Mode auto-link after multi-Add).
    /// </summary>
    public sealed class ProjectLinkAssetsBatchRequest
    {
        public long[]? AssetIds { get; set; }
        public string? Role { get; set; }
    }

    public sealed class ProjectLinkWorkflowRequest
    {
        [JsonRequired]
        public long WorkflowId { get; set; }
    }
}
