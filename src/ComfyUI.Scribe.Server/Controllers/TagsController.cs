using ComfyUI.Scribe.Server.Data;
using ComfyUI.Scribe.Server.Models;
using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server.Controllers;

[ApiController]
[Route("api/tags")]
public sealed class TagsController : ControllerBase
{
    private readonly ScribeDatabase _database;

    public TagsController(ScribeDatabase database)
    {
        _database = database;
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
    public async Task<IActionResult> Post([FromBody] TagNameWrite? request, CancellationToken cancellationToken)
    {
        if (!TryReadName(request?.Name, out var name, out var error))
            return BadRequest(new { error });

        var result = await _database.InsertTagAsync(name, cancellationToken);
        if (result.Conflict || result.Tag is null)
            return Conflict(new { error = "This tag already exists." });

        var tag = result.Tag;
        return Ok(new TagCatalogView(tag.Id, tag.Name, tag.Color, 0));
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Put(long id, [FromBody] TagNameWrite? request, CancellationToken cancellationToken)
    {
        if (id <= 0)
            return NotFound();

        if (!TryReadName(request?.Name, out var name, out var error))
            return BadRequest(new { error });

        var result = await _database.RenameTagAsync(id, name, cancellationToken);
        if (result.Conflict)
            return Conflict(new { error = "This tag already exists." });

        if (result.Tag is null)
            return NotFound();

        var tag = result.Tag;
        return Ok(new TagCatalogView(tag.Id, tag.Name, tag.Color, null));
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        if (id <= 0)
            return NotFound();

        if (!await _database.DeleteTagAsync(id, cancellationToken))
            return NotFound();

        return Ok();
    }

    private static bool TryReadName(string? raw, out string name, out string error)
    {
        name = raw?.Trim() ?? "";
        if (name.Length == 0)
        {
            error = "Tag name is required.";
            return false;
        }

        if (!TagRules.IsName(name))
        {
            error = "Tag names can use letters, numbers, and spaces, up to 30 characters.";
            return false;
        }

        if (TagRules.IsReserved(name))
        {
            error = "NSFW and ComfyUI are built-in tags.";
            return false;
        }

        error = "";
        return true;
    }
}
