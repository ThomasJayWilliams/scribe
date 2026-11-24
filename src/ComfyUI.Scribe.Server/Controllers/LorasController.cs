using System.Text.Json;
using System.Text.Json.Serialization;
using ComfyUI.Scribe.Server.Data;
using ComfyUI.Scribe.Server.Media;
using ComfyUI.Scribe.Server.Models;
using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server.Controllers;

[ApiController]
[Route("api/loras")]
public sealed class LorasController : ControllerBase
{
    public const long MaxThumbnailBytes = 32L * 1024L * 1024L;

    private const int NameLimit = 500;
    private const int BaseModelLimit = 200;
    private const int PromptLimit = 20000;
    private const int CommentLimit = 20000;

    private static readonly JsonSerializerOptions PayloadJson = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ScribeDatabase _database;
    private readonly LoraThumbnails _thumbnails;
    private readonly ComfyMetadata _metadata;
    private readonly CivitaiClient _civitai;

    public LorasController(ScribeDatabase database, LoraThumbnails thumbnails, ComfyMetadata metadata, CivitaiClient civitai)
    {
        _database = database;
        _thumbnails = thumbnails;
        _metadata = metadata;
        _civitai = civitai;
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? search, [FromQuery] bool hideNsfw, [FromQuery] int? page, CancellationToken cancellationToken)
    {
        if (search is { Length: > 500 })
            return BadRequest(new { error = "Search is too long." });

        var result = await _database.ListLorasAsync(search, hideNsfw, page ?? 1, cancellationToken);
        return Ok(new
        {
            items = await WithThumbnailsAsync(result.Items, cancellationToken),
            page = result.Page,
            pageSize = result.PageSize,
            total = result.Total
        });
    }

    [HttpGet("names")]
    public async Task<IActionResult> GetNames([FromQuery] bool hideNsfw, CancellationToken cancellationToken)
    {
        var names = await _database.ListLoraFilenamesAsync(hideNsfw, cancellationToken);
        return Ok(new { names });
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id, [FromQuery] string? search, [FromQuery] bool hideNsfw, CancellationToken cancellationToken)
    {
        if (search is { Length: > 500 })
            return BadRequest(new { error = "Search is too long." });

        if (hideNsfw && await _database.IsNsfwAsync("Loras", id, cancellationToken))
            return NotFound();

        var record = await _database.ReadLoraAsync(id, search, cancellationToken);
        if (record is null)
            return NotFound();

        var usedBy = await CountUsesAsync(record.Filename, cancellationToken);
        var cards = await WithThumbnailsAsync([record], cancellationToken);
        return Ok(cards[0] with { UsedBy = usedBy });
    }

    [HttpGet("{id:long}/place")]
    public async Task<IActionResult> Place(long id, [FromQuery] string? search, [FromQuery] bool hideNsfw, CancellationToken cancellationToken)
    {
        if (search is { Length: > 500 })
            return BadRequest(new { error = "Search is too long." });

        var place = await _database.PlaceLoraAsync(id, search, hideNsfw, cancellationToken);
        if (place is null)
            return NotFound();

        LoraCardView? previous = null;
        LoraCardView? next = null;
        if (place.Index is not null)
        {
            previous = await LoraNeighborAsync(place.PreviousId, cancellationToken);
            next = await LoraNeighborAsync(place.NextId, cancellationToken);
        }

        return Ok(new { index = place.Index, total = place.Total, previous, next });
    }

    [HttpGet("{id:long}/prompt")]
    public async Task<IActionResult> GetPrompt(long id, [FromQuery] bool hideNsfw, CancellationToken cancellationToken)
    {
        if (hideNsfw && await _database.IsNsfwAsync("Loras", id, cancellationToken))
            return NotFound();

        var prompt = await _database.ReadLoraPromptAsync(id, cancellationToken);
        if (prompt is null)
            return NotFound();

        return Ok(new { prompt });
    }

