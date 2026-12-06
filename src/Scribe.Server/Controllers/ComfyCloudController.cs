using Microsoft.AspNetCore.Mvc;

namespace Scribe.Server
{
    [ApiController]
    [Route("api")]
    public sealed class ComfyCloudController : ControllerBase
    {
        private readonly ComfyCloudService _service;

        public ComfyCloudController(ComfyCloudService service)
        {
            _service = service;
        }

        /// <summary>
        /// Masked Comfy API key status + effective base URL. Never returns the full key.
        /// </summary>
        [HttpGet("settings/comfy-cloud")]
        [ProducesResponseType(typeof(ComfyCloudSettingsStatus), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetSettingsAsync(CancellationToken cancellationToken)
        {
            return Ok(await _service.GetSettingsStatusAsync(cancellationToken));
        }

        /// <summary>
        /// Store a Comfy API key and/or base URL server-side (never written to localStorage / SPA).
        /// Empty <c>baseUrl</c> resets to Cloud default. Local <c>comfy-api-proxy</c> may omit the key.
        /// </summary>
        [HttpPut("settings/comfy-cloud")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ComfyCloudSettingsStatus), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetSettingsAsync(
            [FromBody] ComfyCloudApiKeyRequest request,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.SetSettingsAsync(request, cancellationToken));
        }

        /// <summary>
        /// Clear the stored Comfy API key (base URL is kept).
        /// </summary>
        [HttpDelete("settings/comfy-cloud")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> ClearApiKeyAsync(CancellationToken cancellationToken)
        {
            await _service.ClearApiKeyAsync(cancellationToken);
            return NoContent();
        }

        /// <summary>
        /// Connection probe against the configured base
        /// (Cloud: <c>GET /api/user</c>; local proxy: <c>GET /api/v2/health</c>).
        /// On Cloud success, includes credits remaining when billing balance is readable.
        /// </summary>
        [HttpPost("settings/comfy-cloud/test")]
        [ProducesResponseType(typeof(ComfyCloudConnectionTestResult), StatusCodes.Status200OK)]
        public async Task<IActionResult> TestConnectionAsync(CancellationToken cancellationToken)
        {
            return Ok(await _service.TestConnectionAsync(cancellationToken));
        }

        /// <summary>
        /// Current Comfy Cloud credits balance (<c>GET /api/billing/balance</c> proxy).
        /// Local proxy returns <c>available: false</c>.
        /// </summary>
        [HttpGet("settings/comfy-cloud/credits")]
        [ProducesResponseType(typeof(ComfyCloudCreditsBalance), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetCreditsAsync(CancellationToken cancellationToken)
        {
            return Ok(await _service.GetCreditsBalanceAsync(cancellationToken));
        }

        /// <summary>
        /// API-format Prompt graph for the Cloud Runner wizard (all nodes).
        /// </summary>
        [HttpGet("assets/{id:long}/prompt")]
        [ProducesResponseType(typeof(ComfyCloudPromptViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetPromptAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Asset id is invalid."));
            }

            return Ok(await _service.GetPromptAsync(id, cancellationToken));
        }

        /// <summary>
        /// Upload one library asset into Comfy Media Assets → Imported
        /// (<c>POST /api/assets</c> with create-time <c>tags=["input"]</c>;
        /// dedupe via from-hash / delete+reupload — never <c>POST …/tags</c> with
        /// reserved <c>input</c>). Not the v2 job-asset path. Optional <c>fileName</c>
        /// and <c>stripMetadata</c> (default true — ExifTool strip before upload).
        /// </summary>
        [HttpPost("assets/{id:long}/cloud-assets")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ComfyCloudUploadedAssetViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> UploadAssetToComfyAsync(
            [FromRoute] long id,
            [FromBody] ComfyCloudUploadAssetRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Asset id is invalid."));
            }

            return Ok(await _service.UploadLibraryAssetAsync(id, request, cancellationToken));
        }

        /// <summary>
        /// Submit an API-format Prompt to Comfy Cloud <c>POST /api/v2/jobs</c>.
        /// Body may include an edited workflow, optional <c>inputs</c> (Scribe asset →
        /// Comfy <c>core/ASSET</c> loader bindings), plus optional ingest tags/NSFW/comment.
        /// Scribe proxies with the stored key; the browser never talks to Cloud with the key.
        /// </summary>
        [HttpPost("assets/{id:long}/cloud-jobs")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ComfyCloudJobViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> StartJobAsync(
            [FromRoute] long id,
            [FromBody] ComfyCloudStartJobRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Asset id is invalid."));
            }

            return Ok(await _service.StartRunAsync(id, request, cancellationToken));
        }

        /// <summary>
        /// Recent Scribe-started Cloud jobs (local ComfyCloudJobs history).
        /// </summary>
        [HttpGet("cloud-jobs")]
        [ProducesResponseType(typeof(IReadOnlyList<ComfyCloudJobViewModel>), StatusCodes.Status200OK)]
        public async Task<IActionResult> ListJobsAsync(
            [FromQuery] int? limit,
            [FromQuery] long? projectId,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.ListRecentJobsAsync(limit, cancellationToken, projectId));
        }

        /// <summary>
        /// Latest stored Cloud job linked to a library asset (source or ingested output).
        /// </summary>
        [HttpGet("assets/{id:long}/cloud-job")]
        [ProducesResponseType(typeof(ComfyCloudJobViewModel), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetLinkedJobForAssetAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Asset id is invalid."));
            }

            var job = await _service.FindJobForAssetAsync(id, cancellationToken);
            if (job is null)
            {
                return NotFound(new JsonError(
                    ErrorCode.ComfyCloudJobNotFound,
                    "No Cloud job is linked to this asset."));
            }

            return Ok(job);
        }

        /// <summary>
        /// Poll a Scribe-tracked Cloud job: refresh from Cloud. On success, returns outputs for Preview
        /// (does not auto-ingest into the library).
        /// </summary>
        [HttpGet("cloud-jobs/{id:long}")]
        [ProducesResponseType(typeof(ComfyCloudJobViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetJobAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Job id is invalid."));
            }

            return Ok(await _service.RefreshJobAsync(id, cancellationToken));
        }

        /// <summary>
        /// Cancel a Scribe-tracked Cloud job via Comfy <c>POST /api/v2/jobs/{id}/cancel</c>.
        /// </summary>
        [HttpPost("cloud-jobs/{id:long}/cancel")]
        [ProducesResponseType(typeof(ComfyCloudJobViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> CancelJobAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Job id is invalid."));
            }

            return Ok(await _service.CancelJobAsync(id, cancellationToken));
        }

        /// <summary>
        /// Stored API-format Prompt for a Scribe Cloud job (Rerun / Runner seed).
        /// </summary>
        [HttpGet("cloud-jobs/{id:long}/prompt")]
        [ProducesResponseType(typeof(ComfyCloudPromptViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetJobPromptAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Job id is invalid."));
            }

            return Ok(await _service.GetJobPromptAsync(id, cancellationToken));
        }

        /// <summary>
        /// Record library asset id(s) saved from this job's Preview (Jobs sheet View mark).
        /// </summary>
        [HttpPost("cloud-jobs/{id:long}/ingested")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ComfyCloudJobViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> MarkIngestedAsync(
            [FromRoute] long id,
            [FromBody] ComfyCloudJobIngestedRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Job id is invalid."));
            }

            return Ok(await _service.MarkJobIngestedAsync(id, request, cancellationToken));
        }

        /// <summary>
        /// Proxy-download one Cloud job output for Preview / Save / Publish (API key stays server-side).
        /// </summary>
        [HttpGet("cloud-jobs/{id:long}/outputs/{outputId}/content")]
        [Produces("application/octet-stream", "image/jpeg", "image/png", "image/webp", "image/gif", "video/mp4", "video/webm")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetOutputContentAsync(
            [FromRoute] long id,
            [FromRoute] string outputId,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Job id is invalid."));
            }

            var (bytes, contentType, fileName) = await _service.GetOutputContentAsync(
                id, outputId, cancellationToken);

            Response.Headers.CacheControl = "private, no-store";
            return File(bytes, contentType, fileName);
        }
    }
}
