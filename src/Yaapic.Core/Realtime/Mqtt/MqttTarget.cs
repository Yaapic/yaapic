using System.Globalization;
using System.Security.Cryptography;
using Yaapic.Core.Variables;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.Core.Realtime.Mqtt;

/// <summary>Builds an <see cref="MqttConnectRequest"/> from an MQTT request.</summary>
public static class MqttTarget
{
    /// <summary>Resolves variables in the URL, client id and credentials and parses the broker address.</summary>
    /// <param name="request">An MQTT request.</param>
    /// <param name="variables">The variable source.</param>
    /// <returns>The connect request or the error, and the distinct unresolved variable names.</returns>
    /// <exception cref="ArgumentException">The request is not an MQTT request.</exception>
    public static (MqttConnectRequest? Request, string? Error, IReadOnlyList<string> Unresolved) Resolve(
        HttpRequestDefinition request, IVariableSource variables)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(variables);
        if (request.Protocol != RequestProtocol.Mqtt)
        {
            throw new ArgumentException("Only MQTT requests have an MQTT target.", nameof(request));
        }

        var options = request.Mqtt ?? MqttOptions.Default;
        List<string> unresolved = [];
        string Sub(string? text)
        {
            var r = VariableResolver.Resolve(text, variables);
            foreach (var name in r.Unresolved.Where(n => !unresolved.Contains(n)))
            {
                unresolved.Add(name);
            }

            return r.Text.Trim();
        }

        var url = Sub(request.Url);
        var clientId = Sub(options.ClientId);
        var username = Sub(options.Username);
        var password = Sub(options.Password);

        var text = url.Contains("://", StringComparison.Ordinal) ? url : "mqtt://" + url;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Host.Length == 0)
        {
            return (null, Strings.ProtocolInvalidUrl(url, request.Protocol.DisplayName()), unresolved);
        }

        bool tls;
        switch (uri.Scheme.ToLowerInvariant())
        {
            case "mqtt" or "tcp":
                tls = false;
                break;
            case "mqtts" or "ssl":
                tls = true;
                break;
            default:
                return (null, Strings.ProtocolInvalidUrl(url, request.Protocol.DisplayName()), unresolved);
        }

        var port = uri.IsDefaultPort || uri.Port < 0 ? (tls ? 8883 : 1883) : uri.Port;
        var display = new UriBuilder(tls ? "mqtts" : "mqtt", uri.Host, port).Uri;
        if (clientId.Length == 0)
        {
            clientId = "yaapic-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4));
        }

        var timeout = TimeSpan.FromSeconds(request.Settings.TimeoutSeconds > 0 ? request.Settings.TimeoutSeconds : 30);
        return (
            new MqttConnectRequest(
                uri.Host, port, tls, clientId, username.Length == 0 ? null : username, password.Length == 0 ? null : password,
                options.Version, options.KeepAliveSeconds, options.CleanSession, timeout, display),
            null,
            unresolved);
    }
}
