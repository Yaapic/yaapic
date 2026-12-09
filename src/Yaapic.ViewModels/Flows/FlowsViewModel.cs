using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Flows;
using Yaapic.Core.Import;
using Yaapic.Core.Runner;
using Yaapic.Core.Storage;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Console;

namespace Yaapic.ViewModels.Flows;

/// <summary>The Flows section: the list of flows, create, duplicate, delete, select, save, and the canvas, inspector and issues of the selected flow (ADR 0031).</summary>
public sealed partial class FlowsViewModel : ObservableObject
{
    private readonly IFlowStore _store;
    private readonly IDialogService _dialogs;
    private readonly ConsoleViewModel _console;
    private readonly RunStepExecutor _step;
    private readonly FlowScriptRunner _scripts;
    private readonly TimeProvider _time;
    private readonly Dictionary<Guid, FlowDefinition> _definitions = [];
    private FlowDefinition? _saved;
    private FlowListItemViewModel? _selectedFlow;
    private bool _loaded;
    private bool _switching;
    // The flows the user came from by opening a sub-flow, oldest first; the Back button and the breadcrumb read it.
    private readonly List<Guid> _trail = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isDirty;

    /// <summary>Gets or sets the text the flow list is filtered by (a case-insensitive part of the name).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoFlowMatches))]
    private string _flowSearch = "";

    /// <summary>Initializes a new instance of the <see cref="FlowsViewModel"/> class.</summary>
    /// <param name="store">The flow store.</param>
    /// <param name="dialogs">The dialog service.</param>
    /// <param name="console">The console that receives the listing warnings and the console lines of the runs.</param>
    /// <param name="step">The step executor that sends request nodes, built as the Runner's.</param>
    /// <param name="scripts">The runner of <c>script</c> nodes.</param>
    /// <param name="time">The clock of the runs.</param>
    /// <param name="scopes">The variable scopes the inspector fields resolve <c>{{variables}}</c> against; <see langword="null"/> keeps them plain.</param>
    /// <param name="flowFormat">The flow export file format; <see langword="null"/> (or no <paramref name="files"/>) disables export and import.</param>
    /// <param name="files">The reader of the files to import, with the import size limits.</param>
    public FlowsViewModel(
        IFlowStore store, IDialogService dialogs, ConsoleViewModel console, RunStepExecutor step, FlowScriptRunner scripts, TimeProvider time,
        Requests.IVariableScopeProvider? scopes = null, IFlowBundleFormat? flowFormat = null, IImportInputReader? files = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(console);
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(scripts);
        ArgumentNullException.ThrowIfNull(time);
        _store = store;
        _dialogs = dialogs;
        _console = console;
        _step = step;
        _scripts = scripts;
        _time = time;
        _flowFormat = flowFormat;
        _files = files;
        Canvas = new FlowCanvasViewModel(new TreeFlowRequestResolver([])) { IsReadOnly = true };
        Inspector = new FlowInspectorViewModel(Canvas, scopes, LastRunVariables, dialogs.SetClipboardTextAsync);
        Issues = new FlowIssuesViewModel(Canvas);
        Issues.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(FlowIssuesViewModel.HasErrors))
            {
                RunCommand.NotifyCanExecuteChanged();
            }

