namespace ComfyUI.Scribe.Server.Models;

public sealed class LoraPayload
{
    public string? DisplayName { get; set; }

    public string? Filename { get; set; }

    public string? Prompt { get; set; }

    public string? Comment { get; set; }

    public string? BaseModel { get; set; }

    public string? DownloadUrl { get; set; }

    public string? ImageUrl { get; set; }

    public string? VersionName { get; set; }

    public long? CivitaiVersionId { get; set; }

    public bool Nsfw { get; set; }
}

public sealed class RecipeBatchRequest
{
    public long CivitaiModelId { get; set; }

    public List<RecipeBatchVersion>? Versions { get; set; }
}

public sealed class RecipeBatchVersion
{
    public string? DisplayName { get; set; }

    public string? Filename { get; set; }

    public string? Prompt { get; set; }

    public string? Comment { get; set; }

    public string? BaseModel { get; set; }

    public string? DownloadUrl { get; set; }

    public string? ImageUrl { get; set; }

    public string? VersionName { get; set; }

    public long CivitaiVersionId { get; set; }

    public bool Nsfw { get; set; }

    public List<RecipeResolution>? Resolutions { get; set; }
}

public sealed class RecipeResolution
{
    public int? Width { get; set; }

    public int? Height { get; set; }
}
