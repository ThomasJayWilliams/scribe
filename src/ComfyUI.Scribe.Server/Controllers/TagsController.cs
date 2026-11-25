using ComfyUI.Scribe.Server.Extensions;
using ComfyUI.Scribe.Server.Models;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server.Controllers;

[ApiController]
[Route("api/tags")]
public sealed class TagsController : ControllerBase
{
    private readonly TagCommands _tagCommnads;
    private readonly TagAddValidator _tagAddValidator;

    public TagsController(TagCommands tagCommands, TagAddValidator tagAddValidator)
    {
        _tagCommnads = tagCommands;
        _tagAddValidator = tagAddValidator;
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? search, [FromQuery] bool usage, CancellationToken cancellationToken)
    {
        if (search is { Length: > 30 })
            return BadRequest(new { error = "Search is too long." });

        if (!usage)
        {
            var tags = await _database.ListTagsAsync(search, cancellationToken);
            var items = new TagCatalogView[tags.Count];
            for (var index = 0; index < tags.Count; index++)
                items[index] = new TagCatalogView(tags[index].Id, tags[index].Name, tags[index].Color, null);

            return Ok(new { items });
        }

        var used = await _database.ListTagUsageAsync(search, cancellationToken);
        var withUsage = new TagCatalogView[used.Count];
        for (var index = 0; index < used.Count; index++)
        {
            withUsage[index] = new TagCatalogView(
                used[index].Id,
                used[index].Name,
                used[index].Color,
                used[index].Assets);
        }

        return Ok(new { items = withUsage });
    }

    [HttpPost]
    public async Task<IActionResult> Post([FromBody] TagAddRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            throw new ServerException(ErrorCode.TagAddRequestBodyIsNull, StatusCodes.Status400BadRequest, "Request body is null.");
        }

        await _tagAddValidator.ValidateAsync(request);

        var result = await _tagCommnads.InsertTagAsync(request, cancellationToken);

        return Ok(result);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Put(long id, [FromBody] TagAddRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            throw new ServerException(ErrorCode.TagUpdateRequestBodyIsNull, StatusCodes.Status400BadRequest, "Request body is null.");
        }

        if (!CommonValidator.IsIdValid(id))
        {
            throw new ServerException(ErrorCode.TagIdIsInvalid, StatusCodes.Status400BadRequest, "Tag id is invalid.");
        }

        await _tagAddValidator.ValidateAndThrowAsync(request);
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
