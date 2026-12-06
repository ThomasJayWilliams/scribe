using Microsoft.AspNetCore.Mvc;

namespace Scribe.Server
{
    [ApiController]
    [Route("api")]
    public sealed class PipelinesController : ControllerBase
    {
        private readonly PipelineCommands _commands;
        private readonly PipelineQueries _queries;
        private readonly Lazy<ComfyCloudService> _comfyCloud;

        public PipelinesController(
            PipelineCommands commands,
            PipelineQueries queries,
            Lazy<ComfyCloudService> comfyCloud)
        {
            _commands = commands;
            _queries = queries;
            _comfyCloud = comfyCloud;
        }

        [HttpGet("pipelines")]
        [ProducesResponseType(typeof(PagedResponse<PipelineShortViewModel>), StatusCodes.Status200OK)]
        public async Task<IActionResult> ListAsync(
            [FromQuery] string? search,
            [FromQuery] long? projectId,
            [FromQuery] int? pageSize,
            [FromQuery] int? pageNumber,
            CancellationToken cancellationToken)
        {
            var request = new PipelineListRequest
            {
                Search = search,
                ProjectId = projectId,
                PageSize = pageSize is > 0 ? pageSize.Value : 50,
                PageNumber = pageNumber is > 0 ? pageNumber.Value : 1
            };
            return Ok(await _queries.ListAsync(request, cancellationToken));
        }

        [HttpGet("pipelines/{id:long}")]
        [ProducesResponseType(typeof(PipelineViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetByIdAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            return Ok(await _queries.GetByIdAsync(id, cancellationToken));
        }

        [HttpPost("pipelines")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(PipelineViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateAsync(
            [FromBody] PipelineCreateRequest request,
            CancellationToken cancellationToken)
        {
            // Setup / create never starts jobs — Run is a separate action.
            return Ok(await _commands.CreateAsync(request, cancellationToken));
        }

        [HttpPut("pipelines/{id:long}")]
        [Consumes("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> UpdateAsync(
            [FromRoute] long id,
            [FromBody] PipelineUpdateRequest request,
            CancellationToken cancellationToken)
        {
            await _commands.UpdateAsync(id, request, cancellationToken);
            return Ok();
        }

        [HttpDelete("pipelines/{id:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> DeleteAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            await _commands.DeleteAsync(id, cancellationToken);
            return NoContent();
        }

        [HttpDelete("pipelines")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> DeleteBatchAsync(
            [FromQuery] long[] ids,
            CancellationToken cancellationToken)
        {
            await _commands.DeleteBatchAsync(ids, cancellationToken);
            return NoContent();
        }

        /// <summary>Dry-run handoff pin validation (does not start jobs).</summary>
        [HttpPost("pipelines/validate")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(PipelineValidateResult), StatusCodes.Status200OK)]
        public async Task<IActionResult> ValidateCreateAsync(
            [FromBody] PipelineCreateRequest? request,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.ValidateAsync(
                pipelineId: null,
                request?.Stages,
                cancellationToken));
        }

        [HttpPost("pipelines/{id:long}/validate")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(PipelineValidateResult), StatusCodes.Status200OK)]
        public async Task<IActionResult> ValidateAsync(
            [FromRoute] long id,
            [FromBody] PipelineUpdateRequest? request,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.ValidateAsync(
                id,
                request?.Stages,
                cancellationToken));
        }

        [HttpPost("pipelines/{id:long}/run")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(PipelineRunViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> StartRunAsync(
            [FromRoute] long id,
            [FromBody] PipelineStartRunRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Pipeline id is invalid."));
            }

            return Ok(await _comfyCloud.Value.StartPipelineRunAsync(id, request, cancellationToken));
        }

        [HttpPost("pipelines/{id:long}/continue")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(PipelineRunViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> ContinueRunAsync(
            [FromRoute] long id,
            [FromBody] PipelineContinueRunRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Pipeline id is invalid."));
            }

            return Ok(await _comfyCloud.Value.ContinuePipelineRunAsync(id, request, cancellationToken));
        }

        [HttpPost("pipelines/{id:long}/cancel")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(PipelineRunViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> CancelRunAsync(
            [FromRoute] long id,
            [FromBody] PipelineCancelRunRequest? request,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Pipeline id is invalid."));
            }

            return Ok(await _comfyCloud.Value.CancelPipelineRunAsync(id, request, cancellationToken));
        }

        [HttpGet("pipelines/{id:long}/progress")]
        [ProducesResponseType(typeof(PipelineRunViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetProgressAsync(
            [FromRoute] long id,
            [FromQuery] long jobId,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id) || jobId <= 0)
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Pipeline id and jobId are required."));
            }

            return Ok(await _comfyCloud.Value.GetPipelineProgressAsync(id, jobId, cancellationToken));
        }
    }
}
