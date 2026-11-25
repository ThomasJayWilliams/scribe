using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using ConfyUI.Scribe.Server;

namespace ComfyUI.Scribe.Server.Storage;

public sealed class SeaweedStore : IAsyncDisposable
{
    private static readonly Regex FidPattern =
        new("^[0-9]+,[0-9a-fA-F]+$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private readonly SeaweedOptions _options;
    private readonly SeaweedAPIWrapper _wrapper;

    public SeaweedStore(SeaweedOptions options,
        SeaweedAPIWrapper wrapper)
    {
        _options = options;
        _wrapper = wrapper;
    }

    public async Task<string> UploadAsync(byte[] content, string collection,
        string contentType, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(collection))
        {
            collection = StorageConstants.AssetsCollection;
        }

        var assigned = await _wrapper.AssignAsync(collection, cancellationToken);

        try
        {
            using var form = new MultipartFormDataContent();
            var part = new ByteArrayContent(content);

            part.Headers.ContentType = new MediaTypeHeaderValue(SafeMediaType(contentType));
            form.Add(part, "file", "blob");

            using var upload = await _http.PostAsync(FileUrl(assigned.URL!, assigned.FId!), form, cancellationToken);

            if (!upload.IsSuccessStatusCode)
            {
                throw new VolumeStorageException("Storage did not accept the file.");
            }
        }
        catch
        {
            try
            {
                await DeleteAsync(fid!, CancellationToken.None);
            }
            catch (Exception) { }

            throw;
        }

        return fid!;
    }

    public async Task<byte[]> ReadAllAsync(string fid, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        timeout.CancelAfter(TimeSpan.FromMinutes(10));

        try
        {
            return await ReadAllOnceAsync(fid, timeout.Token);
        }
        catch (HttpRequestException)
        {
            return await ReadAllOnceAsync(fid, timeout.Token);
        }
    }

    public async Task<bool> DeleteAsync(string fid, CancellationToken cancellationToken)
    {
        if (!IsFid(fid))
            return false;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(10));
        try
        {
            return await DeleteOnceAsync(fid, refresh: false, timeout.Token);
        }
        catch (HttpRequestException)
        {
            return await DeleteOnceAsync(fid, refresh: true, timeout.Token);
        }
    }

    public async Task<VolumeRead> OpenAsync(string fid, string? range, CancellationToken cancellationToken)
    {
        if (!IsFid(fid))
            throw new VolumeStorageException("Storage did not recognize the file.");

        try
        {
            return await OpenOnceAsync(fid, range, refresh: false, cancellationToken);
        }
        catch (HttpRequestException)
        {
            return await OpenOnceAsync(fid, range, refresh: true, cancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();
        await Task.CompletedTask;
    }

    private async Task<byte[]> ReadAllOnceAsync(string fid, CancellationToken cancellationToken)
    {
        if (!IsFid(fid))
        {
            throw new VolumeStorageException("Storage did not recognize the file.");
        }

        var url = await FileUrlAsync(fid, cancellationToken);

        using var response = await _http.GetAsync(url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new VolumeStorageException("The file is not in storage.", StatusCodes.Status404NotFound);
        if (!response.IsSuccessStatusCode)
            throw new VolumeStorageException("Storage did not return the file.");

        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    private async Task<bool> DeleteOnceAsync(string fid, bool refresh, CancellationToken cancellationToken)
    {
        var url = await FileUrlAsync(fid, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Delete, url);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return true;
        return response.IsSuccessStatusCode;
    }

    private async Task<VolumeRead> OpenOnceAsync(string fid, string? range, bool refresh, CancellationToken cancellationToken)
    {
        var url = await FileUrlAsync(fid, cancellationToken);
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrWhiteSpace(range))
            request.Headers.TryAddWithoutValidation("Range", range);

        var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        return new VolumeRead(response);
    }

    private async Task<string> FileUrlAsync(string fid, CancellationToken cancellationToken)
    {
        var volumeId = fid.Split(',', 2)[0];
        var lookup = _options.MasterUrl +
            "/dir/lookup?volumeId=" +
            Uri.EscapeDataString(volumeId) +
            "&collection=" +
            StorageConstants.AssetsCollection;

        using var response = await _http.GetAsync(lookup, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new VolumeStorageException("Storage did not locate the file.");
        }

        using var document = JsonDocument.Parse(body);

        if (!document.RootElement.TryGetProperty("locations", out var locations) ||
            locations.GetArrayLength() == 0)
        {
            throw new VolumeStorageException("Storage did not locate the file.");
        }

        var location = locations[0];
        var url = location.TryGetProperty("url", out var urlValue) ? urlValue.GetString() : null;

        if (string.IsNullOrWhiteSpace(url))
        {
            throw new VolumeStorageException("Storage did not locate the file.");
        }

        return FileUrl(url, fid);
    }

    private static string FileUrl(string volumeUrl, string fid)
    {
        var trimmed = volumeUrl.Trim();

        if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "http://" + trimmed;
        }

        return trimmed.TrimEnd('/') + "/" + fid;
    }

    private static bool IsFid(string? fid)
    {
        return fid is not null && FidPattern.IsMatch(fid);
    }

    private static string SafeMediaType(string? contentType)
    {
        var type = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType.Split(';', 2)[0].Trim();
        try
        {
            return new MediaTypeHeaderValue(type).MediaType ?? "application/octet-stream";
        }
        catch (FormatException)
        {
            return "application/octet-stream";
        }
    }
}

public sealed class VolumeRead : IDisposable
{
    private readonly HttpResponseMessage _response;

    public VolumeRead(HttpResponseMessage response)
    {
        _response = response;
        StatusCode = (int)response.StatusCode;
        ContentLength = response.Content.Headers.ContentLength;
        ContentRange = response.Content.Headers.ContentRange?.ToString();
        Body = response.Content.ReadAsStream();
    }

    public int StatusCode { get; }

    public long? ContentLength { get; }

    public string? ContentRange { get; }

    public Stream Body { get; }

    public void Dispose()
    {
        _response.Dispose();
    }
}
