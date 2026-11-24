using System.Text.Json;
using System.Text.Json.Serialization;
using ComfyUI.Scribe.Server.Data;
using ComfyUI.Scribe.Server.Media;
using ComfyUI.Scribe.Server.Models;
using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server.Controllers;

[ApiController]
[Route("api/models")]
public sealed class ModelsController : ControllerBase
{
    public const long MaxThumbnailBytes = 32L * 1024L * 1024L;

    private const int NameLimit = 500;
    private const int BaseModelLimit = 200;
    private const int ResolutionLimit = 24;
    private const int DimensionLimit = 16384;
    private const int CommentLimit = 20000;

    private static readonly JsonSerializerOptions PayloadJson = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ScribeDatabase _database;
    private readonly ComfyMetadata _metadata;
    private readonly ModelThumbnails _thumbnails;
    private readonly CivitaiClient _civitai;

    public ModelsController(ScribeDatabase database, ComfyMetadata metadata, ModelThumbnails thumbnails, CivitaiClient civitai)
    {
        _database = database;
        _metadata = metadata;
        _thumbnails = thumbnails;
        _civitai = civitai;
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? search, [FromQuery] bool hideNsfw, [FromQuery] int? page, CancellationToken cancellationToken)
    {
        if (search is { Length: > 500 })
            return BadRequest(new { error = "Search is too long." });

        var result = await _database.ListModelsAsync(search, hideNsfw, page ?? 1, cancellationToken);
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
        var names = await _database.ListModelFilenamesAsync(hideNsfw, cancellationToken);
        return Ok(new { names });
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id, [FromQuery] string? search, [FromQuery] bool hideNsfw, CancellationToken cancellationToken)
    {
        if (search is { Length: > 500 })
            return BadRequest(new { error = "Search is too long." });

        if (hideNsfw && await _database.IsNsfwAsync("Models", id, cancellationToken))
            return NotFound();

        var record = await _database.ReadModelAsync(id, search, cancellationToken);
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

        var place = await _database.PlaceModelAsync(id, search, hideNsfw, cancellationToken);
        if (place is null)
            return NotFound();

        ModelCardView? previous = null;
        ModelCardView? next = null;
        if (place.Index is not null)
        {
            previous = await ModelNeighborAsync(place.PreviousId, cancellationToken);
            next = await ModelNeighborAsync(place.NextId, cancellationToken);
        }

        return Ok(new { index = place.Index, total = place.Total, previous, next });
    }

    [HttpGet("{id:long}/thumbnail")]
    public async Task<IActionResult> GetThumbnail(long id, [FromQuery] bool hideNsfw, CancellationToken cancellationToken)
    {
        if (hideNsfw && await _database.IsNsfwAsync("Models", id, cancellationToken))
            return NotFound();

        var file = await _database.ReadModelThumbnailAsync(id, cancellationToken);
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
        var read = await ReadWriteAsync(cancellationToken);
        if (read.Error is not null)
            return ThumbnailFailure(read.Error);

        if (!TryReadDetails(read.Payload, out var displayName, out var uniqueName, out var baseModel, out var downloadUrl, out var comment, out var nsfw, out var versionName, out var resolutions, out var detailsError))
            return BadRequest(new { error = detailsError });

        var thumbnail = read.Thumbnail;
        var contentType = read.ContentType;
        var imageSaved = true;
        if (thumbnail is null && !string.IsNullOrWhiteSpace(read.Payload?.ImageUrl))
        {
            var image = await _civitai.DownloadImageAsync(read.Payload.ImageUrl, cancellationToken);
            if (image is null)
                imageSaved = false;
            else
            {
                thumbnail = image.Content;
                contentType = image.ContentType;
            }
        }

        var saved = await _database.InsertModelAsync(displayName, uniqueName, baseModel, downloadUrl, comment, nsfw, versionName, resolutions, thumbnail, contentType, cancellationToken);
        if (saved.Status == LoraWriteStatus.DuplicateName)
            return Conflict(new { error = "A model with this filename already exists." });

        return Created($"/api/models/{saved.Id}", new { id = saved.Id, imageSaved });
    }

