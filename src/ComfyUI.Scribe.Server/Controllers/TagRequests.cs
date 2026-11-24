using ComfyUI.Scribe.Server.Data;
using ComfyUI.Scribe.Server.Models;

namespace ComfyUI.Scribe.Server.Controllers;

internal static class TagRequests
{
    public static bool TryPrepare(IReadOnlyList<TagWrite>? requested, out List<TagAssignment> tags, out string? error)
    {
        tags = [];
        error = null;
        if (requested is null)
            return true;

        if (requested.Count > TagRules.AssignmentLimit)
        {
            error = "An item can have at most 50 tags.";
            return false;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tag in requested)
        {
            var name = tag?.Name?.Trim() ?? "";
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

            if (!seen.Add(name))
            {
                error = "This tag already exists.";
                return false;
            }

            var color = tag?.Color?.Trim();
            tags.Add(new TagAssignment(name, string.IsNullOrEmpty(color) ? null : color));
        }

        return true;
    }

    public static TagView[] ToViews(IReadOnlyDictionary<long, IReadOnlyList<TagRecord>> map, long id)
    {
        if (!map.TryGetValue(id, out var tags) || tags.Count == 0)
            return [];

        var views = new TagView[tags.Count];
        for (var index = 0; index < tags.Count; index++)
            views[index] = new TagView(tags[index].Name, tags[index].Color);

        return views;
    }
}
