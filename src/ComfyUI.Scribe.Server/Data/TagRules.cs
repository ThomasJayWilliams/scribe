using System.Globalization;

namespace ComfyUI.Scribe.Server.Data;

public sealed record TagRecord(long Id, string Name, string Color);

public sealed record TagUsageRecord(long Id, string Name, string Color, int Assets);

public readonly record struct TagMutation(TagRecord? Tag, bool Conflict);

public sealed record TagAssignment(string Name, string? Color);

public static class TagRules
{
    public const int NameLimit = 30;
    public const int AssignmentLimit = 50;

    public static bool IsName(string name)
    {
        if (name.Length is 0 or > NameLimit)
            return false;

        var hasCharacter = false;
        foreach (var character in name)
        {
            if (character == ' ')
                continue;

            if (!char.IsLetter(character) && !char.IsDigit(character))
                return false;

            hasCharacter = true;
        }

        return hasCharacter;
    }

    public static bool IsReserved(string name)
    {
        return name.Equals("NSFW", StringComparison.OrdinalIgnoreCase)
            || name.Equals("ComfyUI", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsColor(string color)
    {
        if (color.Length != 7 || color[0] != '#')
            return false;

        for (var index = 1; index < color.Length; index++)
        {
            if (!Uri.IsHexDigit(color[index]))
                return false;
        }

        return true;
    }

    public static string RandomColor()
    {
        return HslToHex(Random.Shared.Next(360), 0.64, 0.62);
    }

    private static string HslToHex(int hue, double saturation, double lightness)
    {
        double Channel(int offset)
        {
            var k = (offset + hue / 30.0) % 12;
            var amount = saturation * Math.Min(lightness, 1 - lightness);
            return lightness - amount * Math.Max(-1, Math.Min(k - 3, Math.Min(9 - k, 1)));
        }

        static string Hex(double channel)
        {
            var value = Math.Clamp((int)Math.Round(channel * 255), 0, 255);
            return value.ToString("x2", CultureInfo.InvariantCulture);
        }

        return "#" + Hex(Channel(0)) + Hex(Channel(8)) + Hex(Channel(4));
    }
}
