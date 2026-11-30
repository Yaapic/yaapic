using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace Yaapic.Infrastructure.Realtime;

/// <summary>Builds the per-connection handler of the realtime connectors.</summary>
internal static class RealtimeHandlerFactory
{
    /// <summary>Creates a handler that presents the client certificate, if any.</summary>
    /// <param name="connectTimeout">The connection timeout.</param>
    /// <param name="certificate">The client certificate to present.</param>
    /// <returns>The handler, owned by the caller.</returns>
    public static SocketsHttpHandler Create(TimeSpan connectTimeout, X509Certificate2? certificate)
    {
        var handler = new SocketsHttpHandler { ConnectTimeout = connectTimeout };
        if (certificate is not null)
        {
            handler.SslOptions = new SslClientAuthenticationOptions { ClientCertificates = [certificate] };
        }

        return handler;
    }
}
