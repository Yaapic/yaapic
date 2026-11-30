using Yaapic.Core.Auth;
using Yaapic.Domain.Http;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Protocols;

/// <summary>Creates the protocol session of a request editor.</summary>
public interface IProtocolSessionFactory
{
    /// <summary>Gets the authenticator that resolves the pending authentication of a protocol request.</summary>
    IRequestAuthenticator Authenticator { get; }

    /// <summary>Creates the session of <paramref name="protocol"/> for <paramref name="editor"/>.</summary>
    /// <param name="protocol">The protocol; never <see cref="RequestProtocol.Http"/>.</param>
    /// <param name="editor">The editor that owns the session.</param>
    /// <returns>The session, or <see langword="null"/> when the protocol is not available in this build.</returns>
    ProtocolSessionViewModel? Create(RequestProtocol protocol, RequestEditorViewModel editor);
}
