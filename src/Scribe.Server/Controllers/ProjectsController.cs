using Microsoft.AspNetCore.Mvc;

namespace Scribe.Server
{
    [ApiController]
    [Route("api")]
    public sealed class ProjectsController : ControllerBase
    {
        private readonly ProjectCommands _commands;
        private readonly ProjectQueries _queries;

        public ProjectsController(ProjectCommands commands, ProjectQueries queries)
        {
            _commands = commands;
            _queries = queries;
        }

        [HttpGet("projects")]
        [ProducesResponseType(typeof(PagedResponse<ProjectShortViewModel>), StatusCodes.Status200OK)]
        public async Task<IActionResult> ListAsync(
            [FromQuery] string? search,
            [FromQuery] bool? finished,
            [FromQuery] int? pageSize,
            [FromQuery] int? pageNumber,
            CancellationToken cancellationToken)
        {
            var request = new ProjectListRequest
            {
                Search = search,
                Finished = finished,
                PageSize = pageSize is > 0 ? pageSize.Value : 50,
                PageNumber = pageNumber is > 0 ? pageNumber.Value : 1
            };
            return Ok(await _queries.ListAsync(request, cancellationToken));
        }

        [HttpGet("projects/{id:long}")]
        [ProducesResponseType(typeof(ProjectViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetByIdAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            return Ok(await _queries.GetByIdAsync(id, cancellationToken));
        }

        [HttpPost("projects")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ProjectViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateAsync(
            [FromBody] ProjectCreateRequest request,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.CreateAsync(request, cancellationToken));
        }

        [HttpPut("projects/{id:long}")]
        [Consumes("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> UpdateAsync(
            [FromRoute] long id,
            [FromBody] ProjectUpdateRequest request,
            CancellationToken cancellationToken)
        {
            await _commands.UpdateAsync(id, request, cancellationToken);
            return Ok();
        }

        [HttpPost("projects/{id:long}/finish")]
        [ProducesResponseType(typeof(ProjectViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> FinishAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.FinishAsync(id, cancellationToken));
        }

        [HttpPost("projects/{id:long}/unfreeze")]
        [ProducesResponseType(typeof(ProjectViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> UnfreezeAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.UnfreezeAsync(id, cancellationToken));
        }

        [HttpDelete("projects/{id:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> DeleteAsync(
            [FromRoute] long id,
            [FromBody] ProjectDeleteRequest? request,
            CancellationToken cancellationToken)
        {
            await _commands.DeleteAsync(id, request, cancellationToken);
            return NoContent();
        }

        [HttpPost("projects/{id:long}/assets")]
        [Consumes("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> LinkAssetAsync(
            [FromRoute] long id,
            [FromBody] ProjectLinkAssetRequest request,
            CancellationToken cancellationToken)
        {
            await _commands.LinkAssetAsync(id, request, cancellationToken);
            return Ok();
        }

        [HttpPost("projects/{id:long}/assets/batch")]
        [Consumes("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> LinkAssetsBatchAsync(
            [FromRoute] long id,
            [FromBody] ProjectLinkAssetsBatchRequest request,
            CancellationToken cancellationToken)
        {
            await _commands.LinkAssetsBatchAsync(id, request, cancellationToken);
            return Ok();
        }

        [HttpDelete("projects/{id:long}/assets/{assetId:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> UnlinkAssetAsync(
            [FromRoute] long id,
            [FromRoute] long assetId,
            [FromQuery] string? role,
            CancellationToken cancellationToken)
        {
            await _commands.UnlinkAssetAsync(id, assetId, role, cancellationToken);
            return NoContent();
        }

        [HttpPost("projects/{id:long}/workflows")]
        [Consumes("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> LinkWorkflowAsync(
            [FromRoute] long id,
            [FromBody] ProjectLinkWorkflowRequest request,
            CancellationToken cancellationToken)
        {
            await _commands.LinkWorkflowAsync(id, request, cancellationToken);
            return Ok();
        }

        [HttpDelete("projects/{id:long}/workflows/{workflowId:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> UnlinkWorkflowAsync(
            [FromRoute] long id,
            [FromRoute] long workflowId,
            CancellationToken cancellationToken)
        {
            await _commands.UnlinkWorkflowAsync(id, workflowId, cancellationToken);
            return NoContent();
        }

        [HttpPost("projects/{id:long}/pipelines")]
        [Consumes("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> LinkPipelineAsync(
            [FromRoute] long id,
            [FromBody] ProjectLinkPipelineRequest request,
            CancellationToken cancellationToken)
        {
            await _commands.LinkPipelineAsync(id, request, cancellationToken);
            return Ok();
        }

        [HttpDelete("projects/{id:long}/pipelines/{pipelineId:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> UnlinkPipelineAsync(
            [FromRoute] long id,
            [FromRoute] long pipelineId,
            CancellationToken cancellationToken)
        {
            await _commands.UnlinkPipelineAsync(id, pipelineId, cancellationToken);
            return NoContent();
        }
    }
}
