using System.Net;
using System.Text;

namespace Scribe.Server.Tests;

/// <summary>Queue-based <see cref="HttpMessageHandler"/> for mocking weed / Comfy / CivitAI HTTP.</summary>
internal sealed class QueueHttpHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> _responses = new();

    public List<HttpRequestMessage> Requests { get; } = [];

    public void Enqueue(HttpStatusCode status, string? body = null, string? mediaType = "application/json")
    {
        _responses.Enqueue(_ =>
        {
            var response = new HttpResponseMessage(status);
            if (body is not null)
            {
                response.Content = new StringContent(body, Encoding.UTF8, mediaType ?? "text/plain");
            }

            return response;
        });
    }

    public void Enqueue(Func<HttpRequestMessage, HttpResponseMessage> factory)
        => _responses.Enqueue(factory);

    public void EnqueueBytes(HttpStatusCode status, byte[] bytes, string mediaType = "application/octet-stream")
    {
        _responses.Enqueue(_ =>
        {
            var response = new HttpResponseMessage(status)
            {
                Content = new ByteArrayContent(bytes)
            };
            response.Content.Headers.ContentType =
                new System.Net.Http.Headers.MediaTypeHeaderValue(mediaType);
            return response;
        });
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Requests.Add(request);
        if (_responses.Count == 0)
        {
            throw new InvalidOperationException(
                $"No queued HTTP response for {request.Method} {request.RequestUri}");
        }

        return Task.FromResult(_responses.Dequeue()(request));
    }
}

internal static class TestHttp
{
    public static (HttpClient Client, QueueHttpHandler Handler) Create()
    {
        var handler = new QueueHttpHandler();
        return (new HttpClient(handler), handler);
    }
}
