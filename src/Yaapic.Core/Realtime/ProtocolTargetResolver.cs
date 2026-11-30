using Yaapic.Core.Auth;
using Yaapic.Core.Http;
using Yaapic.Core.Variables;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.Core.Realtime;

/// <summary>Turns a protocol request into the <see cref="ProtocolTarget"/> a connector needs.</summary>
public static class ProtocolTargetResolver
{
    /// <summary>Resolves variables, parameters and authentication, and normalizes the URL scheme.</summary>
    /// <param name="request">A WebSocket, SSE, Socket.IO or gRPC request.</param>
    /// <param name="variables">The variable source.</param>
    /// <param name="authenticator">Applies the pending authentication.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The target, or the reason it could not be built.</returns>
    /// <exception cref="ArgumentException">The request is an HTTP or MQTT request.</exception>
    public static async Task<ProtocolTargetResult> ResolveAsync(
        HttpRequestDefinition request, IVariableSource variables, IRequestAuthenticator authenticator, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(variables);
        ArgumentNullException.ThrowIfNull(authenticator);
        if (request.Protocol is RequestProtocol.Http or RequestProtocol.Mqtt)
        {
            throw new ArgumentException("Only WebSocket, SSE, Socket.IO and gRPC requests have a protocol target.", nameof(request));
        }

        var name = request.Protocol.DisplayName();
        if (request.Auth.Kind == AuthKind.Digest)
        {
            return ProtocolTargetResult.Failed(Strings.ProtocolDigestUnsupported(name));
        }

        var method = request.Protocol == RequestProtocol.Grpc ? HttpMethodKind.Post : HttpMethodKind.Get;
        // RequestResolver would default a missing scheme to http; WebSocket defaults to ws.
        var rawUrl = VariableResolver.Resolve(request.Url, variables).Text.Trim();
        var url0 = request.Protocol == RequestProtocol.WebSocket && rawUrl.Length > 0 && !rawUrl.Contains("://", StringComparison.Ordinal)
            ? "ws://" + rawUrl
            : request.Url;
        var resolved = RequestResolver.Resolve(request with { Url = url0, Method = method, Body = RequestBody.None }, variables);
        if (resolved.PendingAuth is not null)
        {
            AuthenticationResult auth;
            try
            {
                auth = await authenticator.AuthenticateAsync(resolved, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return ProtocolTargetResult.Failed(ex.Message);
            }

            if (auth.Request is null)
            {
                return ProtocolTargetResult.Failed(auth.ErrorMessage ?? Strings.AuthNotAvailable);
            }

            resolved = auth.Request;
        }

        var url = Normalize(resolved.Url, request.Protocol);
        if (url is null)
        {
            return ProtocolTargetResult.Failed(Strings.ProtocolInvalidUrl(resolved.Url, name));
        }

        var timeout = TimeSpan.FromSeconds(request.Settings.TimeoutSeconds > 0 ? request.Settings.TimeoutSeconds : 30);
        return ProtocolTargetResult.Ok(new(url, resolved.Headers, timeout, resolved.Unresolved));
    }

    private static Uri? Normalize(string text, RequestProtocol protocol)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var scheme = uri.Scheme.ToLowerInvariant();
        var target = protocol switch
        {
            RequestProtocol.WebSocket => scheme switch { "ws" or "wss" => scheme, "http" => "ws", "https" => "wss", _ => null },
            RequestProtocol.Sse => scheme is "http" or "https" ? scheme : null,
            RequestProtocol.SocketIo => scheme is "http" or "https" or "ws" or "wss" ? scheme : null,
            RequestProtocol.Grpc => scheme switch { "http" or "https" => scheme, "grpc" => "http", "grpcs" => "https", _ => null },
            _ => null,
        };
        return target is null ? null : new UriBuilder(uri) { Scheme = target, Port = uri.IsDefaultPort ? -1 : uri.Port }.Uri;
    }
}
