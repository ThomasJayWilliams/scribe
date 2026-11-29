using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server
{
    [ApiController]
    [Route("api/assets")]
    public class AssetController : ControllerBase
    {
        private readonly AssetQueries _queries;

        public AssetController(AssetQueries queries)
        {
            _queries = queries;
        }

        [HttpPut]
        [Route("preview")]
        public async Task<IActionResult> PreviewAsset(IFormFile asset, CancellationToken cancellationToken)
        {
            return Ok(await _queries.PreviewAssetAsync(asset, cancellationToken));
        }
    }
}
