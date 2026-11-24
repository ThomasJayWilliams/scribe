using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using MetadataExtractor;
using MetadataExtractor.Formats.Xmp;

namespace ComfyUI.Scribe.Server.Media;

public enum MediaKind
{
    None,
    Image,
    Video
}

public static class MediaInspector
{
    public static bool IsImageOrVideo(string? contentType, ReadOnlySpan<byte> content)
    {
        var declared = DeclaredKind(contentType);
        if (declared == MediaKind.None)
            return false;

        return Sniff(content) == declared;
    }

    public static bool IsImage(string? contentType, ReadOnlySpan<byte> content)
    {
        return DeclaredKind(contentType) == MediaKind.Image && Sniff(content) == MediaKind.Image;
    }

    public static bool TryGetPixelSize(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (content.Length < 8)
            return false;

        if (StartsWith(content, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) && TryPngSize(content, out width, out height))
            return true;
        if (StartsWith(content, [0xFF, 0xD8, 0xFF]) && TryJpegSize(content, out width, out height))
            return true;
        if ((StartsWith(content, "GIF87a"u8) || StartsWith(content, "GIF89a"u8)) && TryGifSize(content, out width, out height))
            return true;
        if (StartsWith(content, "BM"u8) && TryBmpSize(content, out width, out height))
            return true;
        if (HasAscii(content, 0, "RIFF") && HasAscii(content, 8, "WEBP") && TryWebpSize(content, out width, out height))
            return true;
        if (HasAscii(content, 0, "RIFF") && HasAscii(content, 8, "AVI ") && TryAviSize(content, out width, out height))
            return true;
        if (StartsWith(content, [0x1A, 0x45, 0xDF, 0xA3]) && TryWebmSize(content, out width, out height))
            return true;
        if (content.Length >= 12 && HasAscii(content, 4, "ftyp") && TryIsoBaseMediaSize(content, out width, out height))
            return true;

        width = 0;
        height = 0;
        return false;
    }

    public static bool TryGetCapturedAt(byte[] content, out DateTimeOffset capturedAt)
    {
        capturedAt = default;
        if (content.Length < 8)
            return false;

        if (TryMetadataCapturedAt(content, out capturedAt))
            return true;

        if (content.Length >= 12 && HasAscii(content, 4, "ftyp") && TryIsoCapturedAt(content, out capturedAt))
            return true;
        if (StartsWith(content, [0x1A, 0x45, 0xDF, 0xA3]) && TryWebmCapturedAt(content, out capturedAt))
            return true;
        if (HasAscii(content, 0, "RIFF") && HasAscii(content, 8, "AVI ") && TryAviCapturedAt(content, out capturedAt))
            return true;

        return false;
    }

    public static bool TryGetDuration(ReadOnlySpan<byte> content, out TimeSpan duration)
    {
        duration = default;
        if (content.Length < 12)
            return false;

        if (HasAscii(content, 4, "ftyp") && TryIsoDuration(content, out duration))
            return true;
        if (StartsWith(content, [0x1A, 0x45, 0xDF, 0xA3]) && TryWebmDuration(content, out duration))
            return true;
        if (HasAscii(content, 0, "RIFF") && HasAscii(content, 8, "AVI ") && TryAviDuration(content, out duration))
            return true;

        return false;
    }

