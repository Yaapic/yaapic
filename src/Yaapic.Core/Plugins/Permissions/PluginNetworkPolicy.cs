using System.Globalization;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Permissions;

/// <summary>Decides whether a plugin may reach a URL, from the host patterns the user granted.</summary>
public sealed class PluginNetworkPolicy
{
    /// <summary>Gets a policy without any granted host: it denies everything.</summary>
    public static PluginNetworkPolicy None { get; } = new([]);

    private readonly IReadOnlyList<HostPattern> _granted;

    /// <summary>Initializes a new instance of the <see cref="PluginNetworkPolicy"/> class.</summary>
    /// <param name="granted">The granted host patterns.</param>
    public PluginNetworkPolicy(IReadOnlyList<HostPattern> granted) => _granted = granted;

    /// <summary>Checks one URL.</summary>
    /// <param name="url">The URL the plugin wants to call.</param>
    /// <returns>Allowed, or denied with the reason.</returns>
    public PluginNetworkDecision Check(string url)
    {
        // On Unix a rooted path such as "/x" parses as an absolute file URI, so rule it out first.
        if (url.StartsWith('/') || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return PluginNetworkDecision.Denied(Strings.PluginNetNotAbsolute(url));
        }

        var host = HostPattern.Normalise(uri.Host) ?? uri.Host;
        var loopback = host is "localhost" or "127.0.0.1" or "::1";
        if (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && loopback))
        {
            return PluginNetworkDecision.Denied(Strings.PluginNetHttpsOnly(url));
        }

        if (_granted.Any(p => p.Matches(host, uri.Port)))
        {
            return PluginNetworkDecision.Allowed;
        }

        var shown = uri.IsDefaultPort ? uri.Host : uri.Host + ":" + uri.Port.ToString(CultureInfo.InvariantCulture);
        return PluginNetworkDecision.Denied(Strings.PluginNetDenied(shown));
    }

    /// <summary>Lists the declared patterns that are not granted yet.</summary>
    /// <param name="declared">The patterns a manifest declares.</param>
    /// <param name="granted">The patterns the user approved.</param>
    /// <returns>The normalised declared patterns missing from <paramref name="granted"/>, in declared order.</returns>
    public static IReadOnlyList<string> NewHosts(IReadOnlyList<string> declared, IReadOnlyList<string> granted)
    {
        var known = granted.Select(Normalise).ToHashSet(StringComparer.Ordinal);
        return declared.Select(Normalise).Where(t => !known.Contains(t)).ToList();
    }

    private static string Normalise(string text) =>
        HostPattern.TryParse(text, out var p, out _) ? p!.Text : text.Trim().ToLowerInvariant();
}
