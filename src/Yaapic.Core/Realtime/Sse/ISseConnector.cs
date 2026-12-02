using Yaapic.Domain.Http;

namespace Yaapic.Core.Realtime.Sse;

/// <summary>What a connector needs to open an event stream.</summary>
/// <param name="Url">The <c>http</c> or <c>https</c> URL.</param>
/// <param name="Headers">The request headers.</param>
/// <param name="ConnectTimeout">The connection timeout.</param>
/// <param name="LastEventId">The last event id to resume from; empty for none.</param>
public sealed record SseOpenRequest(Uri Url, IReadOnlyList<KeyValueEntry> Headers, TimeSpan ConnectTimeout, string LastEventId);

/// <summary>Opens event streams.</summary>
public interface ISseConnector
{
    /// <summary>Opens a stream.</summary>
    /// <param name="request">What to open.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The open stream.</returns>
    /// <exception cref="RealtimeConnectException">
    /// The server did not answer with an event stream; the message is "Server answered {status} {reason}" and the body excerpt holds the first 4 KiB of the body.
    /// </exception>
    Task<ISseStream> OpenAsync(SseOpenRequest request, CancellationToken ct);
}

/// <summary>An open event stream.</summary>
public interface ISseStream : IAsyncDisposable
{
    /// <summary>Gets the response body to read events from.</summary>
    Stream Body { get; }

    /// <summary>Gets the HTTP status code.</summary>
    int StatusCode { get; }
}
