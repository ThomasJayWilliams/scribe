using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server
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

        [HttpPost]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadAsset([FromForm] AssetAddRequest request,
            CancellationToken cancellationToken)
        {
            return Ok(await _commands.InsertAssetAsync(request, cancellationToken));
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
