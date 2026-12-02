using System.Net.Http.Headers;
using System.Text;
using Yaapic.Core.Certificates;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.Sse;
using Yaapic.Localization;

namespace Yaapic.Infrastructure.Realtime;

/// <summary>Opens server-sent event streams with <see cref="HttpClient"/> (ADR 0026).</summary>
/// <param name="certificates">Finds the client certificate to present.</param>
public sealed class HttpClientSseConnector(IClientCertificateProvider certificates) : ISseConnector
{
    private const int ExcerptBytes = 4096;

    /// <inheritdoc/>
    public async Task<ISseStream> OpenAsync(SseOpenRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var lookup = await certificates.FindAsync(request.Url, ct).ConfigureAwait(false);
        if (lookup.Error is not null || (lookup.CacheKey is not null && lookup.Certificate is null))
        {
            throw new RealtimeConnectException(lookup.Error ?? "The client certificate could not be loaded");
        }

        var handler = RealtimeHandlerFactory.Create(request.ConnectTimeout, lookup.Certificate);
        var client = new HttpClient(handler, disposeHandler: true) { Timeout = Timeout.InfiniteTimeSpan };
        HttpResponseMessage? response = null;
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Get, request.Url);
            foreach (var header in request.Headers)
            {
                if (header.Enabled)
                {
                    message.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }
            }

            if (!message.Headers.Contains("Accept"))
            {
                message.Headers.TryAddWithoutValidation("Accept", "text/event-stream");
            }

            if (!message.Headers.Contains("Cache-Control"))
            {
                message.Headers.TryAddWithoutValidation("Cache-Control", "no-cache");
            }

            if (request.LastEventId.Length > 0)
            {
                message.Headers.Remove("Last-Event-ID");
                message.Headers.TryAddWithoutValidation("Last-Event-ID", request.LastEventId);
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(request.ConnectTimeout);
            try
            {
                response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new RealtimeConnectException(Strings.RealtimeTimedOut((int)request.ConnectTimeout.TotalSeconds));
            }
            catch (HttpRequestException e)
            {
                throw new RealtimeConnectException(e.Message);
            }

            var status = (int)response.StatusCode;
            if (status is < 200 or > 299 || !string.Equals(response.Content.Headers.ContentType?.MediaType, "text/event-stream", StringComparison.OrdinalIgnoreCase))
            {
                throw new RealtimeConnectException(
                    $"Server answered {status} {response.ReasonPhrase}", status, await ReadExcerptAsync(response, ct).ConfigureAwait(false));
            }

            var body = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            return new EventStream(response, client, body, status);
        }
        catch
        {
            response?.Dispose();
            client.Dispose();
            throw;
        }
    }

    private static async Task<string> ReadExcerptAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var buffer = new byte[ExcerptBytes];
            var total = 0;
            while (total < buffer.Length)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(total), ct).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                total += read;
            }

            return Encoding.UTF8.GetString(buffer, 0, total);
        }
        catch (Exception e) when (e is HttpRequestException or IOException)
        {
            return string.Empty;
        }
    }

    private sealed class EventStream(HttpResponseMessage response, HttpClient client, Stream body, int status) : ISseStream
    {
        public Stream Body => body;

        public int StatusCode => status;

        public async ValueTask DisposeAsync()
        {
            await body.DisposeAsync().ConfigureAwait(false);
            response.Dispose();
            client.Dispose();
        }
    }
}
