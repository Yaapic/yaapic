using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.State;
using Yaapic.Localization;
using Yaapic.UI.Abstractions.Plugins;

namespace Yaapic.ViewModels.Plugins;

/// <summary>One contribution of a plugin, for the details and the consent dialog.</summary>
/// <param name="Kind">The kind label, such as "Importer".</param>
/// <param name="Name">The contribution name.</param>
public sealed record PluginContributionRow(string Kind, string Name)
{
    /// <summary>Gets the row as one line.</summary>
    public string Text => $"{Kind}: {Name}";
}

/// <summary>One plugin in the Plugins section.</summary>
public sealed partial class PluginItemViewModel : ObservableObject
{
    private readonly PluginsViewModel _owner;
    private bool _isEnabled;
    private bool _syncing;

    internal PluginItemViewModel(PluginEntry entry, PluginsViewModel owner)
    {
        Entry = entry;
        _owner = owner;
        var manifest = entry.Manifest;
        _isEnabled = entry.State == PluginState.Enabled;
        Name = manifest?.Name ?? entry.FolderName;
        Version = manifest?.Version.ToString() ?? "";
        Publisher = manifest is null ? "" : Strings.PluginPublisherNotVerified(manifest.Publisher);
        Description = manifest?.Description ?? "";
        Homepage = manifest?.Homepage ?? "";
        LocationText = LocationTextOf(entry.Location);
        StateText = entry.State switch
        {
            PluginState.Enabled => Strings.PluginStateEnabled,
            PluginState.Disabled => Strings.PluginStateDisabled,
            PluginState.NeedsReview => Strings.PluginStateNeedsReview,
            PluginState.Incompatible => Strings.PluginStateIncompatible,
            PluginState.Invalid => Strings.PluginStateInvalid,
            _ => Strings.PluginStateConflict,
        };
        CompatibilityText = manifest is null ? "" : Strings.PluginCompatibility(manifest.YaapicRange);
        Contributions = manifest is null ? [] : ContributionsOf(manifest);
        NetworkHosts = manifest is null
            ? []
            : [.. manifest.Network.Select(h => new PluginConsentLine(h.Text, entry.NewHosts.Contains(h.Text, StringComparer.OrdinalIgnoreCase)))];
        ApproveCommand = new AsyncRelayCommand(() => owner.ApproveAsync(this), () => CanApprove);
        RemoveCommand = new AsyncRelayCommand(() => owner.RemoveAsync(this));
    }

    /// <summary>Gets the catalog entry.</summary>
    public PluginEntry Entry { get; }

    /// <summary>Gets the plugin id.</summary>
    public string Id => Entry.Id;

    /// <summary>Gets the display name: the manifest name, else the folder name.</summary>
    public string Name { get; }

    /// <summary>Gets the version, empty without a manifest.</summary>
    public string Version { get; }

    /// <summary>Gets the publisher, marked as not verified.</summary>
    public string Publisher { get; }

    /// <summary>Gets the description.</summary>
    public string Description { get; }

    /// <summary>Gets the home page, empty when none.</summary>
    public string Homepage { get; }

    /// <summary>Gets where the plugin is installed, as text.</summary>
    public string LocationText { get; }

    /// <summary>Gets the plugin folder path.</summary>
    public string FolderPath => Entry.FolderPath;

    /// <summary>Gets the state.</summary>
    public PluginState State => Entry.State;

    /// <summary>Gets the state as text.</summary>
    public string StateText { get; }

    /// <summary>Gets the one-line reason of the state, empty when none.</summary>
    public string Reason => Entry.Reason ?? "";

    /// <summary>Gets the manifest or package problems.</summary>
    public IReadOnlyList<string> Problems => Entry.Problems;

    /// <summary>Gets the supported Yaapic versions as text.</summary>
    public string CompatibilityText { get; }

    /// <summary>Gets what the plugin contributes.</summary>
    public IReadOnlyList<PluginContributionRow> Contributions { get; }

    /// <summary>Gets the network hosts the plugin asks for; new ones are flagged.</summary>
    public IReadOnlyList<PluginConsentLine> NetworkHosts { get; }

    /// <summary>Gets the text shown when the plugin asks for no host.</summary>
    public string NoNetworkText => Strings.PluginNoNetwork;

    /// <summary>Gets the approve command.</summary>
    public IAsyncRelayCommand ApproveCommand { get; }

    /// <summary>Gets the remove command.</summary>
    public IAsyncRelayCommand RemoveCommand { get; }

    /// <summary>Gets the last toggle started by setting <see cref="IsEnabled"/>.</summary>
    public Task PendingToggle { get; private set; } = Task.CompletedTask;

    /// <summary>Gets a value indicating whether the plugin can be switched on or off.</summary>
    public bool CanToggle => Entry.State is PluginState.Enabled or PluginState.Disabled;

    /// <summary>Gets a value indicating whether the plugin can be approved.</summary>
    public bool CanApprove => Entry.State == PluginState.NeedsReview && Entry.Manifest is not null;

    /// <summary>Gets or sets a value indicating whether the plugin is enabled; setting it saves, and reverts on failure.</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value || _syncing)
            {
                return;
            }

            _isEnabled = value;
            OnPropertyChanged();
            PendingToggle = _owner.SetEnabledAsync(this, value);
        }
    }

    internal static string LocationTextOf(PluginLocation location) =>
        location == PluginLocation.Workspace ? Strings.PluginLocationWorkspace : Strings.PluginLocationUser;

    internal static IReadOnlyList<PluginContributionRow> ContributionsOf(PluginManifest manifest)
    {
        var c = manifest.Contributes;
        return
        [
            .. c.CodeGenerators.Select(static g => new PluginContributionRow(Strings.PluginKindCodeGenerator, g.Name)),
            .. c.Importers.Select(static i => new PluginContributionRow(Strings.PluginKindImporter, i.Name)),
            .. c.Exporters.Select(static e => new PluginContributionRow(Strings.PluginKindExporter, e.Name)),
            .. c.AuthMethods.Select(static a => new PluginContributionRow(Strings.PluginKindAuth, a.Name)),
            .. c.Snippets.Select(static s => new PluginContributionRow(Strings.PluginKindSnippet, s.Name)),
        ];
    }

    internal void Revert()
    {
        _syncing = true;
        _isEnabled = Entry.State == PluginState.Enabled;
        OnPropertyChanged(nameof(IsEnabled));
        _syncing = false;
    }
}
