using System.Text;
using Microsoft.AspNetCore.Mvc;

namespace Scribe.Server
{
    [ApiController]
    [Route("api")]
    public sealed class WorkflowsController : ControllerBase
    {
        private readonly WorkflowCommands _commands;
        private readonly WorkflowQueries _queries;
        // Lazy: Create/list must not construct ComfyCloudService → ExifTool up-front.
        private readonly Lazy<ComfyCloudService> _comfyCloud;

        public WorkflowsController(
            WorkflowCommands commands,
            WorkflowQueries queries,
            Lazy<ComfyCloudService> comfyCloud)
        {
            _commands = commands;
            _queries = queries;
            _comfyCloud = comfyCloud;
        }

        [HttpGet("workflows")]
        [ProducesResponseType(typeof(PagedResponse<WorkflowShortViewModel>), StatusCodes.Status200OK)]
        public async Task<IActionResult> ListAsync(
            [FromQuery] string? search,
            [FromQuery] long? tagId,
            [FromQuery] int? pageSize,
            [FromQuery] int? pageNumber,
            CancellationToken cancellationToken)
        {
            var request = new WorkflowListRequest
            {
                Search = search,
                TagId = tagId,
                PageSize = pageSize is > 0 ? pageSize.Value : 50,
                PageNumber = pageNumber is > 0 ? pageNumber.Value : 1
            };

            return Ok(await _queries.ListAsync(request, cancellationToken));
        }

        [HttpGet("workflows/{id:long}")]
        [ProducesResponseType(typeof(WorkflowViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetByIdAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            return Ok(await _queries.GetByIdAsync(id, cancellationToken));
        }

        [HttpPost("workflows")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(WorkflowViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateAsync(
            [FromBody] WorkflowCreateRequest request,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.CreateAsync(request, cancellationToken));
        }

        [HttpPost("workflows/batch")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(GeneralConstants.MaxUploadBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = GeneralConstants.MaxUploadBytes)]
        [ProducesResponseType(typeof(WorkflowBatchUploadResult), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateBatchAsync(
            [FromForm] WorkflowBatchAddRequest request,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.CreateBatchAsync(request, cancellationToken));
        }

        [HttpPut("workflows/{id:long}")]
        [Consumes("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> UpdateAsync(
            [FromRoute] long id,
            [FromBody] WorkflowUpdateRequest request,
            CancellationToken cancellationToken)
        {
            await _commands.UpdateAsync(id, request, cancellationToken);
            return Ok();
        }

        [HttpDelete("workflows/{id:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> DeleteAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            await _commands.DeleteAsync(id, cancellationToken);
            return NoContent();
        }

        [HttpDelete("workflows")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> DeleteBatchAsync(
            [FromQuery] long[] ids,
            CancellationToken cancellationToken)
        {
            await _commands.DeleteBatchAsync(ids, cancellationToken);
            return NoContent();
        }

        [HttpGet("workflows/{id:long}/prompt")]
        [ProducesResponseType(typeof(WorkflowPromptViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetPromptAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            return Ok(await _comfyCloud.Value.GetWorkflowPromptAsync(id, cancellationToken));
        }

        [HttpGet("workflows/{id:long}/export")]
        [Produces("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> ExportAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            var (json, fileName) = await _queries.ExportScribeEnvelopeAsync(id, cancellationToken);
            Response.Headers.CacheControl = "private, no-store";
            var bytes = Encoding.UTF8.GetBytes(json);
            return File(bytes, "application/json; charset=utf-8", fileName);
        }

        [HttpPost("workflows/{id:long}/cloud-jobs")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ComfyCloudJobViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> StartCloudJobAsync(
            [FromRoute] long id,
            [FromBody] ComfyCloudStartJobRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Workflow id is invalid."));
            }

            return Ok(await _comfyCloud.Value.StartRunFromWorkflowAsync(id, request, cancellationToken));
        }

        /// <summary>
        /// Save Prompt (+ optional Workflow) from a library asset into Workflows.
        /// Fire-and-forget: copies JSON only (no SourceAssetId / runtime backlink).
        /// </summary>
        [HttpPost("assets/{id:long}/workflows")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(WorkflowViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> SaveFromAssetAsync(
            [FromRoute] long id,
            [FromBody] WorkflowSaveFromAssetRequest? request,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.SaveFromAssetAsync(id, request, cancellationToken));
        }

        /// <summary>
        /// Latest workflow that still has a legacy SourceAssetId for this asset, or 404.
        /// New save-from-asset rows do not set SourceAssetId (fire-and-forget).
        /// </summary>
        [HttpGet("assets/{id:long}/workflows")]
        [ProducesResponseType(typeof(WorkflowShortViewModel), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetLatestForAssetAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Asset id is invalid."));
            }

            var latest = await _queries.FindLatestBySourceAssetIdAsync(id, cancellationToken);
            if (latest is null)
            {
                return NotFound();
            }

            return Ok(latest);
        }
    }
}