    [HttpPut("{id:long}")]
    [RequestSizeLimit(MaxThumbnailBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxThumbnailBytes)]
    public async Task<IActionResult> Put(long id, CancellationToken cancellationToken)
    {
        var read = await ReadWriteAsync(cancellationToken);
        if (read.Error is not null)
            return ThumbnailFailure(read.Error);

        if (!TryReadDetails(read.Payload, out var displayName, out var uniqueName, out var baseModel, out var downloadUrl, out var comment, out var nsfw, out var versionName, out var resolutions, out var detailsError))
            return BadRequest(new { error = detailsError });

        var updated = await _database.UpdateModelAsync(id, displayName, uniqueName, baseModel, downloadUrl, comment, nsfw, versionName, resolutions, read.Thumbnail, read.ContentType, cancellationToken);
        if (updated.Status == LoraWriteStatus.NotFound)
            return NotFound();
        if (updated.Status == LoraWriteStatus.DuplicateName)
            return Conflict(new { error = "A model with this filename already exists." });

        if (read.Thumbnail is not null)
            _thumbnails.Forget(id);

        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        var deleted = await _database.DeleteModelAsync(id, cancellationToken);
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
            return prepared.Error == "Only images are accepted."
                ? StatusCode(StatusCodes.Status415UnsupportedMediaType, new { error = prepared.Error })
                : BadRequest(new { error = prepared.Error });

        var saved = await _database.InsertModelBatchAsync(read.Request!.CivitaiModelId, prepared.Versions, cancellationToken);
        if (saved.Status == LoraWriteStatus.DuplicateName)
            return Conflict(new { error = "A model with this filename already exists." });
        if (saved.Status == LoraWriteStatus.DuplicateModel)
            return Conflict(new { error = "That model is already in the library." });
        if (saved.Status == LoraWriteStatus.DuplicateVersion)
            return Conflict(new { error = "That version is already in the library." });
        if (saved.Status == LoraWriteStatus.RepeatedVersion)
            return Conflict(new { error = "CivitAI returned the same version twice." });
        if (saved.Status == LoraWriteStatus.RepeatedFilename)
            return Conflict(new { error = "Two versions use the same filename." });
        if (saved.Status != LoraWriteStatus.Saved || saved.Ids.Count == 0)
            return BadRequest(new { error = "The model could not be added." });

        return Created("/api/models/" + saved.Ids[0], new { ids = saved.Ids, imageSaved = prepared.ImageSaved });
    }

    [HttpPost("{id:long}/versions")]
    public async Task<IActionResult> PostVersion(long id, [FromBody] ModelPayload? payload, CancellationToken cancellationToken)
    {
        if (!TryReadDetails(payload, out var displayName, out var filename, out var baseModel, out var downloadUrl, out var comment, out var nsfw, out var versionName, out _, out var detailsError))
            return BadRequest(new { error = detailsError });
        if (versionName.Length == 0)
            return BadRequest(new { error = "Version name is required." });

        var saved = await _database.InsertModelVersionAsync(id, displayName, filename, baseModel, downloadUrl, comment, versionName, nsfw, payload?.CivitaiVersionId, cancellationToken);
        if (saved.Status == LoraWriteStatus.NotFound)
            return NotFound();
        if (saved.Status == LoraWriteStatus.DuplicateName)
            return Conflict(new { error = "A model with this filename already exists." });
        if (saved.Status == LoraWriteStatus.DuplicateVersion)
            return Conflict(new { error = "That version is already in the library." });
        if (saved.Status == LoraWriteStatus.NotManual)
            return BadRequest(new { error = "CivitAI entries can't be edited." });
        if (saved.Status != LoraWriteStatus.Saved)
            return BadRequest(new { error = "The model could not be saved." });

        return Created($"/api/models/{saved.Id}", new { id = saved.Id });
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
            var displayName = version?.DisplayName?.Trim() ?? "";
            var filename = version?.Filename?.Trim() ?? "";
            var baseModel = version?.BaseModel?.Trim() ?? "";
            var comment = version?.Comment?.Trim() ?? "";
            var versionName = version?.VersionName?.Trim() ?? "";
            if (version is null || version.CivitaiVersionId <= 0)
                return ([], [], "CivitAI could not find that model.");
            if (versionName.Length == 0)
                versionName = "Version";
            if (!DownloadUrls.TryNormalize(version.DownloadUrl, out var downloadUrl, out var urlError))
                return ([], [], urlError);
            if (displayName.Length == 0)
                return ([], [], "Display name is required.");
            if (filename.Length == 0)
                return ([], [], "Filename is required.");
            if (displayName.Length > NameLimit || filename.Length > NameLimit || versionName.Length > NameLimit)
                return ([], [], "Display name and filename must be 500 characters or less.");
            if (baseModel.Length > BaseModelLimit)
                return ([], [], "Base model must be 200 characters or less.");
            if (comment.Length > CommentLimit)
                return ([], [], "Comment must be 20000 characters or fewer.");
            if (!TryReadBatchResolutions(version.Resolutions, out var resolutions, out var resolutionError))
                return ([], [], resolutionError);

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
            writes.Add(new RecipeVersionWrite(displayName, filename, "", comment, baseModel, downloadUrl, versionName, version.CivitaiVersionId, version.Nsfw, thumbnail, contentType, resolutions));
        }