    [HttpGet("{id:long}/thumbnail")]
    public async Task<IActionResult> GetThumbnail(long id, [FromQuery] bool hideNsfw, CancellationToken cancellationToken)
    {
        if (hideNsfw && await _database.IsNsfwAsync("Loras", id, cancellationToken))
            return NotFound();

        var file = await _database.ReadLoraThumbnailAsync(id, cancellationToken);
        if (file is null)
            return NotFound();

        Response.Headers.CacheControl = "private, no-store";
        return File(file.Content, file.ContentType);
    }

    [HttpPost]
    [RequestSizeLimit(MaxThumbnailBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxThumbnailBytes)]
    public async Task<IActionResult> Post(CancellationToken cancellationToken)
    {
        LoraPayload? payload;
        byte[]? thumbnail = null;
        string? contentType = null;

        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(cancellationToken);
            if (!TryReadPayload(form, out payload, out var payloadError))
                return BadRequest(new { error = payloadError });

            if (form.Files.Count > 0)
            {
                var read = await ReadThumbnailAsync(form, required: true, cancellationToken);
                if (read.Error is not null)
                    return ThumbnailFailure(read.Error);

                thumbnail = read.Content;
                contentType = read.ContentType;
            }
        }
        else
        {
            try
            {
                payload = await JsonSerializer.DeserializeAsync<LoraPayload>(Request.Body, PayloadJson, cancellationToken);
            }
            catch (JsonException)
            {
                return BadRequest(new { error = "Payload must be JSON." });
            }
        }

        if (!TryReadDetails(payload, out var displayName, out var uniqueName, out var prompt, out var comment, out var baseModel, out var downloadUrl, out var nsfw, out var versionName, out var detailsError))
            return BadRequest(new { error = detailsError });

        var imageSaved = true;
        if (thumbnail is null && !string.IsNullOrWhiteSpace(payload?.ImageUrl))
        {
            var image = await _civitai.DownloadImageAsync(payload.ImageUrl, cancellationToken);
            if (image is null)
                imageSaved = false;
            else
            {
                thumbnail = image.Content;
                contentType = image.ContentType;
            }
        }

        var saved = await _database.InsertLoraAsync(displayName, uniqueName, prompt, comment, baseModel, downloadUrl, nsfw, versionName, thumbnail, contentType, cancellationToken);
        if (saved.Status == LoraWriteStatus.DuplicateName)
            return Conflict(new { error = "A LoRA with this filename already exists." });

