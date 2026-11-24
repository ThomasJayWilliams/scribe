using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;

namespace ComfyUI.Scribe.Server.Storage;

public sealed class VolumeFileResult : IActionResult
{
    private readonly SeaweedStore _store;
    private readonly string _fid;
    private readonly string _contentType;
    private readonly string? _downloadName;

    public VolumeFileResult(SeaweedStore store, string fid, string contentType, string? downloadName)
    {
        _store = store;
        _fid = fid;
        _contentType = contentType;
        _downloadName = downloadName;
    }

    public async Task ExecuteResultAsync(ActionContext context)
    {
        var response = context.HttpContext.Response;
        var cancellationToken = context.HttpContext.RequestAborted;
        var range = context.HttpContext.Request.Headers.Range.ToString();
        VolumeRead opened;
        try
        {
            opened = await _store.OpenAsync(_fid, string.IsNullOrWhiteSpace(range) ? null : range, cancellationToken);
        }
        catch (VolumeStorageException exception)
        {
            await WriteFailureAsync(response, exception, cancellationToken);
            return;
        }

        using (opened)
        {
            if (opened.StatusCode == StatusCodes.Status404NotFound)
            {
                response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            if (opened.StatusCode is not (StatusCodes.Status200OK or StatusCodes.Status206PartialContent or StatusCodes.Status416RangeNotSatisfiable))
            {
                response.StatusCode = StatusCodes.Status502BadGateway;
                return;
            }

            response.StatusCode = opened.StatusCode;
            response.ContentType = _contentType;
            response.Headers.CacheControl = "private, no-store";
            response.Headers.AcceptRanges = "bytes";
            if (!string.IsNullOrWhiteSpace(opened.ContentRange))
                response.Headers.ContentRange = opened.ContentRange;
            if (opened.ContentLength is long length)
                response.ContentLength = length;
            if (_downloadName is not null)
            {
                var disposition = new ContentDispositionHeaderValue("attachment")
                {
                    FileNameStar = _downloadName
                };
                response.Headers.ContentDisposition = disposition.ToString();
            }

            await opened.Body.CopyToAsync(response.Body, cancellationToken);
        }
    }

    private static async Task WriteFailureAsync(HttpResponse response, VolumeStorageException exception, CancellationToken cancellationToken)
    {
        if (response.HasStarted)
            return;

        response.StatusCode = exception.StatusCode;
        await response.WriteAsJsonAsync(new { error = exception.Message }, cancellationToken);
    }
}