    public static string? GetFileType(ReadOnlySpan<byte> content)
    {
        if (content.Length < 4)
            return null;

        if (StartsWith(content, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
            return "PNG";
        if (StartsWith(content, [0xFF, 0xD8, 0xFF]))
            return "JPEG";
        if (StartsWith(content, "GIF87a"u8) || StartsWith(content, "GIF89a"u8))
            return "GIF";
        if (StartsWith(content, "BM"u8))
            return "BMP";
        if (StartsWith(content, [0x49, 0x49, 0x2A, 0x00]) || StartsWith(content, [0x4D, 0x4D, 0x00, 0x2A]))
            return "TIFF";
        if (HasAscii(content, 0, "RIFF") && HasAscii(content, 8, "WEBP"))
            return "WEBP";
        if (HasAscii(content, 0, "RIFF") && HasAscii(content, 8, "AVI "))
            return "AVI";
        if (StartsWith(content, [0x1A, 0x45, 0xDF, 0xA3]))
            return "WEBM";
        if (StartsWith(content, [0x00, 0x00, 0x01, 0xBA]) || StartsWith(content, [0x00, 0x00, 0x01, 0xB3]))
            return "MPEG";
        if (HasAscii(content, 0, "OggS"))
            return "OGG";
        if (content.Length >= 12 && HasAscii(content, 4, "ftyp"))
            return IsoFileType(content);

        return null;
    }

    private static string IsoFileType(ReadOnlySpan<byte> content)
    {
        var brand = Encoding.ASCII.GetString(content.Slice(8, 4)).Trim();
        if (brand is "avif" or "avis")
            return "AVIF";
        if (IsImageBrand(brand))
            return "HEIC";
        if (brand is "qt")
            return "MOV";
        if (brand.StartsWith("3gp", StringComparison.Ordinal) || brand.StartsWith("3g2", StringComparison.Ordinal))
            return "3GP";
        if (brand is "M4V" or "M4VH" or "M4VP")
            return "M4V";

        return "MP4";
    }

    private static bool TryIsoDuration(ReadOnlySpan<byte> content, out TimeSpan duration)
    {
        var found = new DurationFound();
        WalkDuration(content, 0, content.Length, 0, found);
        var seconds = found.MovieSeconds > 0 ? found.MovieSeconds : found.TrackSeconds;
        return TrySeconds(seconds, out duration);
    }

    private static void WalkDuration(ReadOnlySpan<byte> content, int start, int end, int depth, DurationFound found)
    {
        if (depth > 12 || found.MovieSeconds > 0)
            return;

        var offset = start;
        while (offset + 8 <= end && found.MovieSeconds <= 0)
        {
            long boxSize = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(offset, 4));
            var header = 8;
            if (boxSize == 1)
            {
                if (offset + 16 > end)
                    return;
                boxSize = (long)BinaryPrimitives.ReadUInt64BigEndian(content.Slice(offset + 8, 8));
                header = 16;
            }
            else if (boxSize == 0)
            {
                boxSize = end - offset;
            }

            if (boxSize < header || boxSize > end - offset)
                return;

            var boxEnd = offset + (int)boxSize;
            if (HasAscii(content, offset + 4, "mvhd") && TryMediaHeaderSeconds(content, offset, header, boxEnd, out var movieSeconds))
                found.MovieSeconds = movieSeconds;
            else if (HasAscii(content, offset + 4, "mdhd") && TryMediaHeaderSeconds(content, offset, header, boxEnd, out var trackSeconds) && trackSeconds > found.TrackSeconds)
                found.TrackSeconds = trackSeconds;
            else if (boxEnd > offset + header && IsContainer(content, offset + 4))
            {
                var childStart = offset + header + (HasAscii(content, offset + 4, "meta") ? 4 : 0);
                WalkDuration(content, childStart, boxEnd, depth + 1, found);
            }

            offset = boxEnd;
        }
    }

    private static bool TryMediaHeaderSeconds(ReadOnlySpan<byte> content, int boxStart, int header, int boxEnd, out double seconds)
    {
        seconds = 0;
        if (boxStart + header >= boxEnd)
            return false;

        var version = content[boxStart + header];
        int timescaleAt;
        int durationAt;
        var durationBytes = 4;
        if (version == 0)
        {
            timescaleAt = header + 12;
            durationAt = header + 16;
        }
        else if (version == 1)
        {
            timescaleAt = header + 20;
            durationAt = header + 24;
            durationBytes = 8;
        }
        else
        {
            return false;
        }

        if (boxStart + durationAt + durationBytes > boxEnd)
            return false;

        var timescale = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(boxStart + timescaleAt, 4));
        if (timescale == 0)
            return false;

        var units = durationBytes == 4
            ? BinaryPrimitives.ReadUInt32BigEndian(content.Slice(boxStart + durationAt, 4))
            : BinaryPrimitives.ReadUInt64BigEndian(content.Slice(boxStart + durationAt, 8));
        if (units == 0 || (durationBytes == 4 && units == uint.MaxValue) || units == ulong.MaxValue)
            return false;

        seconds = units / (double)timescale;
        return seconds is > 0 and < 60d * 60d * 48d;
    }

    private static bool TryWebmDuration(ReadOnlySpan<byte> content, out TimeSpan duration)
    {
        ulong scale = 1_000_000;
        double raw = 0;
        WalkWebmDuration(content, 0, content.Length, 0, false, ref scale, ref raw);
        if (raw <= 0 || scale == 0)
        {
            duration = default;
            return false;
        }

        var ticks = raw * scale / 100d;
        return TrySeconds(ticks / TimeSpan.TicksPerSecond, out duration);
    }

    private static void WalkWebmDuration(ReadOnlySpan<byte> content, int start, int end, int depth, bool insideInfo, ref ulong scale, ref double raw)
    {
        if (depth > 8)
            return;

        var offset = start;
        while (offset < end)
        {
            if (!TryReadVint(content, offset, false, out var id, out var idLength))
                return;
            if (!TryReadVint(content, offset + idLength, true, out var size, out var sizeLength, out var unknownSize))
                return;

            var dataStart = offset + idLength + sizeLength;
            if (dataStart > end)
                return;

            var dataEnd = unknownSize ? end : dataStart + (int)Math.Min(size, int.MaxValue);
            if (!unknownSize && (size > (ulong)(end - dataStart) || dataEnd < dataStart))
                return;

            if (insideInfo && id == 0x2AD7B1 && TryEbmlInteger(content, dataStart, dataEnd, out var nextScale) && nextScale > 0)
                scale = nextScale;
            else if (insideInfo && id == 0x4489 && TryEbmlFloat(content, dataStart, dataEnd, out var nextRaw) && nextRaw > 0)
                raw = nextRaw;
            else if (!insideInfo && raw <= 0 && (IsEbmlContainer(id) || id == 0x1549A966))
                WalkWebmDuration(content, dataStart, dataEnd, depth + 1, id == 0x1549A966, ref scale, ref raw);

            if (unknownSize || insideInfo && raw > 0 && scale != 1_000_000)
                return;

            offset = dataEnd;
        }
    }

