using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Domain.Collections;
using Yaapic.Localization;
using Yaapic.ViewModels.Collections;
using Yaapic.ViewModels.Flows;
using Yaapic.ViewModels.LoadTesting;
using Yaapic.ViewModels.Mocks;
using Yaapic.ViewModels.Monitors;
using Yaapic.ViewModels.Plugins;
using Yaapic.ViewModels.Runner;

namespace Yaapic.ViewModels.Shell;

public sealed partial class ShellViewModel
{
    private readonly List<IAsyncDisposable> _ownedAsyncResources = [];
    private readonly HashSet<ShellSection> _detached = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRequestsSection))]
    [NotifyPropertyChangedFor(nameof(IsRunnerSection))]
    [NotifyPropertyChangedFor(nameof(IsLoadTestSection))]
    [NotifyPropertyChangedFor(nameof(IsMockServersSection))]
    [NotifyPropertyChangedFor(nameof(IsMonitorsSection))]
    [NotifyPropertyChangedFor(nameof(IsFlowsSection))]
    [NotifyPropertyChangedFor(nameof(IsPluginsSection))]
    [NotifyPropertyChangedFor(nameof(IsAssistantVisible))]
    [NotifyPropertyChangedFor(nameof(IsCollectionsSelected))]
    [NotifyPropertyChangedFor(nameof(IsHistorySelected))]
    private ShellSection _section = ShellSection.Requests;

    /// <summary>Gets a value indicating whether the main area shows the requests.</summary>
    public bool IsRequestsSection => Section == ShellSection.Requests;

    /// <summary>Gets a value indicating whether the main area shows the Runner.</summary>
    public bool IsRunnerSection => Section == ShellSection.Runner;

    /// <summary>Gets a value indicating whether the main area shows the load test tool.</summary>
    public bool IsLoadTestSection => Section == ShellSection.LoadTest;

    /// <summary>Gets a value indicating whether the main area shows the mock servers.</summary>
    public bool IsMockServersSection => Section == ShellSection.MockServers;

    /// <summary>Gets a value indicating whether the main area shows the monitors.</summary>
    public bool IsMonitorsSection => Section == ShellSection.Monitors;

    /// <summary>Gets a value indicating whether the main area shows the flows.</summary>
    public bool IsFlowsSection => Section == ShellSection.Flows;

    /// <summary>Gets the Flows section view model; null until <see cref="AttachFlows"/> is called.</summary>
    public FlowsViewModel? Flows { get; private set; }

    /// <summary>Gets a value indicating whether <see cref="AttachFlows"/> was called.</summary>
    public bool HasFlows => Flows is not null;

    /// <summary>Hands the shell the Flows section view model, which lives as long as the shell; the composition root calls it once.</summary>
    /// <param name="flows">The Flows section.</param>
    /// <exception cref="InvalidOperationException">Already attached.</exception>
    public void AttachFlows(FlowsViewModel flows)
    {
        ArgumentNullException.ThrowIfNull(flows);
        if (HasFlows)
        {
            throw new InvalidOperationException("The Flows section is already attached.");
        }

        Flows = flows;
        flows.OpenRequestRequested += (_, id) =>
        {
            Collections.OpenRequest(id);
            // A request opened from a flow offers and colours the flow variables its node sees, until it is opened from another flow node.
            if (Tabs.Tabs.FirstOrDefault(t => t.Id == id) is { } tab)
            {
                var (variables, reasons) = flows.FlowVariablesFor(id);
                tab.Variables.SetFlowVariables(variables, reasons.Count > 0 ? reasons : null);
            }
        };
        Collections.Refreshed += (_, _) => flows.SetTree(Collections.Tree);
        flows.SetTree(Collections.Tree);
        OnPropertyChanged(nameof(Flows));
        OnPropertyChanged(nameof(HasFlows));
        ShowFlowsCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Shows the flows in the main area and loads their list the first time; does nothing when the section is not attached.</summary>
    /// <returns>A task that completes when the list is loaded.</returns>
    public async Task RequestFlowsAsync()
    {
        if (Flows is null)
        {
            return;
        }

        Section = ShellSection.Flows;
        await Flows.EnsureLoadedAsync();
    }

    [RelayCommand(CanExecute = nameof(HasFlows))]
    private Task ShowFlowsAsync() => RequestFlowsAsync();

    /// <summary>Gets a value indicating whether the main area shows the plugins manager.</summary>
    public bool IsPluginsSection => Section == ShellSection.Plugins;

    /// <summary>Gets the Plugins section view model; null until <see cref="AttachPlugins"/> is called.</summary>
    public PluginsViewModel? Plugins { get; private set; }

    /// <summary>Gets a value indicating whether <see cref="AttachPlugins"/> was called.</summary>
    public bool HasPlugins => Plugins is not null;

    /// <summary>Hands the shell the Plugins section view model, which lives as long as the shell; the composition root calls it once.</summary>
    /// <param name="plugins">The Plugins section.</param>
    /// <exception cref="InvalidOperationException">Already attached.</exception>
    public void AttachPlugins(PluginsViewModel plugins)
    {
        ArgumentNullException.ThrowIfNull(plugins);
        if (HasPlugins)
        {
            throw new InvalidOperationException("The Plugins section is already attached.");
        }

        Plugins = plugins;
        OnPropertyChanged(nameof(Plugins));
        OnPropertyChanged(nameof(HasPlugins));
        ShowPluginsCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Shows the plugins manager in the main area; does nothing when the section is not attached.</summary>
    public void RequestPlugins()
    {
        if (Plugins is not null)
        {
            Section = ShellSection.Plugins;
        }
    }

    [RelayCommand(CanExecute = nameof(HasPlugins))]
    private void ShowPlugins() => RequestPlugins();

    /// <summary>Gets a value indicating whether the Collections rail entry is the selected one.</summary>
    public bool IsCollectionsSelected => IsRequestsSection && Mode == SidebarMode.Collections;

    /// <summary>Gets a value indicating whether the History rail entry is the selected one.</summary>
    public bool IsHistorySelected => IsRequestsSection && Mode == SidebarMode.History;

    /// <summary>Raised when the platform must open the window of a detached section, or activate it when it is open.</summary>
    public event EventHandler<ShellSection>? DetachedWindowRequested;

    /// <summary>Raised when a section returns to the main window; the platform closes its window when it is still open.</summary>
    public event EventHandler<ShellSection>? Redocked;

    /// <summary>Gets a value indicating whether the Monitors view is in its own window.</summary>
    public bool IsMonitorsDetached => IsDetached(ShellSection.Monitors);

    /// <summary>Gets the tooltip and accessible name of the Monitors rail entry.</summary>
    public string MonitorsRailText => IsMonitorsDetached ? Strings.MonitorDetachedRail : Strings.MonitorTitle;

    /// <summary>Gets the Runner view model; null until <see cref="AttachAutomation"/> is called.</summary>
    public RunnerViewModel? Runner { get; private set; }

    /// <summary>Gets the load test view model; null until <see cref="AttachAutomation"/> is called.</summary>
    public LoadTestViewModel? LoadTest { get; private set; }

    /// <summary>Gets the mock servers view model; null until <see cref="AttachAutomation"/> is called.</summary>
    public MockServersViewModel? Mocks { get; private set; }

    /// <summary>Gets the monitors view model; null until <see cref="AttachAutomation"/> is called.</summary>
    public MonitorsViewModel? Monitors { get; private set; }

    /// <summary>Gets a value indicating whether <see cref="AttachAutomation"/> was called.</summary>
    public bool CanAutomate => Runner is not null;

    /// <summary>Gets the status bar text of the Runner: its name when idle, the name and the progress while running.</summary>
    public string RunnerStatusText => Runner is { IsRunning: true } r ? $"{Strings.RunnerStatusBar} {r.ProgressText}" : Strings.RunnerStatusBar;

    /// <summary>Gets the status bar text of the mock servers; empty hides the item.</summary>
    public string MocksStatusText => Mocks?.RunningText ?? "";

    /// <summary>Gets the status bar text of the monitors; empty hides the item.</summary>
    public string MonitorsStatusText => Monitors?.FailingText ?? "";

    /// <summary>Hands the shell the tool view models, which live as long as the shell; the composition root calls it once.</summary>
    /// <param name="runner">The Runner.</param>
    /// <param name="load">The load test tool.</param>
    /// <param name="mocks">The mock servers.</param>
    /// <param name="monitors">The monitors.</param>
    /// <exception cref="InvalidOperationException">Already attached.</exception>
    public void AttachAutomation(RunnerViewModel runner, LoadTestViewModel load, MockServersViewModel mocks, MonitorsViewModel monitors)
    {
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(mocks);
        ArgumentNullException.ThrowIfNull(monitors);
        if (CanAutomate)
        {
            throw new InvalidOperationException("The automation tools are already attached.");
        }

        Runner = runner;
        LoadTest = load;
        Mocks = mocks;
        Monitors = monitors;
        runner.PropertyChanged += (_, e) => Forward(e, nameof(RunnerStatusText), nameof(RunnerViewModel.IsRunning), nameof(RunnerViewModel.ProgressText));
        mocks.PropertyChanged += (_, e) => Forward(e, nameof(MocksStatusText), nameof(MockServersViewModel.RunningText));
        monitors.PropertyChanged += (_, e) => Forward(e, nameof(MonitorsStatusText), nameof(MonitorsViewModel.FailingText));
        Collections.Refreshed += (_, _) => UpdateRunFolders();
        UpdateRunFolders();
        OnPropertyChanged(nameof(CanAutomate));
        OnPropertyChanged(nameof(RunnerStatusText));
        OnPropertyChanged(nameof(MocksStatusText));
        OnPropertyChanged(nameof(MonitorsStatusText));
        RunFolderCommand.NotifyCanExecuteChanged();
        LoadTestFolderCommand.NotifyCanExecuteChanged();
        MockFromFolderCommand.NotifyCanExecuteChanged();
        MonitorFolderCommand.NotifyCanExecuteChanged();
        ShowRunnerCommand.NotifyCanExecuteChanged();
        ShowLoadTestCommand.NotifyCanExecuteChanged();
        ShowMockServersCommand.NotifyCanExecuteChanged();
        ShowMonitorsCommand.NotifyCanExecuteChanged();
        DetachMonitorsCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(Runner));
        OnPropertyChanged(nameof(LoadTest));
        OnPropertyChanged(nameof(Mocks));
        OnPropertyChanged(nameof(Monitors));
    }

    /// <summary>Shows the Runner in the main area; does nothing when the tools are not attached.</summary>
    public void RequestRunner()
    {
        if (CanAutomate)
        {
            Section = ShellSection.Runner;
        }
    }

    /// <summary>Shows the load test tool in the main area; does nothing when the tools are not attached.</summary>
    public void RequestLoadTest()
    {
        if (CanAutomate)
        {
            Section = ShellSection.LoadTest;
        }
    }

    /// <summary>Shows the mock servers in the main area; does nothing when the tools are not attached.</summary>
    public void RequestMockServers()
    {
        if (CanAutomate)
        {
            Section = ShellSection.MockServers;
        }
    }

    /// <summary>Shows the monitors in the main area; does nothing when the tools are not attached.</summary>
    public void RequestMonitors()
    {
        if (CanAutomate)
        {
            Section = ShellSection.Monitors;
        }
    }

    /// <summary>Tells whether a section can be moved to its own window; only Monitors for now, ADR 0029 lets the other tools join later.</summary>
    /// <param name="section">The section.</param>
    /// <returns><see langword="true"/> when the section can be detached.</returns>
    public static bool CanDetach(ShellSection section) => section == ShellSection.Monitors;

    /// <summary>Tells whether a section is shown in its own window.</summary>
    /// <param name="section">The section.</param>
    /// <returns><see langword="true"/> when the section is detached.</returns>
    public bool IsDetached(ShellSection section) => _detached.Contains(section);

    /// <summary>Moves a section to its own window, or activates that window when it is already detached.</summary>
    /// <param name="section">The section.</param>
    /// <exception cref="ArgumentException">The section cannot be detached.</exception>
    public void Detach(ShellSection section)
    {
        if (!CanDetach(section))
        {
            throw new ArgumentException("This section cannot be detached.", nameof(section));
        }

        if (!CanAutomate)
        {
            return;
        }

        if (_detached.Add(section))
        {
            NotifyDetachedChanged();
            if (Section == section)
            {
                Section = ShellSection.Requests;
            }
        }

        DetachedWindowRequested?.Invoke(this, section);
    }

    /// <summary>Brings a detached section back to the main window; does nothing when it is not detached.</summary>
    /// <param name="section">The section.</param>
    /// <param name="show">Whether the main window shows the section; false when the user closed its window.</param>
    public void Redock(ShellSection section, bool show)
    {
        if (!_detached.Remove(section))
        {
            return;
        }

        NotifyDetachedChanged();
        Redocked?.Invoke(this, section);
        if (show)
        {
            Section = section;
        }
    }

    // A detached section never shows in the main area: keep the previous one and ask for its window (ADR 0029).
    partial void OnSectionChanged(ShellSection oldValue, ShellSection newValue)
    {
        if (IsDetached(newValue))
        {
            Section = oldValue;
            DetachedWindowRequested?.Invoke(this, newValue);
        }
    }

    private void NotifyDetachedChanged()
    {
        OnPropertyChanged(nameof(IsMonitorsDetached));
        OnPropertyChanged(nameof(MonitorsRailText));
    }

    [RelayCommand(CanExecute = nameof(CanAutomate))]
    private void DetachMonitors() => Detach(ShellSection.Monitors);

    [RelayCommand]
    private void RedockMonitors() => Redock(ShellSection.Monitors, show: true);

    /// <summary>Opens the Runner on a folder of the tree.</summary>
    /// <param name="node">The tree row.</param>
    [RelayCommand(CanExecute = nameof(CanAutomateFolder))]
    private void RunFolder(CollectionNodeViewModel? node)
    {
        Runner!.Open(node!.Node);
        RequestRunner();
    }

    /// <summary>Opens the load test tool on a folder of the tree.</summary>
    /// <param name="node">The tree row.</param>
    [RelayCommand(CanExecute = nameof(CanAutomateFolder))]
    private void LoadTestFolder(CollectionNodeViewModel? node)
    {
        LoadTest!.Open(node!.Node);
        RequestLoadTest();
    }

    /// <summary>Generates a mock server from a folder of the tree.</summary>
    /// <param name="node">The tree row.</param>
    /// <returns>A task that completes when the server is created.</returns>
    [RelayCommand(CanExecute = nameof(CanAutomateFolder))]
    private async Task MockFromFolderAsync(CollectionNodeViewModel? node)
    {
        await Mocks!.GenerateFromFolderAsync(node!.Node);
        RequestMockServers();
    }

    /// <summary>Creates a monitor for a folder of the tree.</summary>
    /// <param name="node">The tree row.</param>
    /// <returns>A task that completes when the monitor is created.</returns>
    [RelayCommand(CanExecute = nameof(CanAutomateFolder))]
    private async Task MonitorFolderAsync(CollectionNodeViewModel? node)
    {
        await Monitors!.NewForFolderAsync(node!.Id);
        RequestMonitors();
    }

    [RelayCommand(CanExecute = nameof(CanAutomate))]
    private void ShowRunner() => RequestRunner();

    [RelayCommand(CanExecute = nameof(CanAutomate))]
    private void ShowLoadTest() => RequestLoadTest();

    [RelayCommand(CanExecute = nameof(CanAutomate))]
    private void ShowMockServers() => RequestMockServers();

    [RelayCommand(CanExecute = nameof(CanAutomate))]
    private void ShowMonitors() => RequestMonitors();

    private bool CanAutomateFolder(CollectionNodeViewModel? node) => CanAutomate && node is { IsFolder: true };

    /// <summary>Makes the shell dispose a resource asynchronously when the application closes, after the synchronous ones.</summary>
    /// <param name="resource">The resource.</param>
    public void OwnAsync(IAsyncDisposable resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        _ownedAsyncResources.Add(resource);
    }

    /// <summary>Gets the top-level folder of the request open in the active tab.</summary>
    /// <returns>The collection node, or null when there is no active tab or its request is unfiled.</returns>
    internal CollectionNode? ActiveCollectionNode() =>
        Tabs.ActiveTab is { } active ? Collections.FindCollectionNode(active.Id) : null;

    private void UpdateRunFolders()
    {
        Runner!.Setup.UpdateFolders(Collections.Tree);
        LoadTest!.Requests.UpdateFolders(Collections.Tree);
    }

    private void Forward(PropertyChangedEventArgs e, string target, params string[] sources)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || sources.Contains(e.PropertyName))
        {
            OnPropertyChanged(target);
        }
    }
}
