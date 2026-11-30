using Yaapic.Core.Auth;
using Yaapic.Domain.Http;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Protocols;

/// <summary>Creates the session of each protocol from the shared <see cref="ProtocolServices"/>.</summary>
/// <param name="services">The services the sessions use.</param>
/// <param name="dialogs">The dialog service the sessions use.</param>
public sealed class ProtocolSessionFactory(ProtocolServices services, IDialogService dialogs) : IProtocolSessionFactory
{
    private readonly ProtocolServices _services = services;
    private readonly IDialogService _dialogs = dialogs;

    /// <inheritdoc/>
    public IRequestAuthenticator Authenticator => _services.Authenticator;

    /// <inheritdoc/>
    public ProtocolSessionViewModel? Create(RequestProtocol protocol, RequestEditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        return protocol switch
        {
            RequestProtocol.WebSocket => new WebSocketSessionViewModel(editor, _services.WebSockets, _services.Time, _dialogs),
            RequestProtocol.Sse => new SseSessionViewModel(editor, _services.Sse, _services.Time, _dialogs),
            RequestProtocol.SocketIo => new SocketIoSessionViewModel(editor, _services.WebSockets, _services.Time, _dialogs),
            RequestProtocol.Mqtt => new MqttSessionViewModel(editor, _services.Mqtt, _services.Time, _dialogs),
            RequestProtocol.Grpc => new GrpcSessionViewModel(editor, _services, _dialogs),
            _ => null,
        };
    }
}
