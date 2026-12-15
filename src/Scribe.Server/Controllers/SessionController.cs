using Microsoft.AspNetCore.Mvc;

namespace Scribe.Server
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
        /// Browser session claim / heartbeat / shutdown. Loopback only.
        /// POST /api/shutdown stops the host (explicit Settings or tab-close policy).
        /// </summary>
        [HttpPost("session/claim")]
        [HttpOptions("session/claim")]
        public async Task<IActionResult> Claim(
            [FromForm] SessionClientRequest? form = null,
            [FromQuery] string? session = null,
            [FromQuery] string? owner = null)
        {
            // Form / beacon / JSON — do not use [FromBody] (urlencoded would 415).
            var body = await ReadClientRequestAsync(form, session, owner);
            return Handle(body, _gate.Claim);
        }

        [HttpPost("session/heartbeat")]
        [HttpOptions("session/heartbeat")]
        public async Task<IActionResult> Heartbeat(
            [FromForm] SessionClientRequest? form = null,
            [FromQuery] string? session = null,
            [FromQuery] string? owner = null)
        {
            var body = await ReadClientRequestAsync(form, session, owner);
            return Handle(body, _gate.Heartbeat);
        }

        [HttpPost("shutdown")]
        [HttpOptions("shutdown")]
        public async Task<IActionResult> Shutdown(
            [FromForm] SessionClientRequest? form = null,
            [FromQuery] string? session = null,
            [FromQuery] string? owner = null)
        {
            var body = await ReadClientRequestAsync(form, session, owner);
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

        private async Task<SessionClientRequest> ReadClientRequestAsync(
            SessionClientRequest? form,
            string? querySession,
            string? queryOwner)
        {
            if (form is not null
                && !string.IsNullOrWhiteSpace(form.Session)
                && !string.IsNullOrWhiteSpace(form.Owner))
            {
                return form;
            }

            // Multipart/urlencoded already model-bound via [FromForm].
            if (Request.HasFormContentType)
            {
                return form ?? new SessionClientRequest();
            }

            if (!string.IsNullOrWhiteSpace(querySession))
            {
                return new SessionClientRequest
                {
                    Session = querySession,
                    Owner = queryOwner
                };
            }

            // sendBeacon with URLSearchParams may arrive as text/plain.
            if (Request.ContentLength is null or 0)
            {
                return form ?? new SessionClientRequest();
            }

            Request.EnableBuffering();
            using var reader = new StreamReader(Request.Body, leaveOpen: true);
            var raw = await reader.ReadToEndAsync();
            Request.Body.Position = 0;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return form ?? new SessionClientRequest();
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
