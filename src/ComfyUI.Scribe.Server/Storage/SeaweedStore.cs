using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ComfyUI.Scribe.Server.Storage;

public sealed class SeaweedStore : IAsyncDisposable
{
    private static readonly Regex FidPattern = new("^[0-9]+,[0-9a-fA-F]+$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private readonly SeaweedOptions _options;
    private readonly HttpClient _http;
    private readonly Dictionary<string, string> _volumeUrls = new(StringComparer.Ordinal);
    private readonly object _volumeGate = new();

    public SeaweedStore(SeaweedOptions options)
    {
        _options = options;
        _http = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.None,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    public bool IsReady { get; private set; }

    public void MarkReady(bool ready)
    {
        IsReady = ready;
    }

    public async Task<bool> MasterLooksReadyAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var body = await GetTextAsync(_options.MasterUrl + "/cluster/status", timeout, cancellationToken);
        return body is not null && (body.Contains("Leader", StringComparison.OrdinalIgnoreCase) || body.Contains("IsLeader", StringComparison.Ordinal));
    }

    public async Task<bool> VolumeIsRegisteredAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var body = await GetTextAsync(_options.MasterUrl + "/dir/status", timeout, cancellationToken);
        return body is not null && body.Contains(_options.VolumeAddress, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<string> UploadAsync(byte[] content, string contentType, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(10));
        var token = timeout.Token;

        var assignUrl = _options.MasterUrl + "/dir/assign?collection=" + SeaweedOptions.Collection + "&replication=000&count=1";
        // A new volume server joins before its first volumes exist. Assign grows them and can answer 406 until that finishes.
        HttpResponseMessage? assignResponse = null;
        var assignBody = "";
        for (var attempt = 0; attempt < 40; attempt++)
        {
            assignResponse?.Dispose();
            assignResponse = await _http.GetAsync(assignUrl, token);
            assignBody = await assignResponse.Content.ReadAsStringAsync(token);
            if (assignResponse.IsSuccessStatusCode)
                break;
            if (attempt == 39)
                break;
            await Task.Delay(500, token);
        }

        using var assigned = assignResponse ?? throw new VolumeStorageException("Storage did not assign a file id.");
        if (!assigned.IsSuccessStatusCode)
            throw new VolumeStorageException("Storage did not assign a file id.");

        using var assign = JsonDocument.Parse(assignBody);
        var fid = assign.RootElement.TryGetProperty("fid", out var fidValue) ? fidValue.GetString() : null;
        var url = assign.RootElement.TryGetProperty("url", out var urlValue) ? urlValue.GetString() : null;
        if (!IsFid(fid) || string.IsNullOrWhiteSpace(url))
            throw new VolumeStorageException("Storage did not assign a file id.");

        Remember(fid!, url!);
        try
        {
            using var form = new MultipartFormDataContent();
            var part = new ByteArrayContent(content);
            part.Headers.ContentType = new MediaTypeHeaderValue(SafeMediaType(contentType));
            form.Add(part, "file", "blob");
            using var upload = await _http.PostAsync(FileUrl(url!, fid!), form, token);
            if (!upload.IsSuccessStatusCode)
                throw new VolumeStorageException("Storage did not accept the file.");
        }
        catch
        {
            try
            {
                await DeleteAsync(fid!, CancellationToken.None);
            }
            catch (Exception)
            {
            }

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
            return await ReadAllOnceAsync(fid, refresh: false, timeout.Token);
        }
        catch (HttpRequestException)
        {
            return await ReadAllOnceAsync(fid, refresh: true, timeout.Token);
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

    private async Task<byte[]> ReadAllOnceAsync(string fid, bool refresh, CancellationToken cancellationToken)
    {
        if (!IsFid(fid))
            throw new VolumeStorageException("Storage did not recognize the file.");

        var url = await FileUrlAsync(fid, refresh, cancellationToken);
        using var response = await _http.GetAsync(url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new VolumeStorageException("The file is not in storage.", StatusCodes.Status404NotFound);
        if (!response.IsSuccessStatusCode)
            throw new VolumeStorageException("Storage did not return the file.");

        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    private async Task<bool> DeleteOnceAsync(string fid, bool refresh, CancellationToken cancellationToken)
    {
        var url = await FileUrlAsync(fid, refresh, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Delete, url);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return true;
        return response.IsSuccessStatusCode;
    }

    private async Task<VolumeRead> OpenOnceAsync(string fid, string? range, bool refresh, CancellationToken cancellationToken)
    {
        var url = await FileUrlAsync(fid, refresh, cancellationToken);
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrWhiteSpace(range))
            request.Headers.TryAddWithoutValidation("Range", range);

        var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        return new VolumeRead(response);
    }

    private async Task<string> FileUrlAsync(string fid, bool refresh, CancellationToken cancellationToken)
    {
        var volumeId = fid.Split(',', 2)[0];
        if (!refresh)
        {
            lock (_volumeGate)
            {
                if (_volumeUrls.TryGetValue(volumeId, out var cached))
                    return FileUrl(cached, fid);
            }
        }

        var lookup = _options.MasterUrl + "/dir/lookup?volumeId=" + Uri.EscapeDataString(volumeId) + "&collection=" + SeaweedOptions.Collection;
        using var response = await _http.GetAsync(lookup, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new VolumeStorageException("Storage did not locate the file.");

        using var document = JsonDocument.Parse(body);
        if (!document.RootElement.TryGetProperty("locations", out var locations) || locations.GetArrayLength() == 0)
            throw new VolumeStorageException("Storage did not locate the file.");

        var location = locations[0];
        var url = location.TryGetProperty("url", out var urlValue) ? urlValue.GetString() : null;
        if (string.IsNullOrWhiteSpace(url))
            throw new VolumeStorageException("Storage did not locate the file.");

        Remember(fid, url);
        return FileUrl(url, fid);
    }

    private void Remember(string fid, string volumeUrl)
    {
        var volumeId = fid.Split(',', 2)[0];
        lock (_volumeGate)
            _volumeUrls[volumeId] = volumeUrl;
    }

    private async Task<string?> GetTextAsync(string url, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            using var response = await _http.GetAsync(url, limit.Token);
            if (!response.IsSuccessStatusCode)
                return null;
            return await response.Content.ReadAsStringAsync(limit.Token);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return null;
        }
    }

    private static string FileUrl(string volumeUrl, string fid)
    {
        var trimmed = volumeUrl.Trim();
        if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            trimmed = "http://" + trimmed;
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