        return Created($"/api/loras/{saved.Id}", new { id = saved.Id, imageSaved });
    }

    [HttpPut("{id:long}")]
    [RequestSizeLimit(MaxThumbnailBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxThumbnailBytes)]
    public async Task<IActionResult> Put(long id, CancellationToken cancellationToken)
    {
        LoraPayload? payload;
        byte[]? thumbnail = null;
        string? contentType = null;

        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(cancellationToken);
            if (!TryReadPayload(form, out payload, out var payloadError))
                return BadRequest(new { error = payloadError });

            if (form.Files.Count > 0)
            {
                var read = await ReadThumbnailAsync(form, required: true, cancellationToken);
                if (read.Error is not null)
                    return ThumbnailFailure(read.Error);

                thumbnail = read.Content;
                contentType = read.ContentType;
            }
        }
        else
        {
            try
            {
                payload = await JsonSerializer.DeserializeAsync<LoraPayload>(Request.Body, PayloadJson, cancellationToken);
            }
            catch (JsonException)
            {
                return BadRequest(new { error = "Payload must be JSON." });
            }
        }

        if (!TryReadDetails(payload, out var displayName, out var uniqueName, out var prompt, out var comment, out var baseModel, out var downloadUrl, out var nsfw, out var versionName, out var detailsError))
            return BadRequest(new { error = detailsError });

        var updated = await _database.UpdateLoraAsync(id, displayName, uniqueName, prompt, comment, baseModel, downloadUrl, nsfw, versionName, thumbnail, contentType, cancellationToken);
        if (updated.Status == LoraWriteStatus.NotFound)
            return NotFound();
        if (updated.Status == LoraWriteStatus.DuplicateName)
            return Conflict(new { error = "A LoRA with this filename already exists." });

        if (thumbnail is not null)
            _thumbnails.Forget(id);

        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        var deleted = await _database.DeleteLoraAsync(id, cancellationToken);
        if (deleted.Count == 0)
            return NotFound();

        foreach (var member in deleted)
            _thumbnails.Forget(member);
        return NoContent();
    }

    [HttpPost("batch")]
    [RequestSizeLimit(MaxThumbnailBytes * 8)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxThumbnailBytes * 8)]
    public async Task<IActionResult> PostBatch(CancellationToken cancellationToken)
    {
        var read = await ReadBatchAsync(cancellationToken);
        if (read.Error is not null)
            return BadRequest(new { error = read.Error });

        var prepared = await PrepareBatchAsync(read.Request!, read.Form, cancellationToken);
        if (prepared.Error is not null)
            return BatchFailure(prepared.Error);

        var saved = await _database.InsertLoraBatchAsync(read.Request!.CivitaiModelId, prepared.Versions, cancellationToken);
        var failure = WriteFailure(saved.Status, "A LoRA with this filename already exists.", "LoRA");
        if (failure is not null)
            return failure;
        if (saved.Ids.Count == 0)
            return BadRequest(new { error = "The LoRA could not be added." });

        return Created("/api/loras/" + saved.Ids[0], new { ids = saved.Ids, imageSaved = prepared.ImageSaved });
    }

    [HttpPost("{id:long}/versions")]
    public async Task<IActionResult> PostVersion(long id, [FromBody] LoraPayload? payload, CancellationToken cancellationToken)
    {
        if (!TryReadDetails(payload, out var displayName, out var filename, out var prompt, out var comment, out var baseModel, out var downloadUrl, out var nsfw, out var versionName, out var detailsError))
            return BadRequest(new { error = detailsError });
        if (versionName.Length == 0)
            return BadRequest(new { error = "Version name is required." });

        var saved = await _database.InsertLoraVersionAsync(id, displayName, filename, prompt, comment, baseModel, downloadUrl, versionName, nsfw, payload?.CivitaiVersionId, cancellationToken);
        var failure = WriteFailure(saved.Status, "A LoRA with this filename already exists.", "LoRA");
        if (failure is not null)
            return failure;

        return Created($"/api/loras/{saved.Id}", new { id = saved.Id });
    }

    private async Task<(RecipeBatchRequest? Request, IFormCollection? Form, string? Error)> ReadBatchAsync(CancellationToken cancellationToken)
    {
        if (!Request.HasFormContentType)
        {
            try
            {
                var payload = await JsonSerializer.DeserializeAsync<RecipeBatchRequest>(Request.Body, PayloadJson, cancellationToken);
                return payload is null
                    ? (null, null, "Payload must be a JSON object.")
                    : (payload, null, null);
            }
            catch (JsonException)
            {
                return (null, null, "Payload must be JSON.");
            }
        }

        var form = await Request.ReadFormAsync(cancellationToken);
        if (!form.TryGetValue("payload", out var payloadValues) || payloadValues.Count != 1)
            return (null, null, "Send one JSON payload.");

        try
        {
            var payload = JsonSerializer.Deserialize<RecipeBatchRequest>(payloadValues.ToString(), PayloadJson);
            return payload is null
                ? (null, null, "Payload must be a JSON object.")
                : (payload, form, null);
        }
        catch (JsonException)
        {
            return (null, null, "Payload must be JSON.");
        }
    }

    private async Task<(List<RecipeVersionWrite> Versions, bool[] ImageSaved, string? Error)> PrepareBatchAsync(
        RecipeBatchRequest request,
        IFormCollection? form,
        CancellationToken cancellationToken)
    {
        var versions = request.Versions;
        if (request.CivitaiModelId <= 0 || versions is not { Count: > 0 })
            return ([], [], "That version has no model file.");
        if (versions.Count > 64)
            return ([], [], "That model has too many versions.");

        var writes = new List<RecipeVersionWrite>(versions.Count);
        var saved = new bool[versions.Count];
        for (var index = 0; index < versions.Count; index++)
        {
            var version = versions[index];
            if (!TryReadBatchVersion(version, out var displayName, out var filename, out var prompt, out var comment, out var baseModel, out var downloadUrl, out var versionName, out var error))
                return ([], [], error);

            byte[]? thumbnail = null;
            string? contentType = null;
            var imageSaved = true;
            var file = form?.Files.GetFile("file" + index.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (file is not null)
            {
                var read = await ReadFileThumbnailAsync(file, cancellationToken);
                if (read.Error is not null)
                    return ([], [], read.Error);
                thumbnail = read.Content;
                contentType = read.ContentType;
            }
            else if (!string.IsNullOrWhiteSpace(version.ImageUrl))
            {
                var image = await _civitai.DownloadImageAsync(version.ImageUrl, cancellationToken);
                if (image is null)
                    imageSaved = false;
                else
                {
                    thumbnail = image.Content;
                    contentType = image.ContentType;
                }
            }

            saved[index] = imageSaved;
            writes.Add(new RecipeVersionWrite(displayName, filename, prompt, comment, baseModel, downloadUrl, versionName, version.CivitaiVersionId, version.Nsfw, thumbnail, contentType, []));
        }

        return (writes, saved, null);
    }

    private static bool TryReadBatchVersion(
        RecipeBatchVersion? version,
        out string displayName,
        out string filename,
        out string prompt,
        out string comment,
        out string baseModel,
        out string downloadUrl,
        out string versionName,
        out string? error)
    {
        displayName = version?.DisplayName?.Trim() ?? "";
        filename = version?.Filename?.Trim() ?? "";
        prompt = version?.Prompt?.Trim() ?? "";
        comment = version?.Comment?.Trim() ?? "";
        baseModel = version?.BaseModel?.Trim() ?? "";
        versionName = version?.VersionName?.Trim() ?? "";
        error = null;
        if (version is null || version.CivitaiVersionId <= 0)
        {
            error = "CivitAI could not find that model.";
            downloadUrl = "";
            return false;
        }

        if (versionName.Length == 0)
            versionName = "Version";
        if (!DownloadUrls.TryNormalize(version.DownloadUrl, out downloadUrl, out error))
            return false;
        if (displayName.Length == 0 || filename.Length == 0)
        {
            error = displayName.Length == 0 ? "Display name is required." : "Filename is required.";
            return false;
        }

        if (displayName.Length > NameLimit || filename.Length > NameLimit || versionName.Length > NameLimit)
        {
            error = "Display name and filename must be " + NameLimit + " characters or fewer.";
            return false;
        }

        if (baseModel.Length > BaseModelLimit)
        {
            error = "Base model must be " + BaseModelLimit + " characters or fewer.";
            return false;
        }

        if (prompt.Length > PromptLimit)
        {
            error = "Prompt must be " + PromptLimit + " characters or fewer.";
            return false;
        }

        if (comment.Length > CommentLimit)
        {
            error = "Comment must be " + CommentLimit + " characters or fewer.";
            return false;
        }

        return true;
    }

    private IActionResult? WriteFailure(LoraWriteStatus status, string duplicateName, string noun)
    {
        return status switch
        {
            LoraWriteStatus.Saved => null,
            LoraWriteStatus.NotFound => NotFound(),
            LoraWriteStatus.DuplicateName => Conflict(new { error = duplicateName }),
            LoraWriteStatus.DuplicateModel => Conflict(new { error = "That " + noun + " is already in the library." }),
            LoraWriteStatus.DuplicateVersion => Conflict(new { error = "That version is already in the library." }),
            LoraWriteStatus.RepeatedVersion => Conflict(new { error = "CivitAI returned the same version twice." }),
            LoraWriteStatus.RepeatedFilename => Conflict(new { error = "Two versions use the same filename." }),
            LoraWriteStatus.NotManual => BadRequest(new { error = "CivitAI entries can't be edited." }),
            _ => BadRequest(new { error = "The entry could not be saved." })
        };
    }

    private IActionResult BatchFailure(string error)
    {
        if (error == "Only images are accepted.")
            return StatusCode(StatusCodes.Status415UnsupportedMediaType, new { error });

        return BadRequest(new { error });
    }

    private static async Task<ThumbnailRead> ReadFileThumbnailAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length == 0)
            return new ThumbnailRead(null, null, "The thumbnail is empty.");
        if (file.Length > MaxThumbnailBytes)
            return new ThumbnailRead(null, null, "The thumbnail is too large.");

        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        var content = buffer.ToArray();
        if (content.Length == 0)
            return new ThumbnailRead(null, null, "The thumbnail is empty.");

        var declared = file.ContentType.Split(';', 2)[0].Trim();
        if (!declared.StartsWith("image/", StringComparison.OrdinalIgnoreCase) || !MediaInspector.IsImageOrVideo(declared, content))
            return new ThumbnailRead(null, null, "Only images are accepted.");

        return new ThumbnailRead(content, declared, null);
    }

    private static bool TryReadPayload(IFormCollection form, out LoraPayload? payload, out string? error)
    {
        payload = null;
        error = null;
        if (form.Files.Count > 1)
        {
            error = "Send one thumbnail.";
            return false;
        }

        if (!form.TryGetValue("payload", out var payloadValues) || payloadValues.Count != 1)
        {
            error = "Send one JSON payload.";
            return false;
        }

        try
        {
            payload = JsonSerializer.Deserialize<LoraPayload>(payloadValues.ToString(), PayloadJson);
        }
        catch (JsonException)
        {
            error = "Payload must be JSON.";
            return false;
        }

        if (payload is null)
        {
            error = "Payload must be a JSON object.";
            return false;
        }

        return true;
    }

    private static bool TryReadDetails(
        LoraPayload? payload,
        out string displayName,
        out string uniqueName,
        out string prompt,
        out string comment,
        out string baseModel,
        out string downloadUrl,
        out bool nsfw,
        out string versionName,
        out string? error)
    {
        displayName = payload?.DisplayName?.Trim() ?? "";
        uniqueName = payload?.Filename?.Trim() ?? "";
        prompt = payload?.Prompt?.Trim() ?? "";
        comment = payload?.Comment?.Trim() ?? "";
        baseModel = payload?.BaseModel?.Trim() ?? "";
        nsfw = payload?.Nsfw == true;
        versionName = payload?.VersionName?.Trim() ?? "";
        error = null;
        if (!DownloadUrls.TryNormalize(payload?.DownloadUrl, out downloadUrl, out error))
            return false;

        if (displayName.Length == 0)
        {
            error = "Display name is required.";
            return false;
        }

        if (uniqueName.Length == 0)
        {
            error = "Filename is required.";
            return false;
        }

        if (displayName.Length > NameLimit || uniqueName.Length > NameLimit)
        {
            error = "Display name and filename must be " + NameLimit + " characters or fewer.";
            return false;
        }

        if (baseModel.Length > BaseModelLimit)
        {
            error = "Base model must be " + BaseModelLimit + " characters or fewer.";
            return false;
        }

        if (prompt.Length > PromptLimit)
        {
            error = "Prompt must be " + PromptLimit + " characters or fewer.";
            return false;
        }

        if (comment.Length > CommentLimit)
        {
            error = "Comment must be " + CommentLimit + " characters or fewer.";
            return false;
        }

        if (versionName.Length > NameLimit)
        {
            error = "Version name must be " + NameLimit + " characters or fewer.";
            return false;
        }

        return true;
    }

    private readonly record struct ThumbnailRead(byte[]? Content, string? ContentType, string? Error);

    private IActionResult ThumbnailFailure(string error)
    {
        if (error == "Only images are accepted.")
            return StatusCode(StatusCodes.Status415UnsupportedMediaType, new { error });

        return BadRequest(new { error });
    }

    private static async Task<ThumbnailRead> ReadThumbnailAsync(
        IFormCollection form,
        bool required,
        CancellationToken cancellationToken)
    {
        if (form.Files.Count == 0)
            return required ? new ThumbnailRead(null, null, "Choose a thumbnail image.") : default;

        var file = form.Files[0];
        if (file.Length == 0)
            return new ThumbnailRead(null, null, "The thumbnail is empty.");

        if (file.Length > MaxThumbnailBytes)
            return new ThumbnailRead(null, null, "The thumbnail is too large.");

        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        var content = buffer.ToArray();
        if (content.Length == 0)
            return new ThumbnailRead(null, null, "The thumbnail is empty.");

        var declared = file.ContentType.Split(';', 2)[0].Trim();
        if (!declared.StartsWith("image/", StringComparison.OrdinalIgnoreCase) || !MediaInspector.IsImageOrVideo(declared, content))
            return new ThumbnailRead(null, null, "Only images are accepted.");

        return new ThumbnailRead(content, declared, null);
    }

    private async Task<int> CountUsesAsync(string uniqueName, CancellationToken cancellationToken)
    {
        var name = uniqueName.Trim();
        if (name.Length == 0)
            return 0;

        var total = 0;
        await _database.ForEachFileBodyAsync((id, content) =>
        {
            foreach (var use in _metadata.Uses(id, content))
            {
                if (!string.Equals(use.Name, name, StringComparison.OrdinalIgnoreCase))
                    continue;

                total++;
                return;
            }
        }, cancellationToken);
        return total;
    }

    private async Task<LoraCardView?> LoraNeighborAsync(long? id, CancellationToken cancellationToken)
    {
        if (id is not long loraId)
            return null;

        var record = await _database.ReadLoraAsync(loraId, null, cancellationToken);
        if (record is null)
            return null;

        var cards = await WithThumbnailsAsync([record], cancellationToken);
        return cards[0];
    }

    private async Task<LoraCardView[]> WithThumbnailsAsync(IReadOnlyList<LoraRecord> items, CancellationToken cancellationToken)
    {
        foreach (var item in items)
        {
            if (item.Thumbnail is not { Length: > 0 } || string.IsNullOrWhiteSpace(item.ThumbnailContentType))
                continue;
            if (_thumbnails.TryGet(item.Id, out _))
                continue;

            await _thumbnails.EnsureAsync(item.Id, item.ThumbnailContentType, item.Thumbnail, cancellationToken);
        }

        var cards = new LoraCardView[items.Count];
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            string? thumbnail = null;
            if (_thumbnails.TryGet(item.Id, out var jpeg))
                thumbnail = "data:image/jpeg;base64," + Convert.ToBase64String(jpeg);

            cards[index] = new LoraCardView(
                item.Id,
                item.DisplayName,
                item.Filename,
                item.Prompt,
                item.Comment,
                item.BaseModel,
                item.DownloadUrl,
                item.Nsfw,
                item.EntityNsfw,
                item.CivitaiModelId,
                item.CivitaiVersionId,
                item.VersionName,
                item.GroupId,
                item.Versions,
                thumbnail,
                [],
                null);
        }

        return cards;
    }

    private sealed record LoraCardView(
        long Id,
        string DisplayName,
        string Filename,
        string Prompt,
        string Comment,
        string BaseModel,
        string DownloadUrl,
        bool Nsfw,
        bool EntityNsfw,
        long? CivitaiModelId,
        long? CivitaiVersionId,
        string VersionName,
        long GroupId,
        IReadOnlyList<VersionChip> Versions,
        string? Thumbnail,
        IReadOnlyList<TagView> Tags,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? UsedBy);
}