    private static bool TryEbmlFloat(ReadOnlySpan<byte> content, int start, int end, out double value)
    {
        value = 0;
        var length = end - start;
        if (length == 4 && start >= 0)
        {
            var bits = BinaryPrimitives.ReadInt32BigEndian(content.Slice(start, 4));
            value = BitConverter.Int32BitsToSingle(bits);
            return double.IsFinite(value) && value > 0;
        }

        if (length == 8 && start >= 0)
        {
            var bits = BinaryPrimitives.ReadInt64BigEndian(content.Slice(start, 8));
            value = BitConverter.Int64BitsToDouble(bits);
            return double.IsFinite(value) && value > 0;
        }

        return false;
    }

    private static bool TryAviDuration(ReadOnlySpan<byte> content, out TimeSpan duration)
    {
        duration = default;
        var scan = Math.Min(content.Length, 65536);
        for (var offset = 0; offset + 28 <= scan; offset++)
        {
            if (!HasAscii(content, offset, "avih"))
                continue;

            var microSecondsPerFrame = BinaryPrimitives.ReadUInt32LittleEndian(content.Slice(offset + 8, 4));
            var frames = BinaryPrimitives.ReadUInt32LittleEndian(content.Slice(offset + 24, 4));
            if (microSecondsPerFrame == 0 || frames == 0)
                continue;

            var seconds = microSecondsPerFrame / 1_000_000d * frames;
            if (TrySeconds(seconds, out duration))
                return true;
        }

        return false;
    }

    private static bool TrySeconds(double seconds, out TimeSpan duration)
    {
        duration = default;
        if (seconds is <= 0 or >= 60d * 60d * 48d)
            return false;

        var ticks = seconds * TimeSpan.TicksPerSecond;
        if (ticks is <= 0 or > long.MaxValue)
            return false;

        duration = TimeSpan.FromTicks((long)Math.Round(ticks));
        return duration > TimeSpan.Zero;
    }

    private static bool TryMetadataCapturedAt(byte[] content, out DateTimeOffset capturedAt)
    {
        capturedAt = default;
        IReadOnlyList<MetadataExtractor.Directory> directories;
        try
        {
            using var stream = new MemoryStream(content, writable: false);
            directories = ImageMetadataReader.ReadMetadata(stream);
        }
        catch (Exception)
        {
            return false;
        }

        TimedTag? best = null;
        foreach (var directory in directories)
        {
            ConsiderDirectory(directory, ref best);
            if (directory is XmpDirectory xmp)
                ConsiderXmp(xmp, ref best);
        }

        if (best is null)
            return false;

        capturedAt = best.Value.Instant;
        return true;
    }

    private static void ConsiderDirectory(MetadataExtractor.Directory directory, ref TimedTag? best)
    {
        foreach (var tag in directory.Tags)
        {
            var rank = RankTag(tag.Name);
            if (rank < 0 || (best is not null && rank >= best.Value.Rank))
                continue;
            if (!TryTagInstant(directory, tag, out var instant))
                continue;

            best = new TimedTag(rank, instant);
        }
    }

    private static void ConsiderXmp(XmpDirectory xmp, ref TimedTag? best)
    {
        foreach (var property in xmp.GetXmpProperties())
        {
            var rank = RankXmp(property.Key);
            if (rank < 0 || (best is not null && rank >= best.Value.Rank))
                continue;
            if (!TryParseWhen(property.Value, out var instant))
                continue;

            best = new TimedTag(rank, instant);
        }
    }

    private static int RankTag(string name)
    {
        if (name.Equals("Date/Time Original", StringComparison.Ordinal))
            return 0;
        if (name.Equals("Date/Time Digitized", StringComparison.Ordinal))
            return 1;
        if (name.Equals("Date Created", StringComparison.Ordinal)
            || name.Equals("Create Date", StringComparison.Ordinal)
            || name.Equals("Creation Date", StringComparison.Ordinal)
            || name.Contains("creationdate", StringComparison.OrdinalIgnoreCase))
            return 2;
        if (name.Equals("Created", StringComparison.Ordinal))
            return 3;
        if (name.Equals("Last Modification Time", StringComparison.Ordinal))
            return 4;
        if (name.Equals("Date/Time", StringComparison.Ordinal))
            return 5;
        if (name.Equals("Modified", StringComparison.Ordinal) || name.Equals("Modification Date", StringComparison.Ordinal))
            return 6;

        return -1;
    }

