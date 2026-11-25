using System.Text.Json.Serialization;

namespace ComfyUI.Scribe.Server.Models;

public sealed class TagWrite
{
    public string? Name { get; set; }

    public string? Color { get; set; }
}

public sealed class TagAddRequest
{
    public string? Name { get; set; }
}

public sealed record TagView(string Name, string Color);

public sealed record TagCatalogView(
    long Id,
    string Name,
    string Color,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Assets);
