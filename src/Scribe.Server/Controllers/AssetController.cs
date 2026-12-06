using System.Text;
using Microsoft.AspNetCore.Mvc;

namespace Scribe.Server
{
    [ApiController]
    [Route("api/assets")]
    public class AssetController : ControllerBase
    {
        private readonly AssetQueries _queries;
        private readonly AssetCommands _commands;

        public AssetController(AssetQueries queries, AssetCommands commands)
        {
            _queries = queries;
            _commands = commands;
        }

        [HttpPut("{id:long}")]
        [Consumes("application/json")]
        public async Task<IActionResult> UpdateAsync(
            [FromRoute] long id,
            [FromBody] AssetUpdateRequest request,
            CancellationToken cancellationToken)
        {
            await _commands.UpdateAssetAsync(id, request, cancellationToken);

            return Ok();
        }

        [HttpPut]
        [Route("preview")]
        public async Task<IActionResult> PreviewAsset(IFormFile asset, CancellationToken cancellationToken)
        {
            return Ok(await _queries.PreviewAssetAsync(asset, cancellationToken));
        }

        /// <summary>
        /// Publish an unsaved preview asset: strip embedded metadata and return cleaned bytes
        /// (same strip path as library Publish; file is not saved).
        /// </summary>
        [HttpPost("preview/publish")]
        [Consumes("multipart/form-data")]
        [Produces("application/octet-stream", "image/jpeg", "image/png", "image/webp", "image/gif", "video/mp4", "video/webm")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> PublishPreviewAsync(
            IFormFile asset,
            CancellationToken cancellationToken)
        {
            if (asset is null || asset.Length <= 0)
            {
                return BadRequest(new JsonError(
                    ErrorCode.FailedToExtractMetadata,
                    "Asset file is required."));
            }

            var published = await _queries.PublishPreviewAsync(asset, cancellationToken);
            Response.Headers.CacheControl = "private, no-store";
            var downloadName = string.IsNullOrWhiteSpace(published.FileName)
                ? "published" + ExiftoolWrapper.ExtensionFor(published.MimeType)
                : published.FileName;
            return File(published.Content, published.MimeType, downloadName);
        }

        /// <summary>
        /// Export Workflow JSON from an unsaved preview upload (Cloud Preview → Export WF).
        /// </summary>
        [HttpPost("preview/workflow")]
        [Consumes("multipart/form-data")]
        [Produces("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> ExportPreviewWorkflowAsync(
            IFormFile asset,
            CancellationToken cancellationToken)
        {
            if (asset is null || asset.Length <= 0)
            {
                return BadRequest(new JsonError(
                    ErrorCode.FailedToExtractMetadata,
                    "Asset file is required."));
            }

            var workflow = await _queries.ExportPreviewWorkflowAsync(asset, cancellationToken);
            Response.Headers.CacheControl = "private, no-store";
            var bytes = Encoding.UTF8.GetBytes(workflow.Json);
            return File(bytes, "application/json; charset=utf-8", workflow.FileName);
        }

        [HttpPost]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(typeof(AssetUploadResult), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(JsonError[]), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> UploadAsset([FromForm] AssetAddRequest request,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.InsertAssetAsync(request, cancellationToken));
        }

        /// <summary>
        /// Upload many assets in one multipart request (chunk of up to 30 files).
        /// Shared Comment/IsNSFW/Tags apply to every file. Returns per-file success/error.
        /// Request body remains capped at <see cref="GeneralConstants.MaxUploadBytes"/> (1 GiB);
        /// clients should chunk by count (20–30) and keep total payload under that limit.
        /// </summary>
        [HttpPost("batch")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(GeneralConstants.MaxUploadBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = GeneralConstants.MaxUploadBytes)]
        [ProducesResponseType(typeof(AssetBatchUploadResult), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(JsonError[]), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> UploadAssetsBatchAsync(
            [FromForm] AssetBatchAddRequest request,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.InsertAssetsBatchAsync(request, cancellationToken));
        }

        [HttpGet]
        public async Task<IActionResult> GetShortAsync(
            [FromQuery] AssetShortGetRequest request,
            CancellationToken cancellationToken)
        {
            return Ok(await _queries.GetShortAssetsAsync(request, cancellationToken));
        }

        [HttpGet("{id:long}")]
        public async Task<IActionResult> GetByIdAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            return Ok(await _queries.GetAssetByIdAsync(id, cancellationToken));
        }

        /// <summary>
        /// ComfyUI AssetNodes only (Compare / lightweight clients). Skips tags and file metadata.
        /// </summary>
        [HttpGet("{id:long}/nodes")]
        [ProducesResponseType(typeof(IReadOnlyList<AssetNodeModel>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(JsonError[]), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetNodesAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Asset id is invalid."));
            }

            return Ok(await _queries.GetAssetNodesAsync(id, cancellationToken));
        }

        /// <summary>
        /// Export ComfyUI workflow JSON from the ExifTool Workflow tag on the stored asset bytes.
        /// </summary>
        [HttpGet("{id:long}/workflow")]
        [Produces("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(JsonError[]), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(JsonError[]), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(JsonError[]), StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> ExportWorkflowAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Asset id is invalid."));
            }

            var workflow = await _queries.ExportWorkflowAsync(id, cancellationToken);

            Response.Headers.CacheControl = "private, no-store";
            var bytes = Encoding.UTF8.GetBytes(workflow.Json);
            return File(bytes, "application/json; charset=utf-8", workflow.FileName);
        }

        /// <summary>
        /// Publish an asset: strip embedded metadata with ExifTool and download the cleaned file bytes.
        /// </summary>
        [HttpGet("{id:long}/publish")]
        [Produces("application/octet-stream", "image/jpeg", "image/png", "image/webp", "image/gif", "video/mp4", "video/webm")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(JsonError[]), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(JsonError[]), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(JsonError[]), StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> PublishAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Asset id is invalid."));
            }

            var published = await _queries.PublishAssetAsync(id, cancellationToken);

            Response.Headers.CacheControl = "private, no-store";
            var downloadName = string.IsNullOrWhiteSpace(published.FileName)
                ? "published" + ExiftoolWrapper.ExtensionFor(published.MimeType)
                : published.FileName;
            return File(published.Content, published.MimeType, downloadName);
        }

        [HttpDelete("{id:long}")]
        public async Task<IActionResult> DeleteAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            if (!CommonValidator.IsIdValid(id))
            {
                return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Asset id is invalid."));
            }

            await _commands.DeleteAssetAsync(id, cancellationToken);

            return NoContent();
        }

        [HttpDelete]
        public async Task<IActionResult> DeleteBatchAsync(
            [FromQuery] long[] ids,
            CancellationToken cancellationToken)
        {
            await _commands.DeleteBatchAssetAsync(ids, cancellationToken);

            return NoContent();
        }
    }
}
