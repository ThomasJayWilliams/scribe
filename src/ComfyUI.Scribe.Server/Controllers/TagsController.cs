using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server;

[ApiController]
[Route("api/tags")]
public sealed class TagsController : ControllerBase
{
    private readonly TagCommands _tagCommnads;
    private readonly TagQueries _tagQueries;

    private readonly TagAddUpdateRequestValidator _tagAddUpdateValidator;
    private readonly TagGetRequestValidator _tagGetValidator;

    public TagsController(TagCommands tagCommands,
        TagQueries tagQueries,
        TagAddUpdateRequestValidator tagAddValidator,
        TagGetRequestValidator tagGetValidator)
    {
        _tagCommnads = tagCommands;
        _tagQueries = tagQueries;
        _tagAddUpdateValidator = tagAddValidator;
        _tagGetValidator = tagGetValidator;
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
            PageNumber = pageNumber ?? 1,
            PageSize = pageSize ?? 50
        };

        await _tagGetValidator.ValidateAndThrowAsync(request);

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

        foreach (var tagName in tagNames)
        {
            await _tagAddUpdateValidator.ValidateAndThrowAsync(tagName);
        }

        var result = await _tagCommnads.InsertManyTagsAsync(tagNames, cancellationToken);

        return Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> Post([FromQuery] string tagName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(tagName))
        {
            throw new ServerException(ErrorCode.TagAddRequestBodyIsNull, "Request body is null.", StatusCodes.Status400BadRequest);
        }

        await _tagAddUpdateValidator.ValidateAndThrowAsync(tagName);

        var result = await _tagCommnads.InsertTagAsync(tagName, cancellationToken);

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

        await _tagAddUpdateValidator.ValidateAndThrowAsync(tagName);
        await _tagCommnads.UpdateTagAsync(id, tagName, cancellationToken);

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

        await _tagCommnads.DeleteTagAsync(id, cancellationToken);

        return NoContent();
    }
}
