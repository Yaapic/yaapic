using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Permissions;

/// <summary>A network host a plugin may reach: <c>host</c>, <c>host:port</c>, <c>*.domain</c>, an IPv4 or a bracketed IPv6 literal.</summary>
/// <param name="Text">The normalised pattern text.</param>
/// <param name="Host">The lower-case ASCII host, without the <c>*.</c> prefix and without IPv6 brackets.</param>
/// <param name="IsWildcard">Whether the pattern matches the sub-domains of <paramref name="Host"/> (not the host itself).</param>
/// <param name="Port">The only port allowed, or <see langword="null"/> for any port.</param>
/// <param name="IsIpLiteral">Whether <paramref name="Host"/> is an IP address.</param>
public sealed record HostPattern(string Text, string Host, bool IsWildcard, int? Port, bool IsIpLiteral)
{
    /// <summary>Parses and normalises a host pattern.</summary>
    /// <param name="text">The pattern as written in a manifest.</param>
    /// <param name="pattern">The parsed pattern, or <see langword="null"/> on failure.</param>
    /// <param name="error">The localised error, or <see langword="null"/> on success.</param>
    /// <returns><see langword="true"/> when the pattern is valid.</returns>
    public static bool TryParse(string? text, out HostPattern? pattern, out string? error)
    {
        pattern = null;
        var raw = text?.Trim() ?? "";
        if (raw.Length == 0 || raw == "*")
        {
            error = Strings.PluginHostEmpty;
            return false;
        }

        if (raw.Any(c => char.IsWhiteSpace(c) || c is '/' or '?' or '#' or '@' or '\\') || raw.Contains("://", StringComparison.Ordinal))
        {
            error = Strings.PluginHostScheme(raw);
            return false;
        }

        string hostPart;
        string? portPart = null;
        if (raw[0] == '[')
        {
            var close = raw.IndexOf(']', StringComparison.Ordinal);
            if (close < 0 || (close + 1 < raw.Length && raw[close + 1] != ':'))
            {
                error = Strings.PluginHostInvalid(raw);
                return false;
            }

            hostPart = raw[..(close + 1)];
            portPart = close + 1 < raw.Length ? raw[(close + 2)..] : null;
        }
        else
        {
            var colon = raw.LastIndexOf(':');
            if (colon >= 0 && raw.IndexOf(':', StringComparison.Ordinal) != colon)
            {
                error = Strings.PluginHostInvalid(raw);
                return false;
            }

            hostPart = colon >= 0 ? raw[..colon] : raw;
            portPart = colon >= 0 ? raw[(colon + 1)..] : null;
        }

        int? port = null;
        if (portPart is not null)
        {
            if (!int.TryParse(portPart, NumberStyles.None, CultureInfo.InvariantCulture, out var p) || p is < 1 or > 65535)
            {
                error = Strings.PluginHostPort(raw);
                return false;
            }

            port = p;
        }

        var wildcard = hostPart.StartsWith("*.", StringComparison.Ordinal);
        var name = wildcard ? hostPart[2..] : hostPart;
        if (name.Contains('*', StringComparison.Ordinal))
        {
            error = Strings.PluginHostWildcard(raw);
            return false;
        }

        if (wildcard && name.Split('.').Length < 2)
        {
            error = Strings.PluginHostWildcardLabels(raw);
            return false;
        }

        var normalised = Normalise(name);
        var bracketed = hostPart[0] == '[';
        if (normalised is null || (wildcard && IPAddress.TryParse(normalised, out _))
            || (bracketed && !(IPAddress.TryParse(normalised, out var v6) && v6.AddressFamily == AddressFamily.InterNetworkV6)))
        {
            error = Strings.PluginHostInvalid(raw);
            return false;
        }

        var isIp = IPAddress.TryParse(normalised, out var ip);
        var shown = isIp && ip!.AddressFamily == AddressFamily.InterNetworkV6 ? $"[{normalised}]" : normalised;
        var full = (wildcard ? "*." : "") + shown + (port is null ? "" : ":" + port.Value.ToString(CultureInfo.InvariantCulture));
        pattern = new HostPattern(full, normalised, wildcard, port, isIp);
        error = null;
        return true;
    }

    /// <summary>Tells whether a host and port are covered by this pattern.</summary>
    /// <param name="host">The host, for example <see cref="Uri.IdnHost"/>; IPv6 brackets are accepted.</param>
    /// <param name="port">The port.</param>
    /// <returns><see langword="true"/> when the pattern matches.</returns>
    public bool Matches(string host, int port)
    {
        if (Port is { } own && own != port)
        {
            return false;
        }

        var h = Normalise(host);
        if (h is null)
        {
            return false;
        }

        return IsWildcard
            ? h.Length > Host.Length + 1 && h.EndsWith("." + Host, StringComparison.Ordinal)
            : h == Host;
    }

    /// <summary>Gets the lower-case ASCII form of a host, or <see langword="null"/> when it is not a valid host name.</summary>
    internal static string? Normalise(string host)
    {
        var h = host.Trim();
        if (h.Length > 2 && h[0] == '[' && h[^1] == ']')
        {
            h = h[1..^1];
        }

        if (IPAddress.TryParse(h, out var ip))
        {
            return ip.ToString();
        }

        if (h.Length == 0 || h.Contains(':', StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            var ascii = new IdnMapping { UseStd3AsciiRules = true }.GetAscii(h).ToLowerInvariant();
            return ascii.Length <= 253 && ascii.Split('.').All(l => l.Length is >= 1 and <= 63) ? ascii : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