        return (writes, saved, null);
    }

    private static bool TryReadBatchResolutions(List<RecipeResolution>? pairs, out List<ModelResolution> resolutions, out string? error)
    {
        resolutions = [];
        error = null;
        foreach (var pair in pairs ?? [])
        {
            if (pair is null)
                continue;

            var widthBlank = pair.Width is null or 0;
            var heightBlank = pair.Height is null or 0;
            if (widthBlank && heightBlank)
                continue;

            if (pair.Width is not > 0 || pair.Height is not > 0)
            {
                error = "Each preferred resolution needs both a width and a height.";
                return false;
            }

            if (pair.Width > DimensionLimit || pair.Height > DimensionLimit)
            {
                error = "Width and height must be 16384 or less.";
                return false;
            }

            resolutions.Add(new ModelResolution(pair.Width.Value, pair.Height.Value));
        }

        if (resolutions.Count > ResolutionLimit)
        {
            error = "A model can have at most 24 preferred resolutions.";
            return false;
        }

        return true;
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

    private async Task<ModelWrite> ReadWriteAsync(CancellationToken cancellationToken)
    {
        if (!Request.HasFormContentType)
        {
            var payload = await ReadPayloadAsync(cancellationToken);
            return new ModelWrite(payload.Payload, null, null, payload.Error);
        }

        var form = await Request.ReadFormAsync(cancellationToken);
        if (!TryReadFormPayload(form, out var formPayload, out var payloadError))
            return new ModelWrite(null, null, null, payloadError);

        if (form.Files.Count == 0)
            return new ModelWrite(formPayload, null, null, null);

        var thumbnail = await ReadThumbnailAsync(form, cancellationToken);
        if (thumbnail.Error is not null)
            return new ModelWrite(null, null, null, thumbnail.Error);

        return new ModelWrite(formPayload, thumbnail.Content, thumbnail.ContentType, null);
    }

    private static bool TryReadFormPayload(IFormCollection form, out ModelPayload? payload, out string? error)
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
            payload = JsonSerializer.Deserialize<ModelPayload>(payloadValues.ToString(), PayloadJson);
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

    private static async Task<ThumbnailRead> ReadThumbnailAsync(IFormCollection form, CancellationToken cancellationToken)
    {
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

    private IActionResult ThumbnailFailure(string error)
    {
        if (error == "Only images are accepted.")
            return StatusCode(StatusCodes.Status415UnsupportedMediaType, new { error });

        return BadRequest(new { error });
    }

    private async Task<(ModelPayload? Payload, string? Error)> ReadPayloadAsync(CancellationToken cancellationToken)
    {
        try
        {
            var payload = await JsonSerializer.DeserializeAsync<ModelPayload>(Request.Body, PayloadJson, cancellationToken);
            if (payload is null)
                return (null, "Payload must be a JSON object.");

            return (payload, null);
        }
        catch (JsonException)
        {
            return (null, "Payload must be JSON.");
        }
    }

    private static bool TryReadDetails(
        ModelPayload? payload,
        out string displayName,
        out string uniqueName,
        out string baseModel,
        out string downloadUrl,
        out string comment,
        out bool nsfw,
        out string versionName,
        out List<ModelResolution> resolutions,
        out string? error)
    {
        displayName = "";
        uniqueName = "";
        baseModel = "";
        downloadUrl = "";
        comment = "";
        nsfw = false;
        versionName = "";
        resolutions = [];
        error = null;
        if (payload is null)
        {
            error = "Payload must be a JSON object.";
            return false;
        }

        displayName = payload.DisplayName?.Trim() ?? "";
        uniqueName = payload.Filename?.Trim() ?? "";
        baseModel = payload.BaseModel?.Trim() ?? "";
        comment = payload.Comment?.Trim() ?? "";
        nsfw = payload.Nsfw;
        versionName = payload.VersionName?.Trim() ?? "";
        if (!DownloadUrls.TryNormalize(payload.DownloadUrl, out downloadUrl, out error))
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
            error = "Display name and filename must be 500 characters or less.";
            return false;
        }

        if (baseModel.Length > BaseModelLimit)
        {
            error = "Base model must be 200 characters or less.";
            return false;
        }

        if (comment.Length > CommentLimit)
        {
            error = "Comment must be 20000 characters or fewer.";
            return false;
        }

        if (versionName.Length > NameLimit)
        {
            error = "Version name must be 500 characters or fewer.";
            return false;
        }

        foreach (var pair in payload.Resolutions ?? [])
        {
            if (pair is null)
                continue;

            var widthBlank = pair.Width is null or 0;
            var heightBlank = pair.Height is null or 0;
            if (widthBlank && heightBlank)
                continue;

            if (pair.Width is not > 0 || pair.Height is not > 0)
            {
                error = "Each preferred resolution needs both a width and a height.";
                return false;
            }

            if (pair.Width > DimensionLimit || pair.Height > DimensionLimit)
            {
                error = "Width and height must be 16384 or less.";
                return false;
            }

            resolutions.Add(new ModelResolution(pair.Width.Value, pair.Height.Value));
        }

        if (resolutions.Count > ResolutionLimit)
        {
            error = "A model can have at most 24 preferred resolutions.";
            return false;
        }

        return true;
    }

    private async Task<int> CountUsesAsync(string uniqueName, CancellationToken cancellationToken)
    {
        var name = uniqueName.Trim();
        if (name.Length == 0)
            return 0;

        var total = 0;
        await _database.ForEachFileBodyAsync((id, content) =>
        {
            if (UsesName(_metadata.Checkpoints(id, content), checkpoint => checkpoint.CkptName, name)
                || UsesName(_metadata.DiffusionModels(id, content), model => model.Name, name))
                total++;
        }, cancellationToken);
        return total;
    }

    private static bool UsesName<T>(IReadOnlyList<T> items, Func<T, string?> read, string name)
    {
        foreach (var item in items)
        {
            var value = read(item);
            if (value is not null && string.Equals(value, name, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private async Task<ModelCardView?> ModelNeighborAsync(long? id, CancellationToken cancellationToken)
    {
        if (id is not long modelId)
            return null;

        var record = await _database.ReadModelAsync(modelId, null, cancellationToken);
        if (record is null)
            return null;

        var cards = await WithThumbnailsAsync([record], cancellationToken);
        return cards[0];
    }

    private async Task<ModelCardView[]> WithThumbnailsAsync(IReadOnlyList<ModelRecord> items, CancellationToken cancellationToken)
    {
        foreach (var item in items)
        {
            if (item.Thumbnail is not { Length: > 0 } || string.IsNullOrWhiteSpace(item.ThumbnailContentType))
                continue;
            if (_thumbnails.TryGet(item.Id, out _))
                continue;

            await _thumbnails.EnsureAsync(item.Id, item.ThumbnailContentType, item.Thumbnail, cancellationToken);
        }

        var cards = new ModelCardView[items.Count];
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            string? thumbnail = null;
            if (_thumbnails.TryGet(item.Id, out var jpeg))
                thumbnail = "data:image/jpeg;base64," + Convert.ToBase64String(jpeg);

            cards[index] = new ModelCardView(
                item.Id,
                item.DisplayName,
                item.Filename,
                item.BaseModel,
                item.DownloadUrl,
                item.Comment,
                item.Resolutions.Select(pair => new ResolutionView(pair.Width, pair.Height)).ToArray(),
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

    public sealed class ModelPayload
    {
        public string? DisplayName { get; set; }

        public string? Filename { get; set; }

        public string? BaseModel { get; set; }

        public string? DownloadUrl { get; set; }

        public string? ImageUrl { get; set; }

        public string? Comment { get; set; }

        public string? VersionName { get; set; }

        public long? CivitaiVersionId { get; set; }

        public bool Nsfw { get; set; }

        public List<ResolutionPayload>? Resolutions { get; set; }
    }

    public sealed class ResolutionPayload
    {
        public int? Width { get; set; }

        public int? Height { get; set; }
    }

    private readonly record struct ThumbnailRead(byte[]? Content, string? ContentType, string? Error);

    private readonly record struct ModelWrite(ModelPayload? Payload, byte[]? Thumbnail, string? ContentType, string? Error);

    private sealed record ResolutionView(int Width, int Height);

    private sealed record ModelCardView(
        long Id,
        string DisplayName,
        string Filename,
        string BaseModel,
        string DownloadUrl,
        string Comment,
        IReadOnlyList<ResolutionView> Resolutions,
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