    private static int RankXmp(string path)
    {
        if (path.Contains("DateTimeOriginal", StringComparison.OrdinalIgnoreCase))
            return 0;
        if (path.Contains("DateTimeDigitized", StringComparison.OrdinalIgnoreCase))
            return 1;
        if (path.Contains("CreateDate", StringComparison.OrdinalIgnoreCase)
            || path.Contains("DateCreated", StringComparison.OrdinalIgnoreCase)
            || path.Contains("CreationDate", StringComparison.OrdinalIgnoreCase))
            return 2;
        if (path.Contains("ModifyDate", StringComparison.OrdinalIgnoreCase))
            return 6;

        return -1;
    }

    private static bool TryTagInstant(MetadataExtractor.Directory directory, Tag tag, out DateTimeOffset instant)
    {
        instant = default;
        if (!directory.TryGetDateTime(tag.Type, out var date))
            return TryParseWhen(tag.Description, out instant);

        if (OffsetName(tag.Name) is string offsetName)
        {
            foreach (var other in directory.Tags)
            {
                if (!other.Name.Equals(offsetName, StringComparison.Ordinal) || !TryParseOffset(other.Description, out var span))
                    continue;

                var wall = DateTime.SpecifyKind(date, DateTimeKind.Unspecified);
                instant = new DateTimeOffset(wall, span);
                return true;
            }
        }

        instant = date.Kind == DateTimeKind.Utc
            ? new DateTimeOffset(date, TimeSpan.Zero)
            : new DateTimeOffset(DateTime.SpecifyKind(date, DateTimeKind.Unspecified), TimeZoneInfo.Local.GetUtcOffset(date));
        return true;
    }

    private static string? OffsetName(string dateTag)
    {
        return dateTag switch
        {
            "Date/Time Original" => "Offset Time Original",
            "Date/Time Digitized" => "Offset Time Digitized",
            "Date/Time" => "Offset Time",
            _ => null
        };
    }

