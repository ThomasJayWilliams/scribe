using System.Text.Json;

namespace Scribe.Server
{
    public sealed record ComfyCloudSettingsStatus
    {
        public bool Configured { get; init; }
        public string? MaskedKey { get; init; }
        /// <summary>Effective Comfy API base URL (Cloud default or Settings override).</summary>
        public string BaseUrl { get; init; } = ComfyCloudOptions.DefaultBaseUrl;
        /// <summary>True when Settings stores a custom base URL (not the Cloud default).</summary>
        public bool CustomBaseUrl { get; init; }
    }

    public sealed record ComfyCloudApiKeyRequest
    {
        public string? ApiKey { get; init; }
        /// <summary>
        /// Optional Comfy API base URL. Omit to leave unchanged; empty string resets to Cloud default.
        /// </summary>
        public string? BaseUrl { get; init; }
    }

    public sealed record ComfyCloudConnectionTestResult
    {
        public bool Ok { get; init; }
        public string? Message { get; init; }
        public string? BaseUrl { get; init; }
        /// <summary>Cloud credits remaining when the balance endpoint answered.</summary>
        public double? CreditsRemaining { get; init; }
    }

    /// <summary>
    /// Comfy Cloud credit balance (Cloud only; local proxy has no credits).
    /// </summary>
    public sealed record ComfyCloudCreditsBalance
    {
        public bool Available { get; init; }
        public double? CreditsRemaining { get; init; }
        public double? PrepaidCredits { get; init; }
        public double? SubscriptionCredits { get; init; }
        public string? Currency { get; init; }
        public string? Message { get; init; }
        public string? BaseUrl { get; init; }
    }

    /// <summary>
    /// API-format Prompt graph for the Cloud Runner wizard (all nodes).
    /// </summary>
    public sealed record ComfyCloudPromptViewModel
    {
        public long AssetId { get; init; }
        public JsonElement Prompt { get; init; }
    }

    /// <summary>
    /// Bind a Scribe library asset into a Prompt loader widget (e.g. LoadImage.image)
    /// as Comfy <c>core/ASSET</c> before job submit.
    /// </summary>
    public sealed class ComfyCloudJobInputBinding
    {
        /// <summary>API-format node id (object key in the Prompt graph).</summary>
        public string NodeId { get; set; } = string.Empty;

        /// <summary>Filename widget input name (e.g. <c>image</c>, <c>file</c>).</summary>
        public string Input { get; set; } = string.Empty;

        /// <summary>Scribe library asset id — bytes are uploaded to Comfy v2 assets.</summary>
        public long AssetId { get; set; }
    }

    /// <summary>
    /// Start a Cloud job with an optional edited Prompt and optional ingest metadata.
    /// </summary>
    public sealed class ComfyCloudStartJobRequest
    {
        /// <summary>
        /// Edited API-format Prompt. When omitted/undefined, Scribe reads Prompt from the source asset.
        /// </summary>
        public JsonElement Workflow { get; set; }

        /// <summary>
        /// Optional Scribe→Comfy input bindings. Server uploads each asset and replaces
        /// the named filename widget with <c>core/ASSET</c> before <c>POST /api/v2/jobs</c>.
        /// Omit / leave empty to keep existing Prompt widget values.
        /// </summary>
        public List<ComfyCloudJobInputBinding>? Inputs { get; set; }

        public string[]? Tags { get; set; }
        public bool IsNsfw { get; set; }
        public string? Comment { get; set; }
    }

    public sealed record ComfyCloudIngestMeta
    {
        public string[] Tags { get; init; } = [];
        public bool IsNsfw { get; init; }
        public string? Comment { get; init; }
    }

    public sealed record ComfyCloudOutputViewModel
    {
        public string Id { get; init; } = string.Empty;
        public string? Name { get; init; }
        public string? Type { get; init; }
        public string? ContentType { get; init; }
        public long? SizeBytes { get; init; }
        public string? Url { get; init; }
        /// <summary>
        /// Library asset id when this Cloud output was saved (from <c>IngestedOutputs</c>).
        /// Not persisted inside OutputsJson — attached when reading the job.
        /// </summary>
        public long? SavedAssetId { get; init; }
    }

    /// <summary>
    /// One Cloud job output saved into the library.
    /// </summary>
    public sealed record ComfyCloudIngestedOutput
    {
        public string OutputId { get; init; } = string.Empty;
        public long AssetId { get; init; }
    }

    public sealed class ComfyCloudJobIngestedRequest
    {
        /// <summary>Cloud output id that was saved.</summary>
        public string? OutputId { get; set; }

        /// <summary>Library asset id created (or duplicate-matched) for that output.</summary>
        public long AssetId { get; set; }
    }

    /// <summary>
    /// Upload one Scribe library asset into Comfy Media Assets (Imported).
    /// </summary>
    public sealed class ComfyCloudUploadAssetRequest
    {
        /// <summary>
        /// Optional Comfy display name. When omitted, uses the library asset name.
        /// </summary>
        public string? FileName { get; set; }

