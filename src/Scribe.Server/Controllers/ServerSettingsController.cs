using Microsoft.AspNetCore.Mvc;
using static Scribe.Server.DataConstants;

namespace Scribe.Server
{
    [ApiController]
    [Route("api/settings/server")]
    public sealed class ServerSettingsController : ControllerBase
    {
        private readonly AppSettingsQueries _queries;
        private readonly AppSettingsCommands _commands;

        public ServerSettingsController(AppSettingsQueries queries, AppSettingsCommands commands)
        {
            _queries = queries;
            _commands = commands;
        }

        [HttpGet]
        [ProducesResponseType(typeof(ServerSettingsStatus), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAsync(CancellationToken cancellationToken)
        {
            return Ok(await ReadStatusAsync(cancellationToken));
        }

        [HttpPut]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ServerSettingsStatus), StatusCodes.Status200OK)]
        public async Task<IActionResult> SetAsync(
            [FromBody] ServerSettingsUpdateRequest? request,
            CancellationToken cancellationToken)
        {
            var mode = NormalizeTabCloseMode(request?.TabCloseMode);
            await _commands.SetAsync(AppSetting_TabCloseMode, mode, cancellationToken);
            return Ok(await ReadStatusAsync(cancellationToken));
        }

        private async Task<ServerSettingsStatus> ReadStatusAsync(CancellationToken cancellationToken)
        {
            var stored = await _queries.GetAsync(AppSetting_TabCloseMode, cancellationToken);
            return new ServerSettingsStatus
            {
                TabCloseMode = NormalizeTabCloseMode(stored)
            };
        }

        internal static string NormalizeTabCloseMode(string? raw)
        {
            var value = (raw ?? "").Trim().ToLowerInvariant();
            return value switch
            {
                TabCloseMode_Shutdown => TabCloseMode_Shutdown,
                TabCloseMode_Ask => TabCloseMode_Ask,
                _ => TabCloseMode_Keep
            };
        }
    }
}
