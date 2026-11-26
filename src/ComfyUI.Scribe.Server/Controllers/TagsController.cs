using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server.Controllers;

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
        var request = new TagGetRequest(search, pageSize, pageNumber);

        await _tagGetValidator.ValidateAndThrowAsync(request);

        var tags = await _tagQueries.GetAsync(request, cancellationToken);
        
        return Ok(tags);
    }

    [HttpPost]
    [Route("many")]
    public async Task<IActionResult> PostBatch([FromBody] TagBatchAddRequest? request, CancellationToken cancellationToken)
    {
        if (request is null || request.Tags is null || !(request.Tags.Length > 0))
        {
            throw new ServerException(ErrorCode.TagAddRequestBodyIsNull, "Request body is null.", StatusCodes.Status400BadRequest);
        }

        foreach (var tag in request.Tags)
        {
            await _tagAddUpdateValidator.ValidateAndThrowAsync(tag);
        }

        var result = await _tagCommnads.InsertManyTagsAsync(request, cancellationToken);

        return Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> Post([FromBody] TagAddUpdateRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            throw new ServerException(ErrorCode.TagAddRequestBodyIsNull, "Request body is null.", StatusCodes.Status400BadRequest);
        }

        await _tagAddUpdateValidator.ValidateAndThrowAsync(request);

        var result = await _tagCommnads.InsertTagAsync(request, cancellationToken);

        return Ok(result);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Put(long id, [FromBody] TagAddUpdateRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            throw new ServerException(ErrorCode.TagUpdateRequestBodyIsNull, "Request body is null.", StatusCodes.Status400BadRequest);
        }

        if (!CommonValidator.IsIdValid(id))
        {
            throw new ServerException(ErrorCode.TagIdIsInvalid, "Tag id is invalid.", StatusCodes.Status400BadRequest);
        }

        await _tagAddUpdateValidator.ValidateAndThrowAsync(request);
        await _tagCommnads.UpdateTagAsync(id, request, cancellationToken);

        return Ok();
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        if (!CommonValidator.IsIdValid(id))
        {
            return BadRequest(new JsonError(ErrorCode.TagIdIsInvalid, "Tag id is invalid."));
        }

        await _tagCommnads.DeleteTagAsync(id, cancellationToken);

        return Ok();
    }
}
