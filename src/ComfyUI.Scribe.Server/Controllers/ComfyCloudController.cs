using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server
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
        /// Masked Comfy Cloud API key status. Never returns the full key.
        /// </summary>
        [HttpGet("settings/comfy-cloud")]
        [ProducesResponseType(typeof(ComfyCloudSettingsStatus), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetSettingsAsync(CancellationToken cancellationToken)
        {
            return Ok(await _service.GetSettingsStatusAsync(cancellationToken));
        }

        /// <summary>
        /// Store a Comfy Cloud API key server-side (never written to localStorage / SPA).
        /// </summary>
        [HttpPut("settings/comfy-cloud")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ComfyCloudSettingsStatus), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetApiKeyAsync(
            [FromBody] ComfyCloudApiKeyRequest request,
            CancellationToken cancellationToken)
        {
            return Ok(await _service.SetApiKeyAsync(request?.ApiKey, cancellationToken));
        }

        /// <summary>
        /// Clear the stored Comfy Cloud API key.
        /// </summary>
        [HttpDelete("settings/comfy-cloud")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> ClearApiKeyAsync(CancellationToken cancellationToken)
        {
            await _service.ClearApiKeyAsync(cancellationToken);
            return NoContent();
        }

        /// <summary>
        /// Optional connection probe against Comfy Cloud (<c>GET /api/user</c>).
        /// </summary>
        [HttpPost("settings/comfy-cloud/test")]
        [ProducesResponseType(typeof(ComfyCloudConnectionTestResult), StatusCodes.Status200OK)]
        public async Task<IActionResult> TestConnectionAsync(CancellationToken cancellationToken)
        {
            return Ok(await _service.TestConnectionAsync(cancellationToken));
        }

        /// <summary>
        /// Submit this asset's Prompt (API-format) to Comfy Cloud <c>POST /api/v2/jobs</c>.
        /// Scribe proxies with the stored key; the browser never talks to Cloud with the key.
        /// </summary>
        [HttpPost("assets/{id:long}/cloud-jobs")]
        [ProducesResponseType(typeof(ComfyCloudJobViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> StartJobAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Asset id is invalid."));
            }

            return Ok(await _service.StartRunAsync(id, cancellationToken));
        }

        /// <summary>
        /// Poll a Scribe-tracked Cloud job: refresh from Cloud, ingest outputs on success.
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
    }
}
