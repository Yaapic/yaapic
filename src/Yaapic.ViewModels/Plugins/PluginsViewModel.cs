using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Plugins;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Storage;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;
using Yaapic.UI.Abstractions.Plugins;
using Yaapic.ViewModels.Console;

namespace Yaapic.ViewModels.Plugins;

/// <summary>The Plugins section: the list, the details, install, approve, enable, remove and the consent request (ADR 0033, 0034).</summary>
public sealed partial class PluginsViewModel : ObservableObject
{
    private readonly PluginManager _manager;
    private readonly PluginCatalog _catalog;
    private readonly IDialogService _dialogs;
    private readonly ConsoleViewModel _console;
    private readonly Func<bool> _hasWorkspace;
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;

    [ObservableProperty]
    private PluginItemViewModel? _selectedPlugin;

    [ObservableProperty]
    private bool _isBusy;

    /// <summary>Initializes a new instance of the <see cref="PluginsViewModel"/> class.</summary>
    /// <param name="manager">The plugin manager.</param>
    /// <param name="catalog">The plugin catalog.</param>
    /// <param name="dialogs">The dialog service.</param>
    /// <param name="console">The console that receives the messages.</param>
    /// <param name="hasWorkspace">Tells whether a workspace is open.</param>
    public PluginsViewModel(
        PluginManager manager,
        PluginCatalog catalog,
        IDialogService dialogs,
        ConsoleViewModel console,
        Func<bool> hasWorkspace)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(console);
        ArgumentNullException.ThrowIfNull(hasWorkspace);
        _manager = manager;
        _catalog = catalog;
        _dialogs = dialogs;
        _console = console;
        _hasWorkspace = hasWorkspace;
        catalog.Changed += (_, _) => Post(Rebuild);
    }

    /// <summary>Gets the installed plugins.</summary>
    public ObservableCollection<PluginItemViewModel> Plugins { get; } = [];

    /// <summary>Gets a value indicating whether no plugin is installed.</summary>
    public bool IsEmpty => Plugins.Count == 0;

    /// <summary>Gets the text shown when no plugin is installed.</summary>
    public string EmptyText => Strings.PluginsEmpty;

    /// <summary>Loads the catalog and shows it.</summary>
    /// <returns>A task that completes when the list is shown.</returns>
    public async Task LoadAsync()
    {
        await Guarded(() => _manager.ReloadAsync(CancellationToken.None));
        Rebuild();
    }

    /// <summary>Tells the view model that a workspace was opened or closed.</summary>
    public void NotifyWorkspaceChanged() => InstallForWorkspaceCommand.NotifyCanExecuteChanged();

    [RelayCommand]
    private Task InstallAsync() => InstallAsync(PluginLocation.User);

    [RelayCommand(CanExecute = nameof(CanInstallForWorkspace))]
    private Task InstallForWorkspaceAsync() => InstallAsync(PluginLocation.Workspace);

    private bool CanInstallForWorkspace() => _hasWorkspace();

    [RelayCommand]
    private async Task ReloadAsync()
    {
        await Guarded(() => _manager.ReloadAsync(CancellationToken.None));
    }

    internal Task ApproveAsync(PluginItemViewModel item) => Guarded(async () =>
    {
        if (item.Entry.Manifest is not { } manifest)
        {
            return;
        }

        var request = Consent(Strings.PluginApproveTitle(item.Name), manifest, item.Entry.Location, item.Entry.NewHosts, []);
        if (await _dialogs.ConfirmPluginAsync(request))
        {
            await _manager.ApproveAsync(item.Entry, CancellationToken.None);
        }
    });

    internal Task RemoveAsync(PluginItemViewModel item) => Guarded(async () =>
    {
        if (!await _dialogs.ConfirmDeleteAsync(item.Name))
        {
            return;
        }

        if (item.Entry.Location == PluginLocation.Workspace
            && !await _dialogs.ConfirmAsync(item.Name, Strings.PluginRemoveWorkspace))
        {
            return;
        }

        await _manager.RemoveAsync(item.Entry, CancellationToken.None);
    });

    internal async Task SetEnabledAsync(PluginItemViewModel item, bool enabled)
    {
        if (!await Guarded(() => _manager.SetEnabledAsync(item.Entry, enabled, CancellationToken.None)))
        {
            item.Revert();
        }
    }

    private Task InstallAsync(PluginLocation target) => Guarded(async () =>
    {
        if (await _dialogs.PickFileAsync(Strings.PluginInstallPick) is not { } path)
        {
            return;
        }

        var plan = await _manager.PrepareInstallAsync(path, target, CancellationToken.None);
        if (!plan.CanInstall || plan.Manifest is not { } manifest)
        {
            await _dialogs.ConfirmAsync(Strings.PluginInstallCannotTitle, string.Join(Environment.NewLine, plan.Problems));
            return;
        }

        var title = plan.Kind switch
        {
            PluginInstallKind.Update => Strings.PluginInstallTitleUpdate(manifest.Name, plan.PreviousVersion, manifest.Version),
            PluginInstallKind.Downgrade => Strings.PluginInstallTitleDowngrade(manifest.Name, plan.PreviousVersion, manifest.Version),
            PluginInstallKind.Reinstall => Strings.PluginInstallTitleReinstall(manifest.Name),
            _ => Strings.PluginInstallTitleNew(manifest.Name),
        };
        if (!await _dialogs.ConfirmPluginAsync(Consent(title, manifest, target, plan.NewHosts, plan.Warnings)))
        {
            return;
        }

        await _manager.InstallAsync(plan, CancellationToken.None);
        SelectedPlugin = Plugins.FirstOrDefault(p => p.Id == manifest.Id && p.Entry.Location == target) ?? SelectedPlugin;
        _console.AppendSystem(ConsoleLevel.Info, Strings.PluginInstallDone(manifest.Name, manifest.Version));
    });

    private static PluginConsentRequest Consent(
        string title,
        PluginManifest manifest,
        PluginLocation location,
        IReadOnlyList<string> newHosts,
        IReadOnlyList<string> warnings) => new(
        title,
        manifest.Name,
        manifest.Version.ToString(),
        Strings.PluginPublisherNotVerified(manifest.Publisher),
        PluginItemViewModel.LocationTextOf(location),
        [.. PluginItemViewModel.ContributionsOf(manifest).Select(static c => new PluginConsentLine(c.Text, false))],
        manifest.Network.Count == 0
            ? [new PluginConsentLine(Strings.PluginNoNetwork, false)]
            : [.. manifest.Network.Select(h => newHosts.Contains(h.Text, StringComparer.OrdinalIgnoreCase)
                ? new PluginConsentLine(Strings.PluginHostNew(h.Text), true)
                : new PluginConsentLine(h.Text, false))],
        string.Join(Environment.NewLine, [Strings.PluginConsentWarning, .. warnings]),
        Strings.PluginConsentConfirm);

    private async Task<bool> Guarded(Func<Task> action)
    {
        IsBusy = true;
        try
        {
            await action();
            return true;
        }
        catch (Exception ex) when (ex is StorageException or IOException or UnauthorizedAccessException
            or InvalidOperationException or PluginPackageException)
        {
            _console.AppendSystem(ConsoleLevel.Error, ex.Message);
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Rebuild()
    {
        var selected = SelectedPlugin?.Entry.StateKey;
        Plugins.Clear();
        foreach (var entry in _catalog.Plugins)
        {
            Plugins.Add(new PluginItemViewModel(entry, this));
        }

        SelectedPlugin = Plugins.FirstOrDefault(p => p.Entry.StateKey == selected) ?? Plugins.FirstOrDefault();
        OnPropertyChanged(nameof(IsEmpty));
    }

    private void Post(Action action)
    {
        if (_context is null)
        {
            action();
        }
        else
        {
            _context.Post(_ => action(), null);
        }
    }
}
