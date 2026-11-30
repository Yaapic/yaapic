using Grpc.Core;
using Grpc.Net.Client;
using Yaapic.Core.Certificates;
using Yaapic.Core.Grpc.Calls;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Core.Realtime;
using Yaapic.Domain.Http;
using Yaapic.Infrastructure.Realtime;

namespace Yaapic.Infrastructure.Grpc;

/// <summary>Calls gRPC methods with <c>Grpc.Net.Client</c> and byte-array marshallers (ADR 0003, ADR 0027).</summary>
public sealed class GrpcNetInvoker : IGrpcInvoker
{
    private const int MaxMessageSize = 16 * 1024 * 1024;
    private static readonly Marshaller<byte[]> Bytes = Marshallers.Create(static b => b, static b => b);

    private readonly IClientCertificateProvider _certificates;

    /// <summary>Initializes a new instance of the <see cref="GrpcNetInvoker"/> class.</summary>
    /// <param name="certificates">Finds the client certificate to present.</param>
    public GrpcNetInvoker(IClientCertificateProvider certificates) => _certificates = certificates;

    /// <inheritdoc/>
    public async Task<IGrpcCall> StartAsync(GrpcCallTarget target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        var lookup = await _certificates.FindAsync(target.Address, ct).ConfigureAwait(false);
        if (lookup.Error is not null || (lookup.CacheKey is not null && lookup.Certificate is null))
        {
            throw new RealtimeConnectException(lookup.Error ?? "The client certificate could not be loaded");
        }

        var handler = RealtimeHandlerFactory.Create(TimeSpan.FromSeconds(30), lookup.Certificate);
        handler.EnableMultipleHttp2Connections = true;
        var channel = GrpcChannel.ForAddress(
            target.Address,
            new GrpcChannelOptions
            {
                HttpHandler = handler,
                DisposeHttpClient = true,
                MaxSendMessageSize = MaxMessageSize,
                MaxReceiveMessageSize = MaxMessageSize,
            });
        var metadata = new Metadata();
        foreach (var entry in target.Metadata)
        {
            if (entry.Binary is not null)
            {
                metadata.Add(entry.Key, entry.Binary);
            }
            else
            {
                metadata.Add(entry.Key, entry.Text ?? string.Empty);
            }
        }

        DateTime? deadline = target.Deadline is { } span ? DateTime.UtcNow + span : null;
        var options = new CallOptions(metadata, deadline, ct);
        var type = target.Kind switch
        {
            MethodKind.Unary => MethodType.Unary,
            MethodKind.ServerStreaming => MethodType.ServerStreaming,
            MethodKind.ClientStreaming => MethodType.ClientStreaming,
            _ => MethodType.DuplexStreaming,
        };
        var method = new Method<byte[], byte[]>(type, target.ServiceFullName, target.MethodName, Bytes, Bytes);
        var call = new Call(channel, method, options, target.Kind);
        call.Begin();
        return call;
    }

    private sealed class Call : IGrpcCall
    {
        private readonly GrpcChannel _channel;
        private readonly CallInvoker _invoker;
        private readonly Method<byte[], byte[]> _method;
        private readonly CallOptions _options;
        private readonly MethodKind _kind;
        private IDisposable? _call;
        private Task<Metadata>? _headers;
        private Func<Status>? _status;
        private Func<Metadata>? _trailers;
        private IClientStreamWriter<byte[]>? _writer;
        private Func<CancellationToken, Task<byte[]?>>? _read;
        private Task<byte[]>? _unaryResponse;
        private bool _unaryRead;
        private Status _failure = global::Grpc.Core.Status.DefaultSuccess;
        private Metadata _failureTrailers = [];
        private bool _failed;
        // Unary and server-streaming calls start on the first write; a read loop started earlier waits for it.
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Call(GrpcChannel channel, Method<byte[], byte[]> method, CallOptions options, MethodKind kind)
        {
            _channel = channel;
            _invoker = channel.CreateCallInvoker();
            _method = method;
            _options = options;
            _kind = kind;
        }

        public GrpcStatus Status
        {
            get
            {
                var status = _failed ? _failure : SafeStatus();
                return new((int)status.StatusCode, status.Detail);
            }
        }

        public IReadOnlyList<KeyValueEntry> Trailers => Map(_failed ? _failureTrailers : SafeTrailers());

