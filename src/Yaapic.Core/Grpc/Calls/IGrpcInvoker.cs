using Yaapic.Core.Grpc.Schema;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Grpc.Calls;

/// <summary>What an invoker needs to start one call.</summary>
/// <param name="Address">The server address (scheme and authority).</param>
/// <param name="ServiceFullName">The fully qualified service name.</param>
/// <param name="MethodName">The method name.</param>
/// <param name="Kind">The streaming shape of the method.</param>
/// <param name="Metadata">The request metadata.</param>
/// <param name="Deadline">The deadline, or null for none.</param>
public sealed record GrpcCallTarget(
    Uri Address, string ServiceFullName, string MethodName, MethodKind Kind, IReadOnlyList<GrpcMetadataEntry> Metadata, TimeSpan? Deadline);

/// <summary>The byte-level gRPC call port (ADR 0027).</summary>
public interface IGrpcInvoker
{
    /// <summary>Starts a call.</summary>
    /// <param name="target">The call target.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The started call.</returns>
    /// <exception cref="Yaapic.Core.Realtime.RealtimeConnectException">The call could not be started.</exception>
    Task<IGrpcCall> StartAsync(GrpcCallTarget target, CancellationToken ct);
}

/// <summary>One running gRPC call. For unary and server-streaming calls the first write carries the only request message.</summary>
public interface IGrpcCall : IAsyncDisposable
{
    /// <summary>Gets the final status; valid once <see cref="ReadAsync"/> returned null.</summary>
    GrpcStatus Status { get; }

    /// <summary>Gets the response trailers; valid once <see cref="ReadAsync"/> returned null.</summary>
    IReadOnlyList<KeyValueEntry> Trailers { get; }

    /// <summary>Writes one request message.</summary>
    /// <param name="message">The encoded message.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task that completes when the message was sent.</returns>
    Task WriteAsync(byte[] message, CancellationToken ct);

    /// <summary>Ends the request stream.</summary>
    /// <returns>A task that completes when the stream is ended.</returns>
    Task CompleteAsync();

    /// <summary>Reads the next response message.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The message, or null at the end of the call and on an RPC error (it never throws for a gRPC status).</returns>
    Task<byte[]?> ReadAsync(CancellationToken ct);

    /// <summary>Gets the response headers.</summary>
    /// <returns>The headers.</returns>
    Task<IReadOnlyList<KeyValueEntry>> ResponseHeadersAsync();
}

/// <summary>The outcome of a finished call.</summary>
/// <param name="Status">The final status.</param>
/// <param name="Headers">The response headers.</param>
/// <param name="Trailers">The response trailers.</param>
/// <param name="Duration">The elapsed time.</param>
/// <param name="ResponseJson">The response as JSON for unary and client-streaming calls, else null.</param>
/// <param name="ResponseBytes">The total size of the response messages.</param>
public sealed record GrpcCallResult(
    GrpcStatus Status, IReadOnlyList<KeyValueEntry> Headers, IReadOnlyList<KeyValueEntry> Trailers, TimeSpan Duration, string? ResponseJson,
    long ResponseBytes);