            if (e.PropertyName == nameof(FlowIssuesViewModel.RunBlockedText))
            {
                OnPropertyChanged(nameof(RunHelpText));
            }
        };
        Flows.CollectionChanged += (_, _) =>
        {
            ApplyFilter();
            OnPropertyChanged(nameof(HasAnyFlows));
        };
        Canvas.SelectionChanged += (_, _) => SelectStepOfSelectedNode();
        Canvas.DefinitionChanged += (_, _) =>
        {
            UpdateDirty();
            OnPropertyChanged(nameof(ShowEmptyGuidance));
            if (_trail.Count > 0)
            {
                OnPropertyChanged(nameof(Breadcrumb));
            }
        };
        Canvas.NodeActivated += async (_, id) => await ActivateNodeAsync(id);
        Canvas.ConnectionRejected += (_, _) => _console.AppendSystem(ConsoleLevel.Warn, Strings.FlowsConnectionRejected);
        Inspector.OpenRequestRequested += (_, id) => OpenRequestRequested?.Invoke(this, id);
        Inspector.OpenFlowRequested += async (_, id) => await OpenCalledFlowAsync(id);
    }

    /// <summary>Raised when the user asks to open a saved request from the inspector; the argument is the request id.</summary>
    public event EventHandler<Guid>? OpenRequestRequested;

    /// <summary>Gets the flows, sorted by name.</summary>
    public ObservableCollection<FlowListItemViewModel> Flows { get; } = [];

    /// <summary>Gets the flows that match <see cref="FlowSearch"/>, sorted by name; the list shows these.</summary>
    public ObservableCollection<FlowListItemViewModel> FilteredFlows { get; } = [];

    /// <summary>Gets a value indicating whether the workspace has any flow (the search box shows then).</summary>
    public bool HasAnyFlows => Flows.Count > 0;

    /// <summary>Gets a value indicating whether a search is typed and no flow matches it.</summary>
    public bool NoFlowMatches => FlowSearch.Length > 0 && Flows.Count > 0 && FilteredFlows.Count == 0;

    /// <summary>Gets a value indicating whether the canvas shows its guidance: the open flow has only its Start node.</summary>
    public bool ShowEmptyGuidance => HasFlow && Canvas.Definition.Nodes.Count <= 1;

    /// <summary>Gets a value indicating whether Back leads to the flow this one was opened from.</summary>
    public bool CanGoBack => _trail.Count > 0;

    /// <summary>Gets the path of the sub-flow navigation, "Parent &gt; Child"; empty when the flow was not opened from another.</summary>
    public string Breadcrumb => _trail.Count == 0 ? "" : string.Join(" > ", _trail.Select(NameOf).Append(Canvas.Definition.Name));

    /// <summary>Gets the selected flow; change it with <see cref="SelectAsync"/>, which asks about unsaved edits.</summary>
    public FlowListItemViewModel? SelectedFlow => _selectedFlow;

    /// <summary>Gets a value indicating whether a flow is selected.</summary>
    public bool HasFlow => _selectedFlow is not null;

    /// <summary>Gets the canvas of the selected flow.</summary>
    public FlowCanvasViewModel Canvas { get; }

    /// <summary>Gets the inspector of the canvas.</summary>
    public FlowInspectorViewModel Inspector { get; }

    /// <summary>Gets the validation issues of the selected flow.</summary>
    public FlowIssuesViewModel Issues { get; }

    /// <summary>Gets the tooltip and help text of Run: the reason it is disabled, or its name.</summary>
    public string RunHelpText => Issues.RunBlockedText is { Length: > 0 } blocked ? blocked : Strings.FlowsRunTip;

    /// <summary>Loads the flows the first time the section is shown.</summary>
    /// <returns>A task that completes when the list is shown.</returns>
    public async Task EnsureLoadedAsync()
    {
        if (!_loaded)
        {
            await RefreshAsync();
        }
    }

    /// <summary>Replaces the request tree flow nodes resolve their requests from.</summary>
    /// <param name="tree">The collection tree.</param>
    public void SetTree(IReadOnlyList<CollectionNode> tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        Canvas.SetRequests(new TreeFlowRequestResolver(tree));
    }

    /// <summary>Selects a flow; with unsaved edits, asks first and keeps the selection when canceled.</summary>
    /// <param name="item">The flow to select, or <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> when <paramref name="item"/> is now selected.</returns>
    public async Task<bool> SelectAsync(FlowListItemViewModel? item) =>
        item == _selectedFlow || await SwitchAsync(item, _trail.Clear);

    // Switches flow after the unsaved-edits question; updateTrail runs only once the switch is certain, just before the new flow shows.
    private async Task<bool> SwitchAsync(FlowListItemViewModel? item, Action updateTrail)
    {
        if (IsRunning || _switching)
        {
            return false;
        }

        _switching = true;
        try
        {
            if (!await ConfirmLeaveAsync())
            {
                return false;
            }
        }
        finally
        {
            _switching = false;
        }

        updateTrail();
        Show(item);
        return true;
    }

    /// <summary>Opens a flow called by a sub-flow node, remembering the current one so <see cref="BackCommand"/> returns to it.</summary>
    /// <param name="flowId">The id of the called flow.</param>
    /// <returns>A task that completes when the flow is shown, or the switch was refused.</returns>
    public async Task OpenCalledFlowAsync(Guid flowId)
    {
        if (Flows.FirstOrDefault(f => f.Id == flowId) is { } item && item != _selectedFlow && _selectedFlow is { } from)
        {
            await SwitchAsync(item, () => _trail.Add(from.Id));
        }
    }

    // A double click on a node opens what it calls: the sub-flow or the saved request.
    private async Task ActivateNodeAsync(Guid nodeId)
    {
        switch (Canvas.Definition.FindNode(nodeId))
        {
            case { FlowId: { } flowId }:
                await OpenCalledFlowAsync(flowId);
                break;
            case { RequestId: { } requestId }:
                OpenRequestRequested?.Invoke(this, requestId);
                break;
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private async Task BackAsync()
    {
        var target = Flows.FirstOrDefault(f => f.Id == _trail[^1]);
        if (target is null)
        {
            _trail.RemoveAt(_trail.Count - 1);
            NotifyTrail();
            return;
        }

        await SwitchAsync(target, () => _trail.RemoveAt(_trail.Count - 1));
    }

    private string NameOf(Guid id) => Flows.FirstOrDefault(f => f.Id == id)?.Name ?? "";

    private void NotifyTrail()
    {
        OnPropertyChanged(nameof(Breadcrumb));
        OnPropertyChanged(nameof(CanGoBack));
        BackCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Asks about unsaved edits of the selected flow.</summary>
    /// <returns><see langword="true"/> when the caller may go on: nothing to save, saved or discarded.</returns>
    public async Task<bool> ConfirmLeaveAsync()
    {
        if (!IsDirty || _selectedFlow is null)
        {
            return true;
        }

        return await _dialogs.ConfirmUnsavedAsync(Canvas.Definition.Name) switch
        {
            UnsavedChoice.Save => await SaveEditedAsync(),
            UnsavedChoice.Discard => true,
            _ => false,
        };
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task RefreshAsync()
    {
        FlowListing listing;
        try
        {
            listing = await _store.ListAsync(CancellationToken.None);
        }
        catch (StorageException ex)
        {
            _console.AppendSystem(ConsoleLevel.Warn, ex.Message);
            return;
        }

        _loaded = true;
        foreach (var warning in listing.Warnings)
        {
            _console.AppendSystem(ConsoleLevel.Warn, warning);
        }

        var keep = _selectedFlow?.Id;
        _definitions.Clear();
        Flows.Clear();
        foreach (var flow in listing.Flows)
        {
            _definitions[flow.Id] = flow;
            Flows.Add(new FlowListItemViewModel(flow));
        }

        PushFlows();
        Show(Flows.FirstOrDefault(f => f.Id == keep) ?? Flows.FirstOrDefault());
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task NewFlowAsync()
    {
        if (await ConfirmLeaveAsync())
        {
            await StoreAndSelectAsync(FlowDefinition.Create(UniqueName(Strings.FlowsNew)));
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task DuplicateAsync()
    {
        if (_saved is null || !await ConfirmLeaveAsync() || _saved is not { } source)
        {
            return;
        }

        var nodeIds = source.Nodes.ToDictionary(n => n.Id, _ => Guid.NewGuid());
        var copy = source with
        {
            Id = Guid.NewGuid(),
            Name = UniqueName($"{source.Name} {Strings.FlowsCopySuffix}"),
            Nodes = [.. source.Nodes.Select(n => n with { Id = nodeIds[n.Id] })],
            Edges = [.. source.Edges.Select(e => new FlowEdge(
                Guid.NewGuid(), nodeIds.GetValueOrDefault(e.From, e.From), e.Port, nodeIds.GetValueOrDefault(e.To, e.To)))],
        };
        await StoreAndSelectAsync(copy);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task DeleteAsync()
    {
        if (_selectedFlow is not { } item)
        {
            return;
        }

        var users = _definitions.Values.Count(f => f.Id != item.Id && f.Nodes.Any(n => n.Kind == FlowNodeKind.Flow && n.FlowId == item.Id));
        var text = users == 0 ? Strings.FlowsDeleteText(item.Name) : Strings.FlowsDeleteUsedText(item.Name, users);
        if (!await _dialogs.ConfirmAsync(Strings.FlowsDeleteTitle, text))
        {
            return;
        }

        try
        {
            await _store.DeleteAsync(item.Id, CancellationToken.None);
        }
        catch (StorageException ex)
        {
            await _dialogs.ConfirmAsync(Strings.FlowsDeleteTitle, ex.Message);
            return;
        }

        var index = Flows.IndexOf(item);
        Flows.Remove(item);
        _definitions.Remove(item.Id);
        _history.Remove(item.Id);
        PushFlows();
        Show(Flows.Count == 0 ? null : Flows[Math.Min(index, Flows.Count - 1)]);
    }

    private bool CanRename() => HasFlow && IsIdle;

    // Asks for the new name of the selected flow. An unedited flow is saved with it at once; with unsaved edits the rename joins them.
    [RelayCommand(CanExecute = nameof(CanRename))]
    private async Task RenameAsync()
    {
        if (_selectedFlow is null)
        {
            return;
        }

        var current = Canvas.Definition.Name;
        var name = (await _dialogs.PromptTextAsync(Strings.FlowsRenameTitle, Strings.CommonName, current))?.Trim();
        if (string.IsNullOrEmpty(name) || name == current)
        {
            return;
        }

        var wasDirty = IsDirty;
        Canvas.Apply(Canvas.Definition with { Name = name }, "flow/name");
        if (!wasDirty)
        {
            await SaveEditedAsync();
        }
    }

    // The guidance button: a request node after Start, connected when the canvas can.
    [RelayCommand]
    private void AddRequestNode()
    {
        if (Canvas.Definition.Nodes.FirstOrDefault(n => n.Kind == FlowNodeKind.Start) is { } start)
        {
            Canvas.Select(start.Id);
        }

        Canvas.AddNodeCommand.Execute(FlowNodeKind.Request);
    }

    [RelayCommand(CanExecute = nameof(IsDirty))]
    private async Task SaveAsync() => await SaveEditedAsync();

    partial void OnIsDirtyChanged(bool value) => _selectedFlow?.IsDirty = value;

    private void UpdateDirty() =>
        IsDirty = _saved is not null && !Canvas.Definition.IsEquivalentTo(_saved);

    private void Show(FlowListItemViewModel? item)
    {
        var changed = item?.Id != _selectedFlow?.Id;
        if (changed)
        {
            ClearResults();
        }

        _selectedFlow = item;
        _saved = item is null ? null : _definitions[item.Id];
        Canvas.IsReadOnly = _saved is null;
        Canvas.Load(_saved ?? new FlowDefinition(Guid.Empty, "", [], [], []));
        OnPropertyChanged(nameof(SelectedFlow));
        OnPropertyChanged(nameof(HasFlow));
        UpdateDirty();
        item?.IsDirty = IsDirty;
        RunCommand.NotifyCanExecuteChanged();
        RenameCommand.NotifyCanExecuteChanged();
        ExportFlowCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(ShowEmptyGuidance));
        _trail.RemoveAll(id => Flows.All(f => f.Id != id));
        NotifyTrail();
        if (changed && item is not null && _history.Get(item.Id) is [var latest, ..])
        {
            Display(latest);
        }
    }

    // Stores a definition that is not the edited one (new or copied) and selects it.
    private async Task StoreAndSelectAsync(FlowDefinition flow)
    {
        if (!await TrySaveAsync(flow))
        {
            return;
        }

        var item = new FlowListItemViewModel(flow);
        Flows.Add(item);
        Sort();
        Show(item);
    }

    private async Task<bool> SaveEditedAsync()
    {
        if (_selectedFlow is not { } item)
        {
            return false;
        }

        var flow = Canvas.Definition;
        if (!await TrySaveAsync(flow))
        {
            return false;
        }

        _saved = flow;
        item.Name = flow.Name;
        Sort();
        UpdateDirty();
        return true;
    }

    private async Task<bool> TrySaveAsync(FlowDefinition flow)
    {
        try
        {
            await _store.SaveAsync(flow, CancellationToken.None);
        }
        catch (StorageException ex)
        {
            await _dialogs.ConfirmAsync(Strings.FlowsTitle, Strings.FlowsSaveFailed(ex.Message));
            return false;
        }

        _definitions[flow.Id] = flow;
        PushFlows();
        return true;
    }

    // Gives the canvas, inspector and issues the saved flows that flow nodes call.
    private void PushFlows() => Canvas.SetFlows([.. _definitions.Values]);

    private void Sort()
    {
        var sorted = Flows.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ThenBy(f => f.Id).ToList();
        for (var i = 0; i < sorted.Count; i++)
        {
            Flows.Move(Flows.IndexOf(sorted[i]), i);
        }

        ApplyFilter();
    }

    partial void OnFlowSearchChanged(string value) => ApplyFilter();

    // Makes FilteredFlows the matching flows in list order with the fewest changes, so the list keeps its selection while filtering.
    private void ApplyFilter()
    {
        var query = FlowSearch.Trim();
        var wanted = Flows.Where(f => query.Length == 0 || f.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToList();
        for (var i = FilteredFlows.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(FilteredFlows[i]))
            {
                FilteredFlows.RemoveAt(i);
            }
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < FilteredFlows.Count && FilteredFlows[i] == wanted[i])
            {
                continue;
            }

            var at = FilteredFlows.IndexOf(wanted[i]);
            if (at >= 0)
            {
                FilteredFlows.Move(at, i);
            }
            else
            {
                FilteredFlows.Insert(i, wanted[i]);
            }
        }

        OnPropertyChanged(nameof(NoFlowMatches));
    }

    private string UniqueName(string baseName)
    {
        var name = baseName;
        for (var n = 2; Flows.Any(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)); n++)
        {
            name = $"{baseName} {n}";
        }

        return name;
    }
}
