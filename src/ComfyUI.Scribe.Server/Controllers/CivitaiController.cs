using ComfyUI.Scribe.Server.Data;
using ComfyUI.Scribe.Server.Media;
using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server.Controllers;

[ApiController]
[Route("api/civitai")]
public sealed class CivitaiController : ControllerBase
{
    private readonly CivitaiClient _civitai;
    private readonly ScribeDatabase _database;

    public CivitaiController(CivitaiClient civitai, ScribeDatabase database)
    {
        _civitai = civitai;
        _database = database;
    }

    [HttpPost("preview")]
    public async Task<IActionResult> Preview([FromBody] CivitaiPreviewRequest? request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await _civitai.PreviewAsync(request?.Url, request?.Token, cancellationToken);
        if (result.Error is not null || result.Preview is null)
            return BadRequest(new { error = result.Error ?? "CivitAI could not be reached." });

        var preview = result.Preview;
        var table = preview.Kind == "model" ? "Models" : "Loras";
        if (await _database.CivitaiModelTakenAsync(table, preview.ModelId, cancellationToken))
        {
            var message = preview.Kind == "model"
                ? "That model is already in the library."
                : "That LoRA is already in the library.";
            return Conflict(new { error = message });
        }

        foreach (var version in preview.Versions)
        {
            if (await _database.CivitaiVersionTakenAsync(table, version.VersionId, cancellationToken))
                return Conflict(new { error = "That version is already in the library." });
        }

        return Ok(preview);
    }

    public sealed class CivitaiPreviewRequest
    {
        public string? Url { get; set; }

        public string? Token { get; set; }
    }
}