    private static bool TryParseOffset(string? text, out TimeSpan offset)
    {
        offset = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var value = text.Trim();
        if (value is "Z" or "z")
        {
            offset = TimeSpan.Zero;
            return true;
        }

        if (value.Length == 5 && (value[0] is '+' or '-') && value[3] != ':')
            value = value.Insert(3, ":");

        return TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out offset)
            && offset.TotalHours is >= -14 and <= 14;
    }

    private static bool TryParseWhen(string? text, out DateTimeOffset instant)
    {
        instant = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var value = text.Trim().TrimEnd('\0');
        var utc = value.EndsWith("GMT", StringComparison.OrdinalIgnoreCase)
            || value.EndsWith("UTC", StringComparison.OrdinalIgnoreCase)
            || value.EndsWith("Z", StringComparison.OrdinalIgnoreCase);
        if (value.EndsWith("GMT", StringComparison.OrdinalIgnoreCase) || value.EndsWith("UTC", StringComparison.OrdinalIgnoreCase))
            value = value[..^3].Trim();

        string[] formats =
        [
            "yyyy:MM:dd HH:mm:ss",
            "yyyy-MM-dd HH:mm:ss",
            "yyyy-MM-dd'T'HH:mm:ss",
            "ddd MMM dd HH:mm:ss yyyy",
            "ddd MMM d HH:mm:ss yyyy"
        ];
        if (DateTime.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var exact))
        {
            instant = utc
                ? new DateTimeOffset(DateTime.SpecifyKind(exact, DateTimeKind.Utc), TimeSpan.Zero)
                : new DateTimeOffset(DateTime.SpecifyKind(exact, DateTimeKind.Unspecified), TimeZoneInfo.Local.GetUtcOffset(exact));
            return true;
        }

        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out instant))
            return false;

        return true;
    }

    private static bool TryIsoCapturedAt(ReadOnlySpan<byte> content, out DateTimeOffset capturedAt)
    {
        capturedAt = default;
        if (!TryFindMvhd(content, 0, content.Length, 0, out var seconds) || seconds == 0)
            return false;

        var instant = new DateTimeOffset(1904, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(seconds);
        if (instant.Year is < 1970 or > 2100)
            return false;

        capturedAt = instant;
        return true;
    }

    private static bool TryFindMvhd(ReadOnlySpan<byte> content, int start, int end, int depth, out ulong seconds)
    {
        seconds = 0;
        if (depth > 12)
            return false;

        var offset = start;
        while (offset + 8 <= end)
        {
            long boxSize = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(offset, 4));
            var header = 8;
            if (boxSize == 1)
            {
                if (offset + 16 > end)
                    return false;
                boxSize = (long)BinaryPrimitives.ReadUInt64BigEndian(content.Slice(offset + 8, 8));
                header = 16;
            }
            else if (boxSize == 0)
            {
                boxSize = end - offset;
            }

            if (boxSize < header || boxSize > end - offset)
                return false;

            var boxEnd = offset + (int)boxSize;
            if (HasAscii(content, offset + 4, "mvhd"))
            {
                var version = content[offset + header];
                if (version == 0 && offset + header + 8 <= boxEnd)
                {
                    seconds = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(offset + header + 4, 4));
                    return seconds != 0;
                }

                if (version == 1 && offset + header + 12 <= boxEnd)
                {
                    seconds = BinaryPrimitives.ReadUInt64BigEndian(content.Slice(offset + header + 4, 8));
                    return seconds != 0;
                }
            }
            else if (IsContainer(content, offset + 4) && TryFindMvhd(content, offset + header + (HasAscii(content, offset + 4, "meta") ? 4 : 0), boxEnd, depth + 1, out seconds))
            {
                return true;
            }

            offset = boxEnd;
        }

        return false;
    }

    private static bool TryWebmCapturedAt(ReadOnlySpan<byte> content, out DateTimeOffset capturedAt)
    {
        return TryWebmDate(content, 0, content.Length, 0, false, out capturedAt);
    }

    private static bool TryWebmDate(ReadOnlySpan<byte> content, int start, int end, int depth, bool insideInfo, out DateTimeOffset capturedAt)
    {
        capturedAt = default;
        if (depth > 8)
            return false;

        var offset = start;
        while (offset < end)
        {
            if (!TryReadVint(content, offset, false, out var id, out var idLength))
                return false;
            if (!TryReadVint(content, offset + idLength, true, out var size, out var sizeLength, out var unknownSize))
                return false;

            var dataStart = offset + idLength + sizeLength;
            if (dataStart > end)
                return false;

            var dataEnd = unknownSize ? end : dataStart + (int)Math.Min(size, int.MaxValue);
            if (!unknownSize && (size > (ulong)(end - dataStart) || dataEnd < dataStart))
                return false;

            if (insideInfo && id == 0x4461 && TryEbmlSigned(content, dataStart, dataEnd, out var nanos))
            {
                capturedAt = new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero).AddTicks(nanos / 100);
                return capturedAt.Year is >= 1970 and <= 2100;
            }

            var descend = IsEbmlContainer(id) || id == 0x1549A966;
            if (descend && TryWebmDate(content, dataStart, dataEnd, depth + 1, id == 0x1549A966, out capturedAt))
                return true;

            if (unknownSize)
                return false;

            offset = dataEnd;
        }

        return false;
    }

    private static bool TryEbmlSigned(ReadOnlySpan<byte> content, int start, int end, out long value)
    {
        value = 0;
        var length = end - start;
        if (length is < 1 or > 8)
            return false;

        for (var i = start; i < end; i++)
            value = (value << 8) | content[i];

        var shift = (8 - length) * 8;
        value = (value << shift) >> shift;
        return true;
    }

    private static bool TryAviCapturedAt(ReadOnlySpan<byte> content, out DateTimeOffset capturedAt)
    {
        capturedAt = default;
        var scan = Math.Min(content.Length, 65536);
        for (var offset = 12; offset + 12 <= scan; offset++)
        {
            if (!HasAscii(content, offset, "IDIT"))
                continue;

            var size = BinaryPrimitives.ReadInt32LittleEndian(content.Slice(offset + 4, 4));
            if (size is < 8 or > 128 || offset + 8 + size > content.Length)
                continue;

            var text = Encoding.ASCII.GetString(content.Slice(offset + 8, size));
            if (TryParseWhen(text, out capturedAt))
                return true;
        }

        return false;
    }

    private readonly record struct TimedTag(int Rank, DateTimeOffset Instant);

    private static MediaKind DeclaredKind(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
            return MediaKind.None;

        var type = contentType.Split(';', 2)[0].Trim();
        if (type.StartsWith("image/", StringComparison.OrdinalIgnoreCase) && type.Length > "image/".Length)
            return MediaKind.Image;

        if (type.StartsWith("video/", StringComparison.OrdinalIgnoreCase) && type.Length > "video/".Length)
            return MediaKind.Video;

        return MediaKind.None;
    }

    private static MediaKind Sniff(ReadOnlySpan<byte> content)
    {
        if (StartsWith(content, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])
            || StartsWith(content, [0xFF, 0xD8, 0xFF])
            || StartsWith(content, "GIF87a"u8)
            || StartsWith(content, "GIF89a"u8)
            || StartsWith(content, "BM"u8)
            || StartsWith(content, [0x49, 0x49, 0x2A, 0x00])
            || StartsWith(content, [0x4D, 0x4D, 0x00, 0x2A]))
            return MediaKind.Image;

        if (HasAscii(content, 0, "RIFF") && HasAscii(content, 8, "WEBP"))
            return MediaKind.Image;

        if (HasAscii(content, 0, "RIFF") && HasAscii(content, 8, "AVI "))
            return MediaKind.Video;

        if (StartsWith(content, [0x1A, 0x45, 0xDF, 0xA3]))
            return MediaKind.Video;

        if (StartsWith(content, [0x00, 0x00, 0x01, 0xBA])
            || StartsWith(content, [0x00, 0x00, 0x01, 0xB3]))
            return MediaKind.Video;

        if (HasAscii(content, 0, "OggS"))
            return MediaKind.Video;

        return SniffIsoBaseMedia(content);
    }

    private static MediaKind SniffIsoBaseMedia(ReadOnlySpan<byte> content)
    {
        if (content.Length < 12 || !HasAscii(content, 4, "ftyp"))
            return MediaKind.None;

        var boxSize = BinaryPrimitives.ReadUInt32BigEndian(content);
        var end = boxSize < 16 || boxSize > content.Length ? content.Length : (int)boxSize;
        var video = false;

        for (var offset = 8; offset + 4 <= end; offset += 4)
        {
            if (offset == 12)
                continue;

            var brand = Encoding.ASCII.GetString(content.Slice(offset, 4));
            if (IsImageBrand(brand))
                return MediaKind.Image;

            if (IsVideoBrand(brand))
                video = true;
        }

        return video ? MediaKind.Video : MediaKind.None;
    }

    private static bool IsImageBrand(string brand)
    {
        return brand is "avif" or "avis" or "heic" or "heix" or "hevc" or "hevx" or "mif1" or "msf1";
    }

    private static bool IsVideoBrand(string brand)
    {
        return brand is "isom" or "iso2" or "iso4" or "iso5" or "iso6"
            or "mp41" or "mp42" or "mp71" or "avc1" or "dash" or "MSNV"
            or "qt  " or "M4V " or "M4VH" or "M4VP"
            or "3gp4" or "3gp5" or "3gp6" or "3g2a"
            or "mmp4" or "f4v " or "ndas" or "XAVC";
    }

    private static bool TryPngSize(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (content.Length < 24 || !HasAscii(content, 12, "IHDR"))
            return false;

        var rawWidth = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(16, 4));
        var rawHeight = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(20, 4));
        return TryAssign(rawWidth, rawHeight, out width, out height);
    }

    private static bool TryJpegSize(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;
        var offset = 2;
        while (offset + 1 < content.Length)
        {
            if (content[offset] != 0xFF)
            {
                offset++;
                continue;
            }

            while (offset < content.Length && content[offset] == 0xFF)
                offset++;
            if (offset >= content.Length)
                return false;

            var marker = content[offset++];
            if (marker is 0xD9 or 0xDA)
                return false;
            if (marker is >= 0xD0 and <= 0xD7 or 0x01)
                continue;
            if (offset + 2 > content.Length)
                return false;

            var segmentLength = BinaryPrimitives.ReadUInt16BigEndian(content.Slice(offset, 2));
            if (segmentLength < 2 || offset + segmentLength > content.Length)
                return false;

            if (IsJpegStartOfFrame(marker) && segmentLength >= 7)
            {
                var rawHeight = BinaryPrimitives.ReadUInt16BigEndian(content.Slice(offset + 3, 2));
                var rawWidth = BinaryPrimitives.ReadUInt16BigEndian(content.Slice(offset + 5, 2));
                return TryAssign(rawWidth, rawHeight, out width, out height);
            }

            offset += segmentLength;
        }

        return false;
    }

    private static bool IsJpegStartOfFrame(byte marker)
    {
        return marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC;
    }

    private static bool TryGifSize(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (content.Length < 10)
            return false;

        return TryAssign(
            BinaryPrimitives.ReadUInt16LittleEndian(content.Slice(6, 2)),
            BinaryPrimitives.ReadUInt16LittleEndian(content.Slice(8, 2)),
            out width,
            out height);
    }

    private static bool TryBmpSize(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (content.Length < 26)
            return false;

        var headerSize = BinaryPrimitives.ReadUInt32LittleEndian(content.Slice(14, 4));
        if (headerSize == 12)
        {
            return TryAssign(
                BinaryPrimitives.ReadUInt16LittleEndian(content.Slice(18, 2)),
                BinaryPrimitives.ReadUInt16LittleEndian(content.Slice(20, 2)),
                out width,
                out height);
        }

        if (headerSize < 40 || content.Length < 26)
            return false;

        var rawWidth = BinaryPrimitives.ReadInt32LittleEndian(content.Slice(18, 4));
        var rawHeight = BinaryPrimitives.ReadInt32LittleEndian(content.Slice(22, 4));
        if (rawWidth <= 0 || rawHeight == int.MinValue)
            return false;

        return TryAssign((uint)rawWidth, (uint)Math.Abs(rawHeight), out width, out height);
    }

    private static bool TryWebpSize(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;
        var offset = 12;
        while (offset + 8 <= content.Length)
        {
            var payloadSize = BinaryPrimitives.ReadUInt32LittleEndian(content.Slice(offset + 4, 4));
            if (payloadSize > int.MaxValue - 8)
                return false;

            var payload = offset + 8;
            var padded = payloadSize + (payloadSize & 1);
            if (payload + padded > content.Length)
                return false;

            if (HasAscii(content, offset, "VP8X") && payloadSize >= 10)
            {
                var rawWidth = 1u + (uint)(content[payload + 4] | (content[payload + 5] << 8) | (content[payload + 6] << 16));
                var rawHeight = 1u + (uint)(content[payload + 7] | (content[payload + 8] << 8) | (content[payload + 9] << 16));
                return TryAssign(rawWidth, rawHeight, out width, out height);
            }

            if (HasAscii(content, offset, "VP8 ") && payloadSize >= 10 && content[payload + 3] == 0x9D && content[payload + 4] == 0x01 && content[payload + 5] == 0x2A)
            {
                var rawWidth = (uint)(BinaryPrimitives.ReadUInt16LittleEndian(content.Slice(payload + 6, 2)) & 0x3FFF);
                var rawHeight = (uint)(BinaryPrimitives.ReadUInt16LittleEndian(content.Slice(payload + 8, 2)) & 0x3FFF);
                return TryAssign(rawWidth, rawHeight, out width, out height);
            }

            if (HasAscii(content, offset, "VP8L") && payloadSize >= 5 && content[payload] == 0x2F)
            {
                var bits = BinaryPrimitives.ReadUInt32LittleEndian(content.Slice(payload + 1, 4));
                var rawWidth = (bits & 0x3FFF) + 1;
                var rawHeight = ((bits >> 14) & 0x3FFF) + 1;
                return TryAssign(rawWidth, rawHeight, out width, out height);
            }

            offset = payload + (int)padded;
        }

        return false;
    }

    private static bool TryAviSize(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;
        var scan = Math.Min(content.Length, 65536);
        for (var offset = 0; offset + 48 <= scan; offset++)
        {
            if (!HasAscii(content, offset, "avih"))
                continue;

            var rawWidth = BinaryPrimitives.ReadInt32LittleEndian(content.Slice(offset + 40, 4));
            var rawHeight = BinaryPrimitives.ReadInt32LittleEndian(content.Slice(offset + 44, 4));
            if (rawWidth <= 0 || rawHeight <= 0)
                continue;

            return TryAssign((uint)rawWidth, (uint)rawHeight, out width, out height);
        }

        return false;
    }

    private static bool TryIsoBaseMediaSize(ReadOnlySpan<byte> content, out int width, out int height)
    {
        var found = new FrameSize();
        WalkBoxes(content, 0, content.Length, 0, found);
        if (found.IspeWidth > 0 && found.IspeHeight > 0)
        {
            width = found.IspeWidth;
            height = found.IspeHeight;
            return true;
        }

        width = found.Width;
        height = found.Height;
        return width > 0 && height > 0;
    }

    private static void WalkBoxes(ReadOnlySpan<byte> content, int start, int end, int depth, FrameSize found)
    {
        if (depth > 12)
            return;

        var offset = start;
        while (offset + 8 <= end)
        {
            long boxSize = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(offset, 4));
            var header = 8;
            if (boxSize == 1)
            {
                if (offset + 16 > end)
                    return;
                boxSize = (long)BinaryPrimitives.ReadUInt64BigEndian(content.Slice(offset + 8, 8));
                header = 16;
            }
            else if (boxSize == 0)
            {
                boxSize = end - offset;
            }

            if (boxSize < header || boxSize > end - offset)
                return;

            var boxEnd = offset + (int)boxSize;
            var childStart = offset + header;
            if (HasAscii(content, offset + 4, "meta"))
                childStart += 4;

            if (HasAscii(content, offset + 4, "ispe") && boxEnd >= offset + 20)
            {
                var rawWidth = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(offset + 12, 4));
                var rawHeight = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(offset + 16, 4));
                if (TryAssign(rawWidth, rawHeight, out var ispeWidth, out var ispeHeight))
                {
                    found.IspeWidth = ispeWidth;
                    found.IspeHeight = ispeHeight;
                }
            }
            else if (HasAscii(content, offset + 4, "tkhd"))
            {
                var version = content[offset + header];
                var widthOffset = version == 1 ? offset + header + 88 : offset + header + 76;
                if (widthOffset + 8 <= boxEnd)
                {
                    var rawWidth = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(widthOffset, 4)) >> 16;
                    var rawHeight = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(widthOffset + 4, 4)) >> 16;
                    if (TryAssign(rawWidth, rawHeight, out var trackWidth, out var trackHeight))
                    {
                        var area = (long)trackWidth * trackHeight;
                        if (area > found.Area)
                        {
                            found.Area = area;
                            found.Width = trackWidth;
                            found.Height = trackHeight;
                        }
                    }
                }
            }
            else if (childStart < boxEnd && IsContainer(content, offset + 4))
            {
                WalkBoxes(content, childStart, boxEnd, depth + 1, found);
            }

            offset = boxEnd;
        }
    }

    private static bool IsContainer(ReadOnlySpan<byte> content, int offset)
    {
        return HasAscii(content, offset, "moov")
            || HasAscii(content, offset, "trak")
            || HasAscii(content, offset, "mdia")
            || HasAscii(content, offset, "minf")
            || HasAscii(content, offset, "stbl")
            || HasAscii(content, offset, "edts")
            || HasAscii(content, offset, "dinf")
            || HasAscii(content, offset, "udta")
            || HasAscii(content, offset, "iprp")
            || HasAscii(content, offset, "ipco")
            || HasAscii(content, offset, "moof")
            || HasAscii(content, offset, "traf")
            || HasAscii(content, offset, "mvex")
            || HasAscii(content, offset, "meta");
    }

    private static bool TryWebmSize(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;
        WalkEbml(content, 0, content.Length, 0, false, ref width, ref height);
        return width > 0 && height > 0;
    }

    private static void WalkEbml(ReadOnlySpan<byte> content, int start, int end, int depth, bool insideVideo, ref int width, ref int height)
    {
        if (depth > 8)
            return;

        var offset = start;
        while (offset < end)
        {
            if (!TryReadVint(content, offset, false, out var id, out var idLength))
                return;
            if (!TryReadVint(content, offset + idLength, true, out var size, out var sizeLength, out var unknownSize))
                return;

            var dataStart = offset + idLength + sizeLength;
            if (dataStart > end)
                return;

            var dataEnd = unknownSize ? end : dataStart + (int)Math.Min(size, int.MaxValue);
            if (!unknownSize && (size > (ulong)(end - dataStart) || dataEnd < dataStart))
                return;

            if (insideVideo && id == 0xB0 && TryEbmlInteger(content, dataStart, dataEnd, out var rawWidth) && rawWidth is > 0 and <= 100_000)
                width = (int)rawWidth;
            else if (insideVideo && id == 0xBA && TryEbmlInteger(content, dataStart, dataEnd, out var rawHeight) && rawHeight is > 0 and <= 100_000)
                height = (int)rawHeight;
            else if (IsEbmlContainer(id))
                WalkEbml(content, dataStart, dataEnd, depth + 1, id == 0xE0, ref width, ref height);

            if (unknownSize)
                return;

            offset = dataEnd;
        }
    }

    private static bool IsEbmlContainer(ulong id)
    {
        return id is 0x1A45DFA3 or 0x18538067 or 0x1654AE6B or 0xAE or 0xE0;
    }

    private static bool TryEbmlInteger(ReadOnlySpan<byte> content, int start, int end, out ulong value)
    {
        value = 0;
        var length = end - start;
        if (length is < 1 or > 8)
            return false;

        for (var i = start; i < end; i++)
            value = (value << 8) | content[i];
        return true;
    }

    private static bool TryReadVint(ReadOnlySpan<byte> content, int offset, bool stripMarker, out ulong value, out int length, out bool unknownSize)
    {
        value = 0;
        length = 0;
        unknownSize = false;
        if ((uint)offset >= (uint)content.Length || content[offset] == 0)
            return false;

        var marker = 0x80;
        length = 1;
        while ((content[offset] & marker) == 0)
        {
            marker >>= 1;
            length++;
            if (length > 8)
                return false;
        }

        if (content.Length - offset < length)
            return false;

        value = stripMarker ? (ulong)(content[offset] & ~marker) : content[offset];
        for (var i = 1; i < length; i++)
            value = (value << 8) | content[offset + i];

        if (stripMarker)
        {
            var dataBits = 7 * length;
            var allOnes = dataBits >= 64 ? ulong.MaxValue : (1UL << dataBits) - 1;
            unknownSize = value == allOnes;
        }

        return true;
    }

    private static bool TryReadVint(ReadOnlySpan<byte> content, int offset, bool stripMarker, out ulong value, out int length)
    {
        return TryReadVint(content, offset, stripMarker, out value, out length, out _);
    }

    private static bool TryAssign(uint width, uint height, out int assignedWidth, out int assignedHeight)
    {
        assignedWidth = 0;
        assignedHeight = 0;
        if (width == 0 || height == 0 || width > 100_000 || height > 100_000)
            return false;

        assignedWidth = (int)width;
        assignedHeight = (int)height;
        return true;
    }

    private static bool StartsWith(ReadOnlySpan<byte> content, ReadOnlySpan<byte> signature)
    {
        return content.StartsWith(signature);
    }

    private static bool HasAscii(ReadOnlySpan<byte> content, int offset, string text)
    {
        if ((uint)offset > (uint)content.Length || content.Length - offset < text.Length)
            return false;

        for (var i = 0; i < text.Length; i++)
        {
            if (content[offset + i] != (byte)text[i])
                return false;
        }

        return true;
    }

    private sealed class DurationFound
    {
        public double MovieSeconds { get; set; }

        public double TrackSeconds { get; set; }
    }

    private sealed class FrameSize
    {
        public int IspeWidth { get; set; }

        public int IspeHeight { get; set; }

        public int Width { get; set; }

        public int Height { get; set; }

        public long Area { get; set; }
    }
}
