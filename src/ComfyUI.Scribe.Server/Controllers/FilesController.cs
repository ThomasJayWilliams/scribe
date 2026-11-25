using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ComfyUI.Scribe.Server.Data;
using ComfyUI.Scribe.Server.Media;
using ComfyUI.Scribe.Server.Models;
using ComfyUI.Scribe.Server.Storage;
using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server.Controllers;

[ApiController]
[Route("api/files")]
public sealed class FilesController : ControllerBase
{
    public const long MaxUploadBytes = 1024L * 1024L * 1024L;

    private const int CommentLimit = 20000;

    private static readonly JsonSerializerOptions PayloadJson = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ScribeDatabase _database;
    private readonly ImageThumbnails _thumbnails;
    private readonly ComfyMetadata _metadata;
    private readonly ExifTool _exifTool;
    private readonly SeaweedStore _store;

    public FilesController(ScribeDatabase database, ImageThumbnails thumbnails, ComfyMetadata metadata, ExifTool exifTool, SeaweedStore store)
    {
        _database = database;
        _thumbnails = thumbnails;
        _metadata = metadata;
        _exifTool = exifTool;
        _store = store;
    }

    [HttpPost]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Post(CancellationToken cancellationToken)
    {
        if (!Request.HasFormContentType)
            return BadRequest(new { error = "Send the file and JSON payload as multipart form data." });

        var form = await Request.ReadFormAsync(cancellationToken);
        var referenceFiles = form.Files.GetFiles("reference");
        var file = form.Files.GetFile("file");
        if (file is null && referenceFiles.Count == 0 && form.Files.Count == 1)
            file = form.Files[0];
        if (file is null)
            return BadRequest(new { error = "Send one file." });
        if (form.Files.Count != 1 + referenceFiles.Count)
            return BadRequest(new { error = "Send the video and its reference images only." });

        if (!form.TryGetValue("payload", out var payloadValues) || payloadValues.Count != 1)
            return BadRequest(new { error = "Send one JSON payload." });

        FileWrite? payload;
        try
        {
            payload = JsonSerializer.Deserialize<FileWrite>(payloadValues.ToString(), PayloadJson);
        }
        catch (JsonException)
        {
            return BadRequest(new { error = "Payload must be JSON." });
        }

        if (payload is null)
            return BadRequest(new { error = "Payload must be a JSON object." });

        var comment = payload.Comment?.Trim() ?? "";
        if (comment.Length > CommentLimit)
            return BadRequest(new { error = "Comment must be 20000 characters or fewer." });

        if (!TagRequests.TryPrepare(payload.Tags, out var tags, out var tagError))
            return BadRequest(new { error = tagError });

        var requested = payload.References ?? [];
        if (file.Length == 0)
            return BadRequest(new { error = "The file is empty." });

        var content = await ReadUploadAsync(file, cancellationToken);
        if (content.Length == 0)
            return BadRequest(new { error = "The file is empty." });

        var contentType = MediaType(file.ContentType);
        if (!MediaInspector.IsImageOrVideo(contentType, content))
            return StatusCode(StatusCodes.Status415UnsupportedMediaType, new { error = "Only images and videos are accepted." });

        var isVideo = contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase);
        if (requested.Count > 0 && !isVideo)
            return BadRequest(new { error = "References can only be added to a video." });

        var built = await ReadPendingReferencesAsync(requested, referenceFiles, cancellationToken);
        if (built.Error is not null)
            return built.Error;

        var pending = built.Pending ?? [];
        var totalBytes = content.LongLength + built.Bytes;
        if (totalBytes > MaxUploadBytes)
            return BadRequest(new { error = "The upload is too large." });

