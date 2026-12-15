using Microsoft.AspNetCore.Mvc;

namespace Scribe.Server;

[ApiController]
[Route("api/updates")]
public sealed class UpdatesController : ControllerBase
{
    private readonly AppUpdateService _updates;

    public UpdatesController(AppUpdateService updates)
    {
        _updates = updates;
    }

    [HttpGet("status")]
    [ProducesResponseType(typeof(UpdateStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Status(CancellationToken cancellationToken)
    {
        if (!LocalSessionGate.IsLoopback(HttpContext))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Local only." });
        }

        return Ok(await _updates.CheckAsync(cancellationToken));
    }

    [HttpPost("apply")]
    [ProducesResponseType(typeof(UpdateApplyResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Apply(CancellationToken cancellationToken)
    {
        if (!LocalSessionGate.IsLoopback(HttpContext))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Local only." });
        }

        var result = await _updates.ApplyAsync(cancellationToken);
        if (!result.Accepted)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }
}
