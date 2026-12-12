using Microsoft.AspNetCore.Mvc;

namespace Scribe.Server
{
    [ApiController]
    [Route("api/models")]
    public sealed class ModelsController : ControllerBase
    {
        private readonly ModelCommands _commands;
        private readonly ModelQueries _queries;
        private readonly CivitAiImportService _civitAiImport;

        public ModelsController(
            ModelCommands commands,
            ModelQueries queries,
            CivitAiImportService civitAiImport)
        {
            _commands = commands;
            _queries = queries;
            _civitAiImport = civitAiImport;
        }

        [HttpGet]
        [ProducesResponseType(typeof(PagedResponse<ModelShortViewModel>), StatusCodes.Status200OK)]
        public async Task<IActionResult> ListAsync(
            [FromQuery] string? search,
            [FromQuery] bool hideNSFW,
            [FromQuery] long? tagId,
            [FromQuery] int? pageSize,
            [FromQuery] int? pageNumber,
            CancellationToken cancellationToken)
        {
            var request = new ModelListRequest
            {
                Search = search,
                HideNSFW = hideNSFW,
                TagId = tagId is > 0 ? tagId : null,
                PageSize = pageSize is > 0 ? pageSize.Value : 50,
                PageNumber = pageNumber is > 0 ? pageNumber.Value : 1
            };
            return Ok(await _queries.ListAsync(request, cancellationToken));
        }

        [HttpGet("{id:long}")]
        [ProducesResponseType(typeof(ModelViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetByIdAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            return Ok(await _queries.GetByIdAsync(id, cancellationToken));
        }

        /// <summary>
        /// Resolve ModelVersions by Filename (for Asset Links “Used models”).
        /// Body: <c>{ "filenames": ["foo.safetensors", ...] }</c> — paths OK; basenames matched.
        /// </summary>
        [HttpPost("by-filenames")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(IReadOnlyList<ModelFilenameMatchViewModel>), StatusCodes.Status200OK)]
        public async Task<IActionResult> FindByFilenamesAsync(
            [FromBody] ModelFilenamesRequest? request,
            CancellationToken cancellationToken)
        {
            return Ok(await _queries.FindByFilenamesAsync(request?.Filenames, cancellationToken));
        }

        [HttpPost]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ModelViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateAsync(
            [FromBody] ModelCreateRequest request,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.CreateAsync(request, cancellationToken));
        }

        /// <summary>
        /// Fetch a CivitAI model (all versions) from a civitai.com / civitai.red URL and add it
        /// to the library. No preview/confirm. With a stored API key, requests go to civitai.red.
        /// </summary>
        [HttpPost("from-civitai")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ModelViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> ImportFromCivitAiAsync(
            [FromBody] ModelFromCivitAiRequest? request,
            CancellationToken cancellationToken)
        {
            return Ok(await _civitAiImport.ImportFromUrlAsync(request?.Url, cancellationToken));
        }

        [HttpPut("{id:long}")]
        [Consumes("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> UpdateAsync(
            [FromRoute] long id,
            [FromBody] ModelUpdateRequest request,
            CancellationToken cancellationToken)
        {
            await _commands.UpdateAsync(id, request, cancellationToken);
            return Ok();
        }

        [HttpDelete("{id:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> DeleteAsync(
            [FromRoute] long id,
            CancellationToken cancellationToken)
        {
            await _commands.DeleteAsync(id, cancellationToken);
            return NoContent();
        }

        [HttpDelete]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> DeleteBatchAsync(
            [FromQuery] long[] ids,
            CancellationToken cancellationToken)
        {
            await _commands.DeleteBatchAsync(ids ?? [], cancellationToken);
            return NoContent();
        }

        [HttpGet("{modelId:long}/versions/{versionId:long}")]
        [ProducesResponseType(typeof(ModelVersionViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetVersionAsync(
            [FromRoute] long modelId,
            [FromRoute] long versionId,
            CancellationToken cancellationToken)
        {
            return Ok(await _queries.GetVersionAsync(modelId, versionId, cancellationToken));
        }

        [HttpPost("{modelId:long}/versions")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ModelVersionViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> CreateVersionAsync(
            [FromRoute] long modelId,
            [FromBody] ModelVersionCreateRequest request,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.CreateVersionAsync(modelId, request, cancellationToken));
        }

        [HttpPut("{modelId:long}/versions/{versionId:long}")]
        [Consumes("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> UpdateVersionAsync(
            [FromRoute] long modelId,
            [FromRoute] long versionId,
            [FromBody] ModelVersionUpdateRequest request,
            CancellationToken cancellationToken)
        {
            await _commands.UpdateVersionAsync(modelId, versionId, request, cancellationToken);
            return Ok();
        }

        [HttpDelete("{modelId:long}/versions/{versionId:long}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> DeleteVersionAsync(
            [FromRoute] long modelId,
            [FromRoute] long versionId,
            CancellationToken cancellationToken)
        {
            await _commands.DeleteVersionAsync(modelId, versionId, cancellationToken);
            return NoContent();
        }

        /// <summary>
        /// Upload a full preview image for a version (stores image + generated WebP thumbnail).
        /// </summary>
        [HttpPost("{modelId:long}/versions/{versionId:long}/image")]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(typeof(ModelVersionViewModel), StatusCodes.Status200OK)]
        public async Task<IActionResult> UploadImageAsync(
            [FromRoute] long modelId,
            [FromRoute] long versionId,
            [FromForm] IFormFile? file,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.UploadVersionImageAsync(
                modelId, versionId, file, cancellationToken));
        }

        /// <summary>Legacy alias for <see cref="UploadImageAsync"/>.</summary>
        [HttpPost("{modelId:long}/versions/{versionId:long}/thumbnail")]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(typeof(ModelVersionViewModel), StatusCodes.Status200OK)]
        public Task<IActionResult> UploadThumbnailAsync(
            [FromRoute] long modelId,
            [FromRoute] long versionId,
            [FromForm] IFormFile? file,
            CancellationToken cancellationToken)
            => UploadImageAsync(modelId, versionId, file, cancellationToken);

        /// <summary>Documented CivitAI ModelType enum values accepted by Scribe.</summary>
        [HttpGet("model-types")]
        [ProducesResponseType(typeof(string[]), StatusCodes.Status200OK)]
        public IActionResult ListModelTypes()
            => Ok(CivitAiModelTypes.All);
    }
}
