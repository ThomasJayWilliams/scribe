using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server
{
    [ApiController]
    [Route("api")]
    public sealed class ReadyController : ControllerBase
    {
        private readonly SeaweedReadiness _seaweedReady;
        private readonly LocalSessionGate _session;

        public ReadyController(SeaweedReadiness seaweedReady, LocalSessionGate session)
        {
            _seaweedReady = seaweedReady;
            _session = session;
        }

        /// <summary>
        /// Readiness / health probe for boot UI, SPA Server Status polling, and desktop relaunch.
        /// SPA polls <c>GET /api/ready</c> (same payload as <c>/api/health</c>).
        /// After the first successful Seaweed filer check, this is in-process cheap (no HTTP).
        /// </summary>
        [HttpGet("ready")]
        [HttpGet("health")]
        [HttpOptions("ready")]
        [HttpOptions("health")]
        public async Task<IActionResult> Get(CancellationToken cancellationToken)
        {
            Response.Headers["Access-Control-Allow-Origin"] = "*";
            Response.Headers["Access-Control-Allow-Methods"] = "GET, OPTIONS";
            Response.Headers["Access-Control-Allow-Headers"] = "Content-Type";

            if (HttpMethods.IsOptions(Request.Method))
            {
                return Ok();
            }

            var filer = await _seaweedReady.EnsureFilerReadyAsync(cancellationToken);
            // server=true means Kestrel accepted the request; filer is Seaweed storage.
            var status = filer ? "ready" : "degraded";
            return Ok(new
            {
                server = true,
                filer,
                status,
                sessionToken = _session.SessionToken
            });
        }
    }
}
