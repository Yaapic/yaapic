namespace Yaapic.Core.Plugins.Permissions;

/// <summary>The outcome of a plugin network check.</summary>
/// <param name="IsAllowed">Whether the call may go ahead.</param>
/// <param name="Reason">The localised reason when denied, otherwise <see langword="null"/>.</param>
public sealed record PluginNetworkDecision(bool IsAllowed, string? Reason)
{
    /// <summary>Gets the decision that lets the call through.</summary>
    public static PluginNetworkDecision Allowed { get; } = new(true, null);

    /// <summary>Creates a denial.</summary>
    /// <param name="reason">Why the call is denied.</param>
    /// <returns>The denial.</returns>
    public static PluginNetworkDecision Denied(string reason) => new(false, reason);
}
