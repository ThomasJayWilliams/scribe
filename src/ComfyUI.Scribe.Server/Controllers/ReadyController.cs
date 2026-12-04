using System.Net;
using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server
{
    [ApiController]
    [Route("api/ready")]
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
        /// Lightweight readiness probe for the Windows boot page (CORS open) and in-app startup.
        /// </summary>
        [HttpGet]
        [HttpOptions]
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
            return Ok(new
            {
                server = true,
                filer,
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