        var fileName = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(fileName))
            fileName = "file";

        long fileId;
        try
        {
            fileId = await _database.SaveWithReferencesAsync(
                fileName,
                contentType,
                content,
                payload.Nsfw,
                comment,
                pending,
                cancellationToken);
        }
        catch (VideoReferenceException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
        catch (DuplicateAssetException exception)
        {
            return Duplicate(exception, isVideo);
        }

        await _database.ReplaceFileTagsAsync(fileId, tags, cancellationToken);
        return Created($"/api/files/{fileId}", new { fileId });
    }

    [HttpPost("preview")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Preview([FromQuery] bool hideNsfw, CancellationToken cancellationToken)
    {
        if (!Request.HasFormContentType)
            return BadRequest(new { error = "Send the file as multipart form data." });

        var form = await Request.ReadFormAsync(cancellationToken);
        var file = form.Files.GetFile("file");
        if (file is null && form.Files.Count == 1)
            file = form.Files[0];
        if (file is null || form.Files.Count != 1)
            return BadRequest(new { error = "Send one file." });
        if (file.Length == 0)
            return BadRequest(new { error = "The file is empty." });
        if (file.Length > MaxUploadBytes)
            return BadRequest(new { error = "The upload is too large." });

        var content = await ReadUploadAsync(file, cancellationToken);
        if (content.Length == 0)
            return BadRequest(new { error = "The file is empty." });

        var contentType = MediaType(file.ContentType);
        if (!MediaInspector.IsImageOrVideo(contentType, content))
            return StatusCode(StatusCodes.Status415UnsupportedMediaType, new { error = "Only images and videos are accepted." });

        var isVideo = contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase);
        var parsed = ComfyMetadata.Parse(content);
        int? measuredWidth = null;
        int? measuredHeight = null;
        double? megapixels = null;
        if (MediaInspector.TryGetPixelSize(content, out var parsedWidth, out var parsedHeight))
        {
            measuredWidth = parsedWidth;
            measuredHeight = parsedHeight;
            megapixels = Math.Round(parsedWidth * (double)parsedHeight / 1_000_000d, 3, MidpointRounding.AwayFromZero);
        }

        long? lengthMs = null;
        double? durationSeconds = null;
        if (isVideo && MediaInspector.TryGetDuration(content, out var length))
        {
            lengthMs = (long)Math.Round(length.TotalMilliseconds);
            durationSeconds = Math.Round(length.TotalSeconds, 3, MidpointRounding.AwayFromZero);
        }

        string? uploadedAt = null;
        if (MediaInspector.TryGetCapturedAt(content, out var capturedAt))
            uploadedAt = capturedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

        var loraIds = await _database.LoraIdsByFilenameAsync(hideNsfw, cancellationToken);
        var modelIds = await _database.ModelIdsByFilenameAsync(hideNsfw, cancellationToken);
        var loras = new List<FileLoraView>(parsed.Loras.Count);
        foreach (var use in parsed.Loras)
        {
            long? loraId = loraIds.TryGetValue(use.Name, out var matched) ? matched : null;
            loras.Add(new FileLoraView(use.Name, use.Strength, loraId));
        }

        var samplers = new List<FileSamplerView>(parsed.Samplers.Count);
        foreach (var sampler in parsed.Samplers)
            samplers.Add(new FileSamplerView(sampler.SamplerName, sampler.Scheduler, sampler.Cfg, sampler.Seed, sampler.Steps));

        var checkpoints = new List<FileModelUseView>(parsed.Checkpoints.Count);
        foreach (var checkpoint in parsed.Checkpoints)
            checkpoints.Add(ToModelUse(checkpoint.CkptName, modelIds));

        var diffusionModels = new List<FileModelUseView>(parsed.DiffusionModels.Count);
        foreach (var diffusion in parsed.DiffusionModels)
            diffusionModels.Add(ToModelUse(diffusion.Name, modelIds));

        var clipLayers = new List<FileClipLayerView>(parsed.ClipLayers.Count);
        foreach (var layer in parsed.ClipLayers)
            clipLayers.Add(new FileClipLayerView(layer.StopAtClipLayer));

        return Ok(new FilePreviewView(
            DisplayFileName(file.FileName),
            parsed.Prompts.Positive,
            parsed.Prompts.Negative,
            measuredWidth,
            measuredHeight,
            megapixels,
            lengthMs,
            durationSeconds,
            uploadedAt,
            content.LongLength,
            isVideo ? "video" : "image",
            contentType,
            MediaInspector.GetFileType(content) ?? FileTypeLabel(contentType),
            loras,
            samplers,
            checkpoints,
            diffusionModels,
            clipLayers,
            parsed.HasWorkflow,
            ComfyMetadata.HasComfyMetadata(content)));
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] string? search,
        [FromQuery] string? type,
        [FromQuery] int? width,
        [FromQuery] int? height,
        [FromQuery] string? lora,
        [FromQuery] string? model,
        [FromQuery] string? tag,
        [FromQuery] bool hideNsfw,
        [FromQuery] int? page,
        CancellationToken cancellationToken)
    {
        if (TryReadFileList(search, type, width, height, lora, model, tag, out var fileType, out var prompt, out var loraName, out var modelName, out var tagName) is { } rejected)
            return rejected;

        var result = await _database.ListAsync(
            fileType,
            prompt,
            width,
            height,
            loraName,
            modelName,
            tagName,
            hideNsfw,
            page ?? 1,
            cancellationToken);
        var loraIds = await _database.LoraIdsByFilenameAsync(hideNsfw, cancellationToken);
        var modelIds = await _database.ModelIdsByFilenameAsync(hideNsfw, cancellationToken);
        var items = await WithThumbnailsAsync(result.Items, loraIds, modelIds, hideNsfw, cancellationToken);
        return Ok(new { items, page = result.Page, pageSize = result.PageSize, total = result.Total });
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id, [FromQuery] bool hideNsfw, CancellationToken cancellationToken)
    {
        if (hideNsfw && await _database.IsNsfwAsync("Files", id, cancellationToken))
            return NotFound();

        var card = await _database.FindCardAsync(id, cancellationToken);
        if (card is null)
            return NotFound();

        var loraIds = await _database.LoraIdsByFilenameAsync(hideNsfw, cancellationToken);
        var modelIds = await _database.ModelIdsByFilenameAsync(hideNsfw, cancellationToken);
        var items = await WithThumbnailsAsync([card], loraIds, modelIds, hideNsfw, cancellationToken);
        return Ok(items[0]);
    }

    [HttpGet("{id:long}/place")]
    public async Task<IActionResult> Place(
        long id,
        [FromQuery] string? search,
        [FromQuery] string? type,
        [FromQuery] int? width,
        [FromQuery] int? height,
        [FromQuery] string? lora,
        [FromQuery] string? model,
        [FromQuery] string? tag,
        [FromQuery] bool hideNsfw,
        CancellationToken cancellationToken)
    {
        if (TryReadFileList(search, type, width, height, lora, model, tag, out var fileType, out var prompt, out var loraName, out var modelName, out var tagName) is { } rejected)
            return rejected;

        var place = await _database.PlaceFileAsync(id, fileType, prompt, width, height, loraName, modelName, tagName, hideNsfw, cancellationToken);
        if (place is null)
            return NotFound();

        FileCardView? previous = null;
        FileCardView? next = null;
        if (place.Index is not null)
            (previous, next) = await NeighborFilesAsync(place, hideNsfw, cancellationToken);

        return Ok(new { index = place.Index, total = place.Total, previous, next });
    }

    [HttpGet("{id:long}/content")]
    public async Task<IActionResult> GetContent(long id, [FromQuery] bool hideNsfw, CancellationToken cancellationToken)
    {
        if (hideNsfw && await _database.IsNsfwAsync("Files", id, cancellationToken))
            return NotFound();

        var located = await _database.LocateFileAsync(id, cancellationToken);
        if (located is null)
            return NotFound();

        if (located.VolumeFid is null)
        {
            await _thumbnails.EnsureAsync(id, located.ContentType, located.Content ?? [], cancellationToken);
            Response.Headers.CacheControl = "private, no-store";
            var result = File(located.Content ?? [], located.ContentType);
            result.EnableRangeProcessing = true;
            return result;
        }

        if (!_thumbnails.TryGet(id, out _))
        {
            var file = await _database.ReadFileAsync(id, cancellationToken);
            if (file is not null)
                await _thumbnails.EnsureAsync(id, file.ContentType, file.Content, cancellationToken);
        }

        return new VolumeFileResult(_store, located.VolumeFid, located.ContentType, null);
    }

    [HttpGet("{id:long}/download")]
    public async Task<IActionResult> Download(long id, CancellationToken cancellationToken)
    {
        var located = await _database.LocateFileAsync(id, cancellationToken);
        if (located is null)
            return NotFound();

        if (located.VolumeFid is null)
        {
            Response.Headers.CacheControl = "private, no-store";
            return File(located.Content ?? [], located.ContentType, DownloadName(located.FileName));
        }

        return new VolumeFileResult(_store, located.VolumeFid, located.ContentType, DownloadName(located.FileName));
    }

    [HttpGet("{id:long}/workflow")]
    public async Task<IActionResult> GetWorkflow(long id, CancellationToken cancellationToken)
    {
        var file = await _database.ReadFileAsync(id, cancellationToken);
        if (file is null)
            return NotFound();

        var workflow = ComfyMetadata.Workflow(file.Content);
        if (workflow is null)
            return NotFound();

        Response.Headers.CacheControl = "private, no-store";
        return Content(workflow, "application/json; charset=utf-8");
    }

    [HttpGet("{id:long}/publish")]
    public async Task<IActionResult> Publish(long id, CancellationToken cancellationToken)
    {
        var file = await _database.ReadFileAsync(id, cancellationToken);
        if (file is null)
            return NotFound();

        byte[] cleaned;
        try
        {
            cleaned = await _exifTool.StripAllAsync(file.Content, file.ContentType, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "The asset could not be published." });
        }

        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.ContentDisposition = "attachment";
        return File(cleaned, file.ContentType);
    }

    [HttpPost("batch/download")]
    public async Task<IActionResult> BatchDownload([FromBody] BatchIdsBody? body, CancellationToken cancellationToken)
    {
        if (!BatchArchive.TryNormalize(body?.Ids, out var ids, out var error))
            return BadRequest(new { error });

        foreach (var id in ids)
        {
            if (await _database.LocateFileAsync(id, cancellationToken) is null)
                return NotFound(new { error = "The asset could not be downloaded.", fileId = id });
        }

        BatchArchive.Prepare(Response, "scribe-download.zip");
        await using var archive = BatchArchive.Open(Response.Body);
        foreach (var id in ids)
        {
            StoredFile? file;
            try
            {
                file = await _database.ReadFileAsync(id, cancellationToken);
            }
            catch (VolumeStorageException exception)
            {
                if (Response.HasStarted)
                    throw;

                return StatusCode(exception.StatusCode, new { error = exception.Message, fileId = id });
            }

            if (file is null)
            {
                if (Response.HasStarted)
                    throw new InvalidOperationException("The asset could not be downloaded.");

                return NotFound(new { error = "The asset could not be downloaded.", fileId = id });
            }

            await archive.AddAsync(file.FileName, file.Content, cancellationToken);
        }

        await archive.FinishAsync(cancellationToken);
        return new EmptyResult();
    }

    [HttpPost("batch/publish")]
    public async Task<IActionResult> BatchPublish([FromBody] BatchIdsBody? body, CancellationToken cancellationToken)
    {
        if (!BatchArchive.TryNormalize(body?.Ids, out var ids, out var error))
            return BadRequest(new { error });

        var folder = Path.Combine(Path.GetTempPath(), "comfyui-scribe-batch", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var staged = new List<StagedPublish>(ids.Count);
        try
        {
            foreach (var id in ids)
            {
                StoredFile? file;
                try
                {
                    file = await _database.ReadFileAsync(id, cancellationToken);
                }
                catch (VolumeStorageException exception)
                {
                    return StatusCode(exception.StatusCode, new { error = exception.Message, fileId = id });
                }

                if (file is null)
                    return NotFound(new { error = "The asset could not be published.", fileId = id });

                byte[] cleaned;
                try
                {
                    cleaned = await _exifTool.StripAllAsync(file.Content, file.ContentType, cancellationToken);
                }
                catch (InvalidOperationException)
                {
                    return StatusCode(StatusCodes.Status500InternalServerError, new { error = "The asset could not be published.", fileId = id });
                }

                var path = Path.Combine(folder, staged.Count.ToString(CultureInfo.InvariantCulture) + ".bin");
                await System.IO.File.WriteAllBytesAsync(path, cleaned, cancellationToken);
                staged.Add(new StagedPublish(file.FileName, path, cleaned.LongLength, BatchArchive.Checksum(cleaned)));
            }

            BatchArchive.Prepare(Response, "scribe-publish.zip");
            await using var archive = BatchArchive.Open(Response.Body);
            foreach (var item in staged)
                await archive.AddFileAsync(item.FileName, item.Path, item.Size, item.Crc, cancellationToken);

            await archive.FinishAsync(cancellationToken);
            return new EmptyResult();
        }
        finally
        {
            try
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    [HttpPut("{id:long}")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> Put(long id, CancellationToken cancellationToken)
    {
        FileWrite? payload;
        IReadOnlyList<IFormFile> referenceFiles;
        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(cancellationToken);
            referenceFiles = form.Files.GetFiles("reference");
            if (form.Files.Count != referenceFiles.Count)
                return BadRequest(new { error = "Send reference images only." });

            if (!form.TryGetValue("payload", out var payloadValues) || payloadValues.Count != 1)
                return BadRequest(new { error = "Send one JSON payload." });

            try
            {
                payload = JsonSerializer.Deserialize<FileWrite>(payloadValues.ToString(), PayloadJson);
            }
            catch (JsonException)
            {
                return BadRequest(new { error = "Payload must be JSON." });
            }
        }
        else
        {
            referenceFiles = [];
            try
            {
                payload = await JsonSerializer.DeserializeAsync<FileWrite>(Request.Body, PayloadJson, cancellationToken);
            }
            catch (JsonException)
            {
                return BadRequest(new { error = "Payload must be JSON." });
            }
        }

        if (payload is null)
            return BadRequest(new { error = "Payload must be a JSON object." });

        var comment = payload.Comment?.Trim() ?? "";
        if (comment.Length > CommentLimit)
            return BadRequest(new { error = "Comment must be 20000 characters or fewer." });

        if (!TagRequests.TryPrepare(payload.Tags, out var tags, out var tagError))
            return BadRequest(new { error = tagError });

        var built = await ReadPendingReferencesAsync(payload.References, referenceFiles, cancellationToken);
        if (built.Error is not null)
            return built.Error;

        if (built.Bytes > MaxUploadBytes)
            return BadRequest(new { error = "The upload is too large." });

        bool updated;
        try
        {
            updated = await _database.UpdateFileAsync(id, payload.Nsfw, comment, built.Pending, cancellationToken);
        }
        catch (VideoReferenceException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
        catch (DuplicateAssetException exception)
        {
            return Duplicate(exception, video: false);
        }

        if (!updated)
            return NotFound();

        await _database.ReplaceFileTagsAsync(id, tags, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        var deleted = await _database.DeleteAsync(id, cancellationToken);
        if (!deleted)
            return NotFound();

        _thumbnails.Forget(id);
        _metadata.Forget(id);
        return NoContent();
    }

    private IActionResult? TryReadFileList(
        string? search,
        string? type,
        int? width,
        int? height,
        string? lora,
        string? model,
        string? tag,
        out string? fileType,
        out string? prompt,
        out string? loraName,
        out string? modelName,
        out string? tagName)
    {
        fileType = null;
        prompt = null;
        loraName = null;
        modelName = null;
        tagName = null;

        if (search is { Length: > 500 })
            return BadRequest(new { error = "Search is too long." });

        if (lora is { Length: > 500 })
            return BadRequest(new { error = "LoRA filter is too long." });

        if (model is { Length: > 500 })
            return BadRequest(new { error = "Model filter is too long." });

        if (tag is { Length: > TagRules.MaxLength })
            return BadRequest(new { error = "Tag filter is too long." });

        if (tag is { Length: < TagRules.MinLength })
            return BadRequest(new { error = "Tag filter is too short." });

        if (!string.IsNullOrWhiteSpace(type) && type is not ("image" or "video"))
            return BadRequest(new { error = "Type must be image or video." });

        if (width is <= 0)
            return BadRequest(new { error = "Width must be a positive whole number." });

        if (height is <= 0)
            return BadRequest(new { error = "Height must be a positive whole number." });

        fileType = string.IsNullOrWhiteSpace(type) ? null : type;
        prompt = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        loraName = string.IsNullOrWhiteSpace(lora) ? null : lora.Trim();
        modelName = string.IsNullOrWhiteSpace(model) ? null : model.Trim();
        tagName = string.IsNullOrWhiteSpace(tag) ? null : tag.Trim();
        return null;
    }

    private async Task<(FileCardView? Previous, FileCardView? Next)> NeighborFilesAsync(NeighborPlace place, bool hideNsfw, CancellationToken cancellationToken)
    {
        var previousRecord = place.PreviousId is long previousId
            ? await _database.FindCardAsync(previousId, cancellationToken)
            : null;
        var nextRecord = place.NextId is long nextId
            ? await _database.FindCardAsync(nextId, cancellationToken)
            : null;
        var records = new List<FileCardRecord>();
        if (previousRecord is not null)
            records.Add(previousRecord);
        if (nextRecord is not null)
            records.Add(nextRecord);
        if (records.Count == 0)
            return (null, null);

        var loraIds = await _database.LoraIdsByFilenameAsync(hideNsfw, cancellationToken);
        var modelIds = await _database.ModelIdsByFilenameAsync(hideNsfw, cancellationToken);
        var views = await WithThumbnailsAsync(records, loraIds, modelIds, hideNsfw, cancellationToken);
        var cursor = 0;
        var previous = previousRecord is null ? null : views[cursor++];
        var next = nextRecord is null ? null : views[cursor];
        return (previous, next);
    }

    private async Task<FileCardView[]> WithThumbnailsAsync(
        IReadOnlyList<FileCardRecord> items,
        IReadOnlyDictionary<string, long> loraIds,
        IReadOnlyDictionary<string, long> modelIds,
        bool hideNsfw,
        CancellationToken cancellationToken)
    {
        var ids = new long[items.Count];
        var videoIds = new List<long>();
        for (var index = 0; index < items.Count; index++)
        {
            ids[index] = items[index].Id;
            if (items[index].Type == "video")
                videoIds.Add(items[index].Id);
        }

        var referenceMap = await _database.ListVideoReferencesAsync(videoIds, hideNsfw, cancellationToken);
        var referencedByMap = await _database.ListReferencedByAsync(ids, hideNsfw, cancellationToken);
        var tagMap = await _database.ListFileTagsAsync(ids, cancellationToken);

        IReadOnlyDictionary<long, StoredFile> files = ids.Length == 0
            ? new Dictionary<long, StoredFile>()
            : await _database.ReadFilesAsync(ids, cancellationToken);

        var cards = new FileCardView[items.Count];
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            int? measuredWidth = null;
            int? measuredHeight = null;
            double? megapixels = null;
            long? lengthMs = null;
            double? durationSeconds = null;
            string? sniffedType = null;
            string? uploadedAt = null;
            var loras = new List<FileLoraView>();
            var samplers = new List<FileSamplerView>();
            var checkpoints = new List<FileModelUseView>();
            var diffusionModels = new List<FileModelUseView>();
            var clipLayers = new List<FileClipLayerView>();
            var hasWorkflow = false;
            var hasComfy = false;
            if (files.TryGetValue(item.Id, out var file))
            {
                if (item.Type is "image" or "video" && !_thumbnails.TryGet(item.Id, out _))
                    await _thumbnails.EnsureAsync(item.Id, file.ContentType, file.Content, cancellationToken);

                _metadata.ReadAndRemember(item.Id, file.Content);
                if (MediaInspector.TryGetPixelSize(file.Content, out var parsedWidth, out var parsedHeight))
                {
                    measuredWidth = parsedWidth;
                    measuredHeight = parsedHeight;
                    megapixels = Math.Round(parsedWidth * (double)parsedHeight / 1_000_000d, 3, MidpointRounding.AwayFromZero);
                }

                sniffedType = MediaInspector.GetFileType(file.Content);
                if (item.Type == "video" && MediaInspector.TryGetDuration(file.Content, out var length))
                {
                    lengthMs = (long)Math.Round(length.TotalMilliseconds);
                    durationSeconds = Math.Round(length.TotalSeconds, 3, MidpointRounding.AwayFromZero);
                }

                if (MediaInspector.TryGetCapturedAt(file.Content, out var capturedAt))
                    uploadedAt = capturedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

                foreach (var use in _metadata.Uses(item.Id, file.Content))
                {
                    long? loraId = loraIds.TryGetValue(use.Name, out var matched) ? matched : null;
                    loras.Add(new FileLoraView(use.Name, use.Strength, loraId));
                }

                foreach (var sampler in _metadata.Samplers(item.Id, file.Content))
                    samplers.Add(new FileSamplerView(sampler.SamplerName, sampler.Scheduler, sampler.Cfg, sampler.Seed, sampler.Steps));

                foreach (var checkpoint in _metadata.Checkpoints(item.Id, file.Content))
                    checkpoints.Add(ToModelUse(checkpoint.CkptName, modelIds));

                foreach (var diffusion in _metadata.DiffusionModels(item.Id, file.Content))
                    diffusionModels.Add(ToModelUse(diffusion.Name, modelIds));

                foreach (var layer in _metadata.ClipLayers(item.Id, file.Content))
                    clipLayers.Add(new FileClipLayerView(layer.StopAtClipLayer));

                hasWorkflow = _metadata.HasWorkflow(item.Id, file.Content);
                hasComfy = ComfyMetadata.HasComfyMetadata(file.Content);
            }

            string? thumbnail = null;
            if (_thumbnails.TryGet(item.Id, out var jpeg))
                thumbnail = "data:image/jpeg;base64," + Convert.ToBase64String(jpeg);

            string? positive = null;
            string? negative = null;
            if (_metadata.TryGet(item.Id, out var prompts))
            {
                positive = prompts.Positive;
                negative = prompts.Negative;
            }

            var contentType = file is not null
                ? file.ContentType
                : item.Type == "video" ? "video/mp4" : "image/jpeg";

            IReadOnlyList<FileReferenceView>? references = null;
            if (item.Type == "video" && referenceMap.TryGetValue(item.Id, out var links) && links.Count > 0)
            {
                var views = new FileReferenceView[links.Count];
                for (var linkIndex = 0; linkIndex < links.Count; linkIndex++)
                {
                    var link = links[linkIndex];
                    var referenceThumbnail = await ThumbnailDataUrlAsync(link.ImageId, cancellationToken);
                    views[linkIndex] = new FileReferenceView(
                        link.ImageId,
                        DisplayFileName(link.FileName),
                        link.Role,
                        link.Nsfw,
                        referenceThumbnail);
                }

                references = views;
            }

            IReadOnlyList<FileReferencedByView>? referencedBy = null;
            if (referencedByMap.TryGetValue(item.Id, out var referrers) && referrers.Count > 0)
            {
                var views = new FileReferencedByView[referrers.Count];
                for (var linkIndex = 0; linkIndex < referrers.Count; linkIndex++)
                {
                    var link = referrers[linkIndex];
                    views[linkIndex] = new FileReferencedByView(link.AssetId, DisplayFileName(link.FileName), link.Type, link.Role);
                }

                referencedBy = views;
            }

            cards[index] = new FileCardView(
                item.Id,
                DisplayFileName(file?.FileName),
                positive,
                negative,
                item.Comment,
                measuredWidth,
                measuredHeight,
                megapixels,
                lengthMs,
                durationSeconds,
                uploadedAt,
                item.Size,
                item.Nsfw,
                item.Type,
                contentType,
                sniffedType ?? FileTypeLabel(contentType),
                thumbnail,
                loras,
                samplers,
                checkpoints,
                diffusionModels,
                clipLayers,
                hasWorkflow,
                hasComfy,
                references,
                referencedBy,
                TagRequests.ToViews(tagMap, item.Id));
        }

        return cards;
    }

    public sealed class FileWrite
    {
        public bool Nsfw { get; set; }

        public string? Comment { get; set; }

        public List<TagWrite>? Tags { get; set; }

        public List<FileReferenceWrite>? References { get; set; }
    }

    public sealed class FileReferenceWrite
    {
        public string? Source { get; set; }

        public long ImageId { get; set; }

        public VideoReferenceRole Role { get; set; }
    }

    private async Task<(List<PendingVideoReference>? Pending, long Bytes, IActionResult? Error)> ReadPendingReferencesAsync(
        IReadOnlyList<FileReferenceWrite>? requested,
        IReadOnlyList<IFormFile> referenceFiles,
        CancellationToken cancellationToken)
    {
        if (requested is null)
            return (null, 0, null);

        var fileSources = 0;
        foreach (var reference in requested)
        {
            if (reference is null)
                return (null, 0, BadRequest(new { error = "Each reference must be an object." }));
            if (string.Equals(reference.Source, "file", StringComparison.OrdinalIgnoreCase))
                fileSources++;
        }

        if (referenceFiles.Count != fileSources)
            return (null, 0, BadRequest(new { error = "Each uploaded reference needs one image file." }));

        var pending = new List<PendingVideoReference>(requested.Count);
        var fileIndex = 0;
        long bytes = 0;
        foreach (var reference in requested)
        {
            if (!Enum.IsDefined(reference.Role))
                return (null, 0, BadRequest(new { error = "Reference role is not valid." }));

            if (string.Equals(reference.Source, "file", StringComparison.OrdinalIgnoreCase))
            {
                var part = referenceFiles[fileIndex++];
                var content = await ReadUploadAsync(part, cancellationToken);
                if (content.Length == 0)
                    return (null, 0, BadRequest(new { error = "A reference image is empty." }));

                var referenceType = MediaType(part.ContentType);
                if (!MediaInspector.IsImage(referenceType, content))
                    return (null, 0, StatusCode(StatusCodes.Status415UnsupportedMediaType, new { error = "Reference files must be images." }));

                bytes += content.LongLength;
                var referenceName = Path.GetFileName(part.FileName);
                if (string.IsNullOrWhiteSpace(referenceName))
                    referenceName = "image";
                pending.Add(new PendingVideoReference(reference.Role, null, referenceName, referenceType, content));
                continue;
            }

            if (!string.Equals(reference.Source, "asset", StringComparison.OrdinalIgnoreCase))
                return (null, 0, BadRequest(new { error = "A reference must upload a file or select an image." }));
            if (reference.ImageId <= 0)
                return (null, 0, BadRequest(new { error = "A reference must be an existing image." }));

            pending.Add(new PendingVideoReference(reference.Role, reference.ImageId, "", "", null));
        }

        return (pending, bytes, null);
    }

    private async Task<string?> ThumbnailDataUrlAsync(long id, CancellationToken cancellationToken)
    {
        if (!_thumbnails.TryGet(id, out var jpeg))
        {
            var image = await _database.ReadFileAsync(id, cancellationToken);
            if (image is null)
                return null;

            await _thumbnails.EnsureAsync(id, image.ContentType, image.Content, cancellationToken);
            if (!_thumbnails.TryGet(id, out jpeg))
                return null;
        }

        return "data:image/jpeg;base64," + Convert.ToBase64String(jpeg);
    }

    private static async Task<byte[]> ReadUploadAsync(IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    private static ConflictObjectResult Duplicate(DuplicateAssetException exception, bool video)
    {
        var error = exception.IsReference
            ? "A reference image is already in the library."
            : video
                ? "This video is already in the library."
                : "This image is already in the library.";
        return new ConflictObjectResult(new { error, fileId = exception.FileId });
    }

    private static string MediaType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
            return "";

        return contentType.Split(';', 2)[0].Trim();
    }

    private sealed record FileLoraView(string Name, double? Strength, long? LoraId);

    private sealed record FileSamplerView(
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SamplerName,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Scheduler,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Cfg,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Seed,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Steps);

    private static string FileTypeLabel(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
            return "";

        var type = contentType.Split(';', 2)[0].Trim();
        var slash = type.LastIndexOf('/');
        var subtype = slash >= 0 && slash < type.Length - 1 ? type[(slash + 1)..] : type;
        return subtype.Length == 0 ? "" : subtype.ToUpperInvariant();
    }

    private static string DisplayFileName(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
            return "";

        var name = Path.GetFileName(stored.Trim());
        return string.IsNullOrWhiteSpace(name) || name is "." or ".." ? "" : name;
    }

    public sealed class BatchIdsBody
    {
        public long[]? Ids { get; set; }
    }

    private sealed record StagedPublish(string FileName, string Path, long Size, long Crc);

    private static string DownloadName(string stored)
    {
        var name = Path.GetFileName(stored.Trim());
        if (string.IsNullOrWhiteSpace(name) || name is "." or "..")
            return "file";

        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(name.Length);
        foreach (var character in name)
            builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);

        var cleaned = builder.ToString().Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? "file" : cleaned;
    }

    private static FileModelUseView ToModelUse(string? name, IReadOnlyDictionary<string, long> modelIds)
    {
        var trimmed = name?.Trim() ?? "";
        long? modelId = modelIds.TryGetValue(trimmed, out var matched) ? matched : null;
        return new FileModelUseView(trimmed, modelId);
    }

    private sealed record FileModelUseView(string Name, long? ModelId);

    private sealed record FileClipLayerView(
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? StopAtClipLayer);

    private sealed record FileReferenceView(
        long ImageId,
        string FileName,
        VideoReferenceRole Role,
        bool Nsfw,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Thumbnail);

    private sealed record FileReferencedByView(long AssetId, string FileName, string Type, VideoReferenceRole Role);

    private sealed record FileCardView(
        long Id,
        string FileName,
        string? Positive,
        string? Negative,
        string Comment,
        int? Width,
        int? Height,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Megapixels,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? LengthMs,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? DurationSeconds,
        string? UploadedAt,
        long Size,
        bool Nsfw,
        string Type,
        string ContentType,
        string FileType,
        string? Thumbnail,
        IReadOnlyList<FileLoraView> Loras,
        IReadOnlyList<FileSamplerView> Samplers,
        IReadOnlyList<FileModelUseView> Checkpoints,
        IReadOnlyList<FileModelUseView> DiffusionModels,
        IReadOnlyList<FileClipLayerView> ClipLayers,
        bool HasWorkflow,
        bool HasComfy,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<FileReferenceView>? References,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<FileReferencedByView>? ReferencedBy,
        IReadOnlyList<TagView> Tags);

    private sealed record FilePreviewView(
        string FileName,
        string? Positive,
        string? Negative,
        int? Width,
        int? Height,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Megapixels,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? LengthMs,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? DurationSeconds,
        string? UploadedAt,
        long Size,
        string Type,
        string ContentType,
        string FileType,
        IReadOnlyList<FileLoraView> Loras,
        IReadOnlyList<FileSamplerView> Samplers,
        IReadOnlyList<FileModelUseView> Checkpoints,
        IReadOnlyList<FileModelUseView> DiffusionModels,
        IReadOnlyList<FileClipLayerView> ClipLayers,
        bool HasWorkflow,
        bool HasComfy);
}
