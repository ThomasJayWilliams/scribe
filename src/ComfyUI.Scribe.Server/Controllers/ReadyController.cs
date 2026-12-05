using System.Net;
using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server
{
    [ApiController]
    [Route("api")]
    public sealed class ReadyController : ControllerBase
    {
        private readonly SeaweedFSOptions _seaweed;
        private readonly LocalSessionGate _session;

        public ReadyController(SeaweedFSOptions seaweed, LocalSessionGate session)
        {
            _seaweed = seaweed;
            _session = session;
        }

        /// <summary>
        /// Readiness / health probe for boot UI, SPA Server Status polling, and desktop relaunch.
        /// SPA polls <c>GET /api/ready</c> (same payload as <c>/api/health</c>).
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

            var filer = await ProbeFilerAsync(cancellationToken);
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

        private async Task<bool> ProbeFilerAsync(CancellationToken cancellationToken)
        {
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
                var uri = new UriBuilder("http", _seaweed.Host, _seaweed.FilerPort, "/").Uri;
                using var response = await http.GetAsync(uri, cancellationToken);
                return response.IsSuccessStatusCode
                    || response.StatusCode == HttpStatusCode.NotFound
                    || response.StatusCode == HttpStatusCode.Unauthorized;
            }
            catch
            {
                return false;
            }
        }
    }
}
