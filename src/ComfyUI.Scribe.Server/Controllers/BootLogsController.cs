using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server
{
    [ApiController]
    [Route("api/boot-logs")]
    public sealed class BootLogsController : ControllerBase
    {
        /// <summary>
        /// Info+ startup log lines for the boot / loading UI (CORS open for the boot origin).
        /// </summary>
        [HttpGet]
        [HttpOptions]
        public IActionResult Get([FromQuery] long after = 0)
        {
            Response.Headers["Access-Control-Allow-Origin"] = "*";
            Response.Headers["Access-Control-Allow-Methods"] = "GET, OPTIONS";
            Response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
            Response.Headers["Cache-Control"] = "no-store";

            if (HttpMethods.IsOptions(Request.Method))
            {
                return Ok();
            }

            var lines = StartupLogBuffer.Shared.Snapshot(after);
            return Ok(new
            {
                after = lines.Count == 0 ? after : lines[^1].Seq,
                lines = lines.Select(e => new
                {
                    seq = e.Seq,
                    t = e.Utc.ToString("HH:mm:ss"),
                    level = e.Level.ToString(),
                    cat = e.Category,
                    msg = e.Message
                })
            });
        }
    }
}
