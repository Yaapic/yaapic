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
        // shortcut: no session yet; M7-47 to M7-51 add a switch on the protocol that uses _services and _dialogs.
        _ = _dialogs;
        return null;
    }
}
