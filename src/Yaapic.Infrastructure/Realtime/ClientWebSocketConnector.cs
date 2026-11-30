using System.Buffers;
using System.Net.Security;
using System.Net.WebSockets;
using Yaapic.Core.Certificates;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.WebSockets;
using Yaapic.Localization;

namespace Yaapic.Infrastructure.Realtime;

/// <summary>Connects WebSockets with the framework's <see cref="ClientWebSocket"/> (ADR 0026).</summary>
public sealed class ClientWebSocketConnector : IWebSocketConnector
{
    private const int DefaultMaxMessageBytes = 16 * 1024 * 1024;

    private readonly IClientCertificateProvider _certificates;
    private readonly int _maxMessageBytes;

    /// <summary>Initializes a new instance of the <see cref="ClientWebSocketConnector"/> class.</summary>
    /// <param name="certificates">Finds the client certificate to present.</param>
    public ClientWebSocketConnector(IClientCertificateProvider certificates)
        : this(certificates, DefaultMaxMessageBytes)
    {
    }

    internal ClientWebSocketConnector(IClientCertificateProvider certificates, int maxMessageBytes)
    {
        _certificates = certificates;
        _maxMessageBytes = maxMessageBytes;
    }

    /// <inheritdoc/>
    public async Task<IWebSocketConnection> ConnectAsync(WebSocketConnectRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var lookup = await _certificates.FindAsync(request.Url, ct).ConfigureAwait(false);
        if (lookup.Error is not null || (lookup.CacheKey is not null && lookup.Certificate is null))
        {
            throw new RealtimeConnectException(lookup.Error ?? "The client certificate could not be loaded");
        }

        var handler = new SocketsHttpHandler { ConnectTimeout = request.ConnectTimeout };
        if (lookup.Certificate is { } certificate)
        {
            handler.SslOptions = new SslClientAuthenticationOptions { ClientCertificates = [certificate] };
        }

        var invoker = new HttpMessageInvoker(handler, disposeHandler: true);
        var socket = new ClientWebSocket();
        try
        {
            socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(30);
            socket.Options.CollectHttpResponseDetails = true;
            foreach (var subprotocol in request.Subprotocols)
            {
                socket.Options.AddSubProtocol(subprotocol);
            }

            var skipped = new List<string>();
            foreach (var header in request.Headers)
            {
                if (IsReserved(header.Key))
                {
                    skipped.Add(header.Key);
                }
                else
                {
                    socket.Options.SetRequestHeader(header.Key, header.Value);
                }
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(request.ConnectTimeout);
            try
            {
                await socket.ConnectAsync(request.Url, invoker, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new RealtimeConnectException(Strings.RealtimeTimedOut((int)request.ConnectTimeout.TotalSeconds));
            }
            catch (WebSocketException e)
            {
                int? status = socket.HttpStatusCode == 0 ? null : (int)socket.HttpStatusCode;
                throw new RealtimeConnectException(e.Message, status);
            }

            return new Connection(socket, invoker, skipped, _maxMessageBytes);
        }
        catch
        {
            socket.Dispose();
            invoker.Dispose();
            throw;
        }
    }

    private static bool IsReserved(string name) =>
        name.Equals("Host", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Connection", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Upgrade", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("Sec-WebSocket-", StringComparison.OrdinalIgnoreCase);

    private sealed class Connection(ClientWebSocket socket, HttpMessageInvoker invoker, IReadOnlyList<string> skipped, int maxMessageBytes)
        : IWebSocketConnection
    {
        private readonly SemaphoreSlim _sendGate = new(1, 1);

        public string? Subprotocol => socket.SubProtocol;

        public IReadOnlyList<string> SkippedHeaders => skipped;

        public async Task SendAsync(RealtimeFrame frame, CancellationToken ct)
        {
            await _sendGate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await socket.SendAsync(
                    frame.Data, frame.IsBinary ? WebSocketMessageType.Binary : WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
            }
            finally
            {
                _sendGate.Release();
            }
        }

        public async Task<WebSocketReceive> ReceiveAsync(CancellationToken ct)
        {
            var buffer = ArrayPool<byte>.Shared.Rent(8192);
            try
            {
                using var message = new MemoryStream();
                while (true)
                {
                    var result = await socket.ReceiveAsync(buffer.AsMemory(), ct).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return new WebSocketReceive(null, (int?)socket.CloseStatus, socket.CloseStatusDescription, false);
                    }

                    if (message.Length + result.Count > maxMessageBytes)
                    {
                        return new WebSocketReceive(null, null, null, true);
                    }

                    message.Write(buffer, 0, result.Count);
                    if (result.EndOfMessage)
                    {
                        return new WebSocketReceive(
                            new RealtimeFrame(result.MessageType == WebSocketMessageType.Binary, message.ToArray()), null, null, false);
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        public async Task CloseAsync(int code, string reason, CancellationToken ct)
        {
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                await socket.CloseAsync((WebSocketCloseStatus)code, reason, ct).ConfigureAwait(false);
            }
            else
            {
                socket.Abort();
            }
        }

        public ValueTask DisposeAsync()
        {
            socket.Abort();
            socket.Dispose();
            invoker.Dispose();
            _sendGate.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
