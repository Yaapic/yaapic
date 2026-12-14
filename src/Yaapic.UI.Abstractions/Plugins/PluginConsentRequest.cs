namespace Yaapic.UI.Abstractions.Plugins;

/// <summary>One line of a plugin consent dialog.</summary>
/// <param name="Text">The line text.</param>
/// <param name="IsNew">Whether the line is new since the last approval and should be highlighted.</param>
public sealed record PluginConsentLine(string Text, bool IsNew);

/// <summary>What the user is asked to approve before a plugin is installed or approved.</summary>
/// <param name="Title">The dialog title.</param>
/// <param name="PluginName">The plugin name.</param>
/// <param name="Version">The plugin version.</param>
/// <param name="Publisher">The publisher text, already marked as not verified.</param>
/// <param name="LocationText">Where the plugin is installed.</param>
/// <param name="Contributions">What the plugin adds, one line each.</param>
/// <param name="NetworkHosts">The hosts the plugin may reach, or one line saying it has no network access.</param>
/// <param name="Warning">The consent text.</param>
/// <param name="ConfirmText">The text of the confirm button.</param>
public sealed record PluginConsentRequest(
    string Title,
    string PluginName,
    string Version,
    string Publisher,
    string LocationText,
    IReadOnlyList<PluginConsentLine> Contributions,
    IReadOnlyList<PluginConsentLine> NetworkHosts,
    string Warning,
    string ConfirmText)
{
    /// <summary>Gets every part of the request as plain lines, for dialogs that cannot show a rich layout.</summary>
    public string PlainText => string.Join(
        Environment.NewLine,
        [
            $"{PluginName} {Version}",
            Publisher,
            LocationText,
            .. Contributions.Select(static c => c.Text),
            .. NetworkHosts.Select(static h => h.Text),
            Warning,
        ]);
}
