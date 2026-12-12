using Microsoft.AspNetCore.Mvc;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    [ApiController]
    [Route("api/settings/civitai")]
    public sealed class CivitAiSettingsController : ControllerBase
    {
        private readonly AppSettingsCommands _commands;
        private readonly AppSettingsQueries _queries;

        public CivitAiSettingsController(
            AppSettingsCommands commands,
            AppSettingsQueries queries)
        {
            _commands = commands;
            _queries = queries;
        }

        /// <summary>Masked CivitAI API key status. Never returns the full key.</summary>
        [HttpGet]
        [ProducesResponseType(typeof(CivitAiSettingsStatus), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAsync(CancellationToken cancellationToken)
        {
            return Ok(await GetStatusAsync(cancellationToken));
        }

        /// <summary>Store a CivitAI API key server-side (never written to localStorage / SPA).</summary>
        [HttpPut]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(CivitAiSettingsStatus), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetAsync(
            [FromBody] CivitAiApiKeyRequest? request,
            CancellationToken cancellationToken)
        {
            var trimmed = request?.ApiKey?.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                throw new ServerException(
                    ErrorCode.CivitAiApiKeyInvalid,
                    "API key is required.",
                    StatusCodes.Status400BadRequest);
            }

            await _commands.SetAsync(AppSetting_CivitAiApiKey, trimmed, cancellationToken);
            return Ok(await GetStatusAsync(cancellationToken));
        }

        /// <summary>Clear the stored CivitAI API key.</summary>
        [HttpDelete]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> ClearAsync(CancellationToken cancellationToken)
        {
            await _commands.DeleteAsync(AppSetting_CivitAiApiKey, cancellationToken);
            return NoContent();
        }

        private async Task<CivitAiSettingsStatus> GetStatusAsync(CancellationToken cancellationToken)
        {
            var key = await _queries.GetAsync(AppSetting_CivitAiApiKey, cancellationToken);
            var hasKey = !string.IsNullOrWhiteSpace(key);
            return new CivitAiSettingsStatus
            {
                Configured = hasKey,
                MaskedKey = hasKey ? MaskApiKey(key!) : null
            };
        }

        /// <summary>Same masking shape as Comfy API key settings.</summary>
        private static string MaskApiKey(string key)
        {
            var trimmed = key.Trim();
            if (trimmed.Length <= 8)
            {
                return "****";
            }

            if (trimmed.Length <= 12)
            {
                return trimmed[..4] + "…";
            }

            return trimmed[..8] + "…" + trimmed[^4..];
        }
    }
}
