using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server
{
    [ApiController]
    [Route("api")]
    public sealed class SessionController : ControllerBase
    {
        private readonly LocalSessionGate _gate;

        public SessionController(LocalSessionGate gate)
        {
            _gate = gate;
        }

        /// <summary>
        /// Browser session claim / heartbeat / explicit shutdown. Loopback only.
        /// Tab close does not stop the host; only POST /api/shutdown does.
        /// </summary>
        [HttpPost("session/claim")]
        [HttpOptions("session/claim")]
        public async Task<IActionResult> Claim()
        {
            // Form / beacon / JSON — do not use [FromBody] (urlencoded would 415).
            var body = await ReadClientRequestAsync(null);
            return Handle(body, _gate.Claim);
        }

        [HttpPost("session/heartbeat")]
        [HttpOptions("session/heartbeat")]
        public async Task<IActionResult> Heartbeat()
        {
            var body = await ReadClientRequestAsync(null);
            return Handle(body, _gate.Heartbeat);
        }

        [HttpPost("shutdown")]
        [HttpOptions("shutdown")]
        public async Task<IActionResult> Shutdown()
        {
            var body = await ReadClientRequestAsync(null);
            return Handle(body, _gate.TryShutdown);
        }

        private IActionResult Handle(SessionClientRequest? body, Func<string, string, bool> action)
        {
            WriteCors();
            if (HttpMethods.IsOptions(Request.Method))
            {
                return Ok();
            }

            if (!LocalSessionGate.IsLoopback(HttpContext))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = "Local only." });
            }

            var session = body?.Session?.Trim() ?? "";
            var owner = body?.Owner?.Trim() ?? "";
            if (session.Length == 0 || owner.Length == 0)
            {
                return BadRequest(new { error = "session and owner are required." });
            }

            if (!action(session, owner))
            {
                return Conflict(new { error = "Session ownership mismatch." });
            }

            return Ok(new { ok = true });
        }

        private async Task<SessionClientRequest> ReadClientRequestAsync(SessionClientRequest? body)
        {
            if (body is not null
                && !string.IsNullOrWhiteSpace(body.Session)
                && !string.IsNullOrWhiteSpace(body.Owner))
            {
                return body;
            }

            if (Request.HasFormContentType)
            {
                return new SessionClientRequest
                {
                    Session = Request.Form["session"],
                    Owner = Request.Form["owner"]
                };
            }

            if (!string.IsNullOrWhiteSpace(Request.Query["session"]))
            {
                return new SessionClientRequest
                {
                    Session = Request.Query["session"],
                    Owner = Request.Query["owner"]
                };
            }

            // sendBeacon with URLSearchParams may arrive as text/plain.
            if (Request.ContentLength is null or 0)
            {
                return body ?? new SessionClientRequest();
            }

            Request.EnableBuffering();
            using var reader = new StreamReader(Request.Body, leaveOpen: true);
            var raw = await reader.ReadToEndAsync();
            Request.Body.Position = 0;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return body ?? new SessionClientRequest();
            }

            try
            {
                var parsed = System.Text.Json.JsonSerializer.Deserialize<SessionClientRequest>(
                    raw,
                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (parsed is not null
                    && (!string.IsNullOrWhiteSpace(parsed.Session) || !string.IsNullOrWhiteSpace(parsed.Owner)))
                {
                    return parsed;
                }
            }
            catch
            {
                // Fall through to form parsing.
            }

            return ParseFormUrlEncoded(raw);
        }

        private static SessionClientRequest ParseFormUrlEncoded(string raw)
        {
            var result = new SessionClientRequest();
            foreach (var part in raw.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var index = part.IndexOf('=');
                if (index <= 0)
                {
                    continue;
                }

                var key = Uri.UnescapeDataString(part[..index].Replace('+', ' '));
                var value = Uri.UnescapeDataString(part[(index + 1)..].Replace('+', ' '));
                if (key.Equals("session", StringComparison.OrdinalIgnoreCase))
                {
                    result.Session = value;
                }
                else if (key.Equals("owner", StringComparison.OrdinalIgnoreCase))
                {
                    result.Owner = value;
                }
            }

            return result;
        }

        private void WriteCors()
        {
            // Boot page is served from 127.0.0.1:18765; allow that local handoff origin.
            Response.Headers["Access-Control-Allow-Origin"] = "*";
            Response.Headers["Access-Control-Allow-Methods"] = "POST, OPTIONS";
            Response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
        }
    }

    public sealed class SessionClientRequest
    {
        public string? Session { get; set; }
        public string? Owner { get; set; }
    }
}
