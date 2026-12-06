using Microsoft.AspNetCore.Mvc;

namespace Scribe.Server;

[ApiController]
[Route("api/tags")]
public sealed class TagsController : ControllerBase
{
    private readonly TagCommands _tagCommands;
    private readonly TagQueries _tagQueries;

    public TagsController(TagCommands tagCommands, TagQueries tagQueries)
    {
        _tagCommands = tagCommands;
        _tagQueries = tagQueries;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] string? search,
        [FromQuery] int? pageSize,
        [FromQuery] int? pageNumber,
        CancellationToken cancellationToken)
    {
        var request = new TagGetRequest
        {
            Name = search,
            PageNumber = pageNumber is > 0 ? pageNumber.Value : 1,
            PageSize = pageSize is > 0 ? pageSize.Value : 50
        };

        var tags = await _tagQueries.GetAsync(request, cancellationToken);

        return Ok(tags);
    }

    [HttpPost]
    [Route("many")]
    public async Task<IActionResult> PostBatch([FromBody] string[] tagNames,
        CancellationToken cancellationToken)
    {
        if (tagNames is null || tagNames.Length == 0)
        {
            throw new ServerException(ErrorCode.TagAddRequestBodyIsNull, "Request body is null.", StatusCodes.Status400BadRequest);
        }

        var result = await _tagCommands.InsertManyTagsAsync(tagNames, cancellationToken);

        return Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> Post([FromQuery] string tagName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(tagName))
        {
            throw new ServerException(ErrorCode.TagAddRequestBodyIsNull, "Request body is null.", StatusCodes.Status400BadRequest);
        }

        var result = await _tagCommands.InsertTagAsync(tagName.Trim(), cancellationToken);

        return Ok(result);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Put(
        [FromRoute] long id, [FromQuery] string tagName,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(tagName))
        {
            throw new ServerException(ErrorCode.TagUpdateRequestBodyIsNull, "Request body is null.", StatusCodes.Status400BadRequest);
        }

        if (!CommonValidator.IsIdValid(id))
        {
            throw new ServerException(ErrorCode.IdIsInvalid, "Tag id is invalid.", StatusCodes.Status400BadRequest);
        }

        await _tagCommands.UpdateTagAsync(id, tagName.Trim(), cancellationToken);

        return Ok();
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete([FromRoute] long id,
        CancellationToken cancellationToken)
    {
        if (!CommonValidator.IsIdValid(id))
        {
            return BadRequest(new JsonError(ErrorCode.IdIsInvalid, "Tag id is invalid."));
        }

        await _tagCommands.DeleteTagAsync(id, cancellationToken);

        return NoContent();
    }
}