        /// <summary>
        /// When true (default), strip ExifTool metadata (Prompt/Workflow and other
        /// embedded tags) before the Comfy multipart upload — same spirit as Publish.
        /// When false, upload original library bytes unchanged.
        /// Null / omitted is treated as true.
        /// </summary>
        public bool? StripMetadata { get; set; }
    }

    /// <summary>
    /// Result of uploading a Scribe asset into Comfy Media Assets (Imported / <c>input</c>).
    /// </summary>
    public sealed record ComfyCloudUploadedAssetViewModel
    {
        public long AssetId { get; init; }
        public string ComfyAssetId { get; init; } = string.Empty;
        public string? Hash { get; init; }
        public string FilePath { get; init; } = string.Empty;
        public string? ContentType { get; init; }
        public long? SizeBytes { get; init; }
        /// <summary>
        /// False when Comfy hash-deduped to an existing asset (multipart tags ignored).
        /// Scribe then ensures Imported via create-time paths only (<c>from-hash</c>,
        /// then delete+reupload). Cloud forbids adding reserved category <c>input</c>
        /// via <c>POST …/tags</c>.
        /// </summary>
        public bool? CreatedNew { get; init; }
        /// <summary>Tags from Comfy (must include <c>input</c> for Imported).</summary>
        public IReadOnlyList<string> Tags { get; init; } = [];
    }

    public sealed record ComfyCloudJobViewModel
    {
        public long Id { get; init; }
        public string CloudJobId { get; init; } = string.Empty;
        /// <summary>
        /// Library source asset id. Null when the source was deleted or the job has no source.
        /// </summary>
        public long? SourceAssetId { get; init; }
        /// <summary>
        /// Library source workflow id when the job was started from Workflows (Compare ON).
        /// </summary>
        public long? SourceWorkflowId { get; init; }
        /// <summary>Source workflow name when still in the library.</summary>
        public string? SourceWorkflowName { get; init; }
        public string Status { get; init; } = string.Empty;
        /// <summary>Overall Cloud progress fraction 0–1 (<c>progress.value</c>).</summary>
        public double? Progress { get; init; }
        public string? ProgressMessage { get; init; }
        /// <summary>Current-node sampler step (<c>progress.step</c>); live refresh only.</summary>
        public int? ProgressStep { get; init; }
        /// <summary>Current-node sampler steps (<c>progress.steps</c>); live refresh only.</summary>
        public int? ProgressSteps { get; init; }
        /// <summary>Nodes completed (<c>progress.nodes_done</c>); live refresh only.</summary>
        public int? ProgressNodesDone { get; init; }
        /// <summary>Nodes total (<c>progress.nodes_total</c>); live refresh only.</summary>
        public int? ProgressNodesTotal { get; init; }
        /// <summary>Current node id (<c>progress.current_node</c>); live refresh only.</summary>
        public string? ProgressCurrentNode { get; init; }
        /// <summary>Current node class (<c>progress.current_node_class</c>); live refresh only.</summary>
        public string? ProgressCurrentNodeClass { get; init; }
        public string? ErrorMessage { get; init; }
        public long CreatedAt { get; init; }
        public long UpdatedAt { get; init; }
        /// <summary>
        /// Outputs saved to the library, keyed by Cloud output id.
        /// </summary>
        public IReadOnlyList<ComfyCloudIngestedOutput>? IngestedOutputs { get; init; }
        public IReadOnlyList<ComfyCloudOutputViewModel>? Outputs { get; init; }
        /// <summary>Wizard ingest tags/NSFW/comment captured at submit (for Preview Save).</summary>
        public ComfyCloudIngestMeta? IngestMeta { get; init; }
        /// <summary>True when a submitted Prompt was stored for Rerun.</summary>
        public bool HasPrompt { get; init; }
        /// <summary>Source asset file name when still in the library.</summary>
        public string? SourceFileName { get; init; }
        /// <summary>Source asset Seaweed key when still in the library.</summary>
        public string? SourceAssetStorageKey { get; init; }
        /// <summary>Source asset thumbnail Seaweed key when still in the library.</summary>
        public string? SourceThumbnailStorageKey { get; init; }
        /// <summary>Source asset MIME when still in the library.</summary>
        public string? SourceMimeType { get; init; }
        /// <summary>Source asset file type (<c>image</c>/<c>video</c>) when still in the library.</summary>
        public string? SourceFileType { get; init; }
        /// <summary>True when the source library asset is marked NSFW (for Jobs blur).</summary>
        public bool SourceIsNsfw { get; init; }
        /// <summary>
        /// Credits charged for this Cloud job when billing events expose them.
        /// Null is normal for Cloud GPU / v2 workflow runs: those events carry
        /// <c>gpu_seconds</c> only, not a per-job credit amount. Populated when
        /// Partner/API-node (or similar) events include <c>credits_used</c> or
        /// <c>charge_micro_usd</c>. May stay null briefly while billing events lag.
        /// </summary>
        public double? CreditsUsed { get; init; }
    }
}