        public void Begin()
        {
            switch (_kind)
            {
                case MethodKind.ClientStreaming:
                    var client = _invoker.AsyncClientStreamingCall(_method, null, _options);
                    _call = client;
                    _writer = client.RequestStream;
                    Attach(client.ResponseHeadersAsync, client.GetStatus, client.GetTrailers);
                    _unaryResponse = client.ResponseAsync;
                    _read = ReadUnaryAsync;
                    break;
                case MethodKind.Bidi:
                    var duplex = _invoker.AsyncDuplexStreamingCall(_method, null, _options);
                    _call = duplex;
                    _writer = duplex.RequestStream;
                    Attach(duplex.ResponseHeadersAsync, duplex.GetStatus, duplex.GetTrailers);
                    _read = ct => ReadStreamAsync(duplex.ResponseStream, ct);
                    break;
            }

            if (_kind is MethodKind.ClientStreaming or MethodKind.Bidi)
            {
                _ready.TrySetResult();
            }
        }

        public async Task WriteAsync(byte[] message, CancellationToken ct)
        {
            try
            {
                switch (_kind)
                {
                    case MethodKind.Unary:
                        var unary = _invoker.AsyncUnaryCall(_method, null, _options, message);
                        _call = unary;
                        Attach(unary.ResponseHeadersAsync, unary.GetStatus, unary.GetTrailers);
                        _unaryResponse = unary.ResponseAsync;
                        _read = ReadUnaryAsync;
                        break;
                    case MethodKind.ServerStreaming:
                        var server = _invoker.AsyncServerStreamingCall(_method, null, _options, message);
                        _call = server;
                        Attach(server.ResponseHeadersAsync, server.GetStatus, server.GetTrailers);
                        _read = c => ReadStreamAsync(server.ResponseStream, c);
                        break;
                    default:
                        await _writer!.WriteAsync(message, ct).ConfigureAwait(false);
                        break;
                }
            }
            catch (RpcException)
            {
                // The status surfaces through ReadAsync.
            }
            finally
            {
                _ready.TrySetResult();
            }
        }

        public async Task CompleteAsync()
        {
            if (_writer is not null)
            {
                try
                {
                    await _writer.CompleteAsync().ConfigureAwait(false);
                }
                catch (RpcException)
                {
                    // The status surfaces through ReadAsync.
                }
            }
        }

        public async Task<byte[]?> ReadAsync(CancellationToken ct)
        {
            await _ready.Task.WaitAsync(ct).ConfigureAwait(false);
            if (_read is null)
            {
                return null;
            }

            try
            {
                // A unary response does not observe the token itself; the call is cancelled when the caller disposes it.
                return await _read(ct).WaitAsync(ct).ConfigureAwait(false);
            }
            catch (RpcException e)
            {
                _failed = true;
                _failure = e.Status;
                _failureTrailers = e.Trailers;
                return null;
            }
        }

        public async Task<IReadOnlyList<KeyValueEntry>> ResponseHeadersAsync()
        {
            if (_headers is null)
            {
                return [];
            }

            try
            {
                return Map(await _headers.ConfigureAwait(false));
            }
            catch (RpcException)
            {
                return [];
            }
        }

        public ValueTask DisposeAsync()
        {
            _call?.Dispose();
            _channel.Dispose();
            return ValueTask.CompletedTask;
        }

        private static List<KeyValueEntry> Map(Metadata metadata) =>
            [.. metadata.Select(m => new KeyValueEntry(m.Key, m.IsBinary ? Convert.ToBase64String(m.ValueBytes) : m.Value))];

        private static async Task<byte[]?> ReadStreamAsync(IAsyncStreamReader<byte[]> stream, CancellationToken ct) =>
            await stream.MoveNext(ct).ConfigureAwait(false) ? stream.Current : null;

        private void Attach(Task<Metadata> headers, Func<Status> status, Func<Metadata> trailers)
        {
            _headers = headers;
            _status = status;
            _trailers = trailers;
        }

        private Status SafeStatus()
        {
            try
            {
                return _status?.Invoke() ?? global::Grpc.Core.Status.DefaultSuccess;
            }
            catch (InvalidOperationException)
            {
                return global::Grpc.Core.Status.DefaultSuccess;
            }
        }

        private Metadata SafeTrailers()
        {
            try
            {
                return _trailers?.Invoke() ?? [];
            }
            catch (InvalidOperationException)
            {
                return [];
            }
        }

        private async Task<byte[]?> ReadUnaryAsync(CancellationToken ct)
        {
            if (_unaryRead)
            {
                return null;
            }

            _unaryRead = true;
            return await _unaryResponse!.WaitAsync(ct).ConfigureAwait(false);
        }
    }
}
