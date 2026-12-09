using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Flows;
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

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isDirty;

    /// <summary>Initializes a new instance of the <see cref="FlowsViewModel"/> class.</summary>
    /// <param name="store">The flow store.</param>
    /// <param name="dialogs">The dialog service.</param>
    /// <param name="console">The console that receives the listing warnings and the console lines of the runs.</param>
    /// <param name="step">The step executor that sends request nodes, built as the Runner's.</param>
    /// <param name="scripts">The runner of <c>script</c> nodes.</param>
    /// <param name="time">The clock of the runs.</param>
    /// <param name="scopes">The variable scopes the inspector fields resolve <c>{{variables}}</c> against; <see langword="null"/> keeps them plain.</param>
    public FlowsViewModel(
        IFlowStore store, IDialogService dialogs, ConsoleViewModel console, RunStepExecutor step, FlowScriptRunner scripts, TimeProvider time,
        Requests.IVariableScopeProvider? scopes = null)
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
        Canvas = new FlowCanvasViewModel(new TreeFlowRequestResolver([])) { IsReadOnly = true };
        Inspector = new FlowInspectorViewModel(Canvas, scopes);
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
        Canvas.SelectionChanged += (_, _) => SelectStepOfSelectedNode();
        Canvas.DefinitionChanged += (_, _) => UpdateDirty();
        Canvas.ConnectionRejected += (_, _) => _console.AppendSystem(ConsoleLevel.Warn, Strings.FlowsConnectionRejected);
        Inspector.OpenRequestRequested += (_, id) => OpenRequestRequested?.Invoke(this, id);
        Inspector.OpenFlowRequested += async (_, id) => await SelectAsync(Flows.FirstOrDefault(f => f.Id == id));
    }

    /// <summary>Raised when the user asks to open a saved request from the inspector; the argument is the request id.</summary>
    public event EventHandler<Guid>? OpenRequestRequested;

    /// <summary>Gets the flows, sorted by name.</summary>
    public ObservableCollection<FlowListItemViewModel> Flows { get; } = [];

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
    public async Task<bool> SelectAsync(FlowListItemViewModel? item)
    {
        if (item == _selectedFlow)
        {
            return true;
        }

        if (IsRunning || !await ConfirmLeaveAsync())
        {
            return false;
        }

        Show(item);
        return true;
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
        PushFlows();
        Show(Flows.Count == 0 ? null : Flows[Math.Min(index, Flows.Count - 1)]);
    }

    [RelayCommand(CanExecute = nameof(IsDirty))]
    private async Task SaveAsync() => await SaveEditedAsync();

    partial void OnIsDirtyChanged(bool value) => _selectedFlow?.IsDirty = value;

    private void UpdateDirty() =>
        IsDirty = _saved is not null && !Canvas.Definition.IsEquivalentTo(_saved);

    private void Show(FlowListItemViewModel? item)
    {
        if (item?.Id != _selectedFlow?.Id)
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
