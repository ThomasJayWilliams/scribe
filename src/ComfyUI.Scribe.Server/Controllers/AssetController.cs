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

        [HttpPut]
        [Route("preview")]
        public async Task<IActionResult> PreviewAsset(IFormFile asset, CancellationToken cancellationToken)
        {
            return Ok(await _queries.PreviewAssetAsync(asset, cancellationToken));
        }

        [HttpPost]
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
    }
}
