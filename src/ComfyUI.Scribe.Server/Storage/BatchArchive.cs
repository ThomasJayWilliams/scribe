using System.Net.Http.Headers;
using System.Text;
using ICSharpCode.SharpZipLib.Checksum;
using ICSharpCode.SharpZipLib.Zip;

namespace ComfyUI.Scribe.Server.Storage;

public sealed class BatchArchive : IAsyncDisposable
{
    public const int MaxIds = 50;

    private readonly ZipOutputStream _zip;
    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
    private bool _finished;

    private BatchArchive(ZipOutputStream zip)
    {
        _zip = zip;
    }

    public static bool TryNormalize(IReadOnlyList<long>? ids, out List<long> ordered, out string? error)
    {
        ordered = [];
        error = null;
        if (ids is null || ids.Count == 0)
        {
            error = "Choose at least one asset.";
            return false;
        }

        var seen = new HashSet<long>();
        foreach (var id in ids)
        {
            if (id <= 0)
            {
                error = "Choose a saved asset.";
                return false;
            }

            if (seen.Add(id))
                ordered.Add(id);
        }

        if (ordered.Count > MaxIds)
        {
            error = "Choose 50 assets or fewer.";
            return false;
        }

        return true;
    }

    public static void Prepare(HttpResponse response, string downloadName)
    {
        response.StatusCode = StatusCodes.Status200OK;
        response.ContentType = "application/zip";
        response.Headers.CacheControl = "private, no-store";
        var disposition = new ContentDispositionHeaderValue("attachment")
        {
            FileNameStar = downloadName
        };
        response.Headers.ContentDisposition = disposition.ToString();
    }

    public static BatchArchive Open(Stream output)
    {
        var zip = new ZipOutputStream(output)
        {
            IsStreamOwner = false,
            NameTransform = null,
            UseZip64 = UseZip64.Dynamic
        };
        zip.SetLevel(0);
        return new BatchArchive(zip);
    }

    public async Task AddAsync(string storedName, byte[] content, CancellationToken cancellationToken)
    {
        var entry = EntryFor(storedName, content.LongLength, Checksum(content));
        await _zip.PutNextEntryAsync(entry, cancellationToken);
        var offset = 0;
        while (offset < content.Length)
        {
            var count = Math.Min(1024 * 1024, content.Length - offset);
            await _zip.WriteAsync(content, offset, count, cancellationToken);
            offset += count;
        }

        await _zip.CloseEntryAsync(cancellationToken);
    }

    public async Task AddFileAsync(string storedName, string path, long size, long crc, CancellationToken cancellationToken)
    {
        var entry = EntryFor(storedName, size, crc);
        await _zip.PutNextEntryAsync(entry, cancellationToken);
        await using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 64, FileOptions.Asynchronous);
        var buffer = new byte[1024 * 64];
        while (true)
        {
            var count = await input.ReadAsync(buffer, cancellationToken);
            if (count == 0)
                break;

            await _zip.WriteAsync(buffer, 0, count, cancellationToken);
        }

        await _zip.CloseEntryAsync(cancellationToken);
    }

    public async Task FinishAsync(CancellationToken cancellationToken)
    {
        if (_finished)
            return;

        _finished = true;
        await _zip.FinishAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (!_finished)
        {
            _finished = true;
            await _zip.FinishAsync(CancellationToken.None);
        }

        await _zip.DisposeAsync();
    }

    public static long Checksum(byte[] content)
    {
        if (content.Length == 0)
            return 0;

        var crc = new Crc32();
        crc.Update(content);
        return crc.Value;
    }

    private ZipEntry EntryFor(string storedName, long size, long crc)
    {
        return new ZipEntry(NextName(CleanName(storedName)))
        {
            DateTime = DateTime.Now,
            Size = size,
            Crc = crc,
            CompressedSize = size,
            CompressionMethod = CompressionMethod.Stored
        };
    }

    private string NextName(string cleaned)
    {
        if (_names.Add(cleaned))
            return cleaned;

        var extension = Path.GetExtension(cleaned);
        var stem = Path.GetFileNameWithoutExtension(cleaned);
        if (string.IsNullOrEmpty(stem))
            stem = "file";

        for (var number = 2; ; number++)
        {
            var candidate = $"{stem} ({number}){extension}";
            if (_names.Add(candidate))
                return candidate;
        }
    }

    private static string CleanName(string stored)
    {
        var name = Path.GetFileName(stored.Trim());
        if (string.IsNullOrWhiteSpace(name) || name is "." or "..")
            return "file";

        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(name.Length);
        foreach (var character in name)
            builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);

        var cleaned = builder.ToString().Trim().Replace('\\', '_').Replace('/', '_');
        return string.IsNullOrWhiteSpace(cleaned) ? "file" : cleaned;
    }
}
