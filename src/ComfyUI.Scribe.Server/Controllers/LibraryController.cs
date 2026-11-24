using ComfyUI.Scribe.Server.Data;
using ComfyUI.Scribe.Server.Media;
using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server.Controllers;

[ApiController]
[Route("api/library")]
public sealed class LibraryController : ControllerBase
{
    private readonly ScribeDatabase _database;

    public LibraryController(ScribeDatabase database)
    {
        _database = database;
    }

    [HttpGet]
    public async Task<IActionResult> Get(bool comfy, bool hideNsfw, CancellationToken cancellationToken)
    {
        var assets = await _database.CountFilesAsync(hideNsfw, cancellationToken);
        var loras = await _database.CountLorasAsync(hideNsfw, cancellationToken);
        var models = await _database.CountModelsAsync(hideNsfw, cancellationToken);
        long? comfyCount = null;
        if (comfy)
            comfyCount = await CountComfyAsync(hideNsfw, cancellationToken);

        return Ok(new
        {
            assets = new
            {
                records = assets.Records,
                nsfw = assets.Nsfw,
                videos = assets.Videos,
                images = assets.Images,
                bytes = assets.Bytes,
                comfy = comfyCount
            },
            loras = new
            {
                records = loras.Records,
                nsfw = loras.Nsfw,
                videos = loras.Videos,
                bytes = loras.Bytes
            },
            models = new
            {
                records = models.Records,
                nsfw = models.Nsfw,
                videos = models.Videos,
                bytes = models.Bytes
            }
        });
    }

    private async Task<long> CountComfyAsync(bool hideNsfw, CancellationToken cancellationToken)
    {
        long count = 0;
        await _database.ForEachFileBodyAsync((_, content) =>
        {
            if (ComfyMetadata.HasComfyMetadata(content))
                count++;
        }, cancellationToken, hideNsfw);
        return count;
    }
}
