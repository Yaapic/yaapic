using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Yaapic.Core.Flows.Canvas;
using Yaapic.Core.Preferences;
using Yaapic.Domain.Flows;
using Yaapic.ViewModels.Flows;

namespace Yaapic.App.Avalonia.Views;

/// <summary>The Flows section: flow list, toolbar, canvas, results panel and inspector (ADR 0031). The code-behind forwards events only.</summary>
public sealed partial class FlowsView : UserControl
{
    private const double FirstResultsHeight = 260;
    private const double MinResults = 120;

    private FlowsViewModel? _vm;
    private bool _syncing;
    private double _resultsHeight = double.NaN;

    /// <summary>Initializes the view.</summary>
    public FlowsView()
    {
        InitializeComponent();
        foreach (var kind in Enum.GetValues<FlowNodeKind>().Where(k => k != FlowNodeKind.Start))
        {
            var item = new MenuItem { Header = FlowTexts.KindName(kind) };
            item.Click += (_, _) => _vm?.Canvas.AddNodeCommand.Execute(kind);
            ((MenuFlyout)AddNodeButton.Flyout!).Items.Add(item);
        }

        foreach (var choice in FlowInspectorViewModel.Languages)
        {
            ScriptLanguages.Items.Add(new ListBoxItem { Content = choice.Label });
        }

        Presentation.PaneResizer.Attach(Root, InspectorHost, InspectorSplitter, PaneId.FlowsInspector, ((App)global::Avalonia.Application.Current!).Panes, 180 + 360, fromRight: true);
        // Bubbling, so a text box or the canvas that handles a key itself keeps it; the rest reaches the section shortcuts.
        AddHandler(KeyDownEvent, OnSectionKeyDown);
        DataContextChanged += (_, _) => OnViewModelChanged();
    }

    private void OnViewModelChanged()
    {
        if (_vm is { } old)
        {
            old.PropertyChanged -= OnViewModelPropertyChanged;
            old.FilteredFlows.CollectionChanged -= OnFilteredFlowsChanged;
            old.Inspector.PropertyChanged -= OnInspectorPropertyChanged;
            old.Canvas.AddNodeCommand.CanExecuteChanged -= OnAddNodeCanExecuteChanged;
            old.Canvas.RenameRequested -= OnRenameRequested;
            old.Canvas.ConnectionDropped -= OnConnectionDropped;
        }

        _vm = DataContext as FlowsViewModel;
        if (_vm is { } vm)
        {
            vm.PropertyChanged += OnViewModelPropertyChanged;
            vm.FilteredFlows.CollectionChanged += OnFilteredFlowsChanged;
            vm.Inspector.PropertyChanged += OnInspectorPropertyChanged;
            vm.Canvas.AddNodeCommand.CanExecuteChanged += OnAddNodeCanExecuteChanged;
            vm.Canvas.RenameRequested += OnRenameRequested;
            vm.Canvas.ConnectionDropped += OnConnectionDropped;
        }

        // The flyout content sits in a popup, so its data context is set here.
        PillIssueList.DataContext = _vm?.Issues;
        SyncKeepValues();
        SyncFlowSelection();
        SyncPickers();
        SyncResults();
        OnAddNodeCanExecuteChanged(null, EventArgs.Empty);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(FlowsViewModel.SelectedFlow):
                SyncFlowSelection();
                break;
            case nameof(FlowsViewModel.KeepVariableValues):
                SyncKeepValues();
                break;
            case nameof(FlowsViewModel.IsRunning) or nameof(FlowsViewModel.HasResult) or nameof(FlowsViewModel.IsResultsExpanded):
                SyncResults();
                break;
        }
    }

    private void OnInspectorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(FlowInspectorViewModel.ScriptLanguage) or nameof(FlowInspectorViewModel.Match)
            or nameof(FlowInspectorViewModel.ForEachSource) or nameof(FlowInspectorViewModel.NodeKind))
        {
            SyncPickers();
        }
    }

    private void OnSectionKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.Handled && _vm is { } vm && FlowCanvas.MapKey(e.Key) is { } key)
        {
            e.Handled = vm.HandleShortcut(key, FlowCanvas.Modifiers(e.KeyModifiers));
        }
    }

    // Posted so the focus survives a context menu closing and handing focus back to the canvas.
    private void OnRenameRequested(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        NodeNameBox.Focus();
        NodeNameBox.SelectAll();
    });

    private void OnCanvasContextMenu(object? sender, Point position)
    {
        if (_vm is not { } vm)
        {
            return;
        }

        ShowMenu(vm.BuildContextMenu(position.X, position.Y), position);
    }

    // Built on each click: the entries depend on the current selection.
    private void OnArrangeClick(object? sender, RoutedEventArgs e)
    {
        if (_vm is { } vm)
        {
            ShowMenu(vm.BuildArrangeMenu(), new Point(0, ArrangeButton.Bounds.Height), ArrangeButton);
        }
    }

    private void OnTransferClick(object? sender, RoutedEventArgs e)
    {
        if (_vm is { } vm)
        {
            ShowMenu(vm.BuildTransferMenu(), new Point(0, TransferButton.Bounds.Height), TransferButton);
        }
    }

    // A connection released on empty canvas: the node-kind menu opens where it was dropped.
    private void OnConnectionDropped(object? sender, FlowPoint point)
    {
        if (_vm is { } vm)
        {
            ShowMenu(vm.BuildDropMenu(point.X, point.Y), new Point(point.X, point.Y));
        }
    }

    private void ShowMenu(IReadOnlyList<FlowMenuItem> items, Point position, Control? target = null)
    {
        target ??= CanvasView;
        var menu = new ContextMenu { PlacementTarget = target, PlacementRect = new Rect(position, new Size(1, 1)), Placement = PlacementMode.BottomEdgeAlignedLeft };
        foreach (var item in Build(items))
        {
            menu.Items.Add(item);
        }

        menu.Open(target);
    }

    // The flow under the pointer is selected first (asking about unsaved edits), then the menu acts on it.
    private async void OnFlowListContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (_vm is not { } vm)
        {
            return;
        }

        e.Handled = true;
        var position = e.TryGetPosition(FlowList, out var p) ? p : new Point(8, 8);
        if ((e.Source as Control)?.DataContext is FlowListItemViewModel item && !await vm.SelectAsync(item))
        {
            return;
        }

        ShowMenu(vm.BuildFlowListMenu(), position, FlowList);
    }

    private void OnFlowListDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (_vm is { } vm && (e.Source as Control)?.DataContext is FlowListItemViewModel)
        {
            vm.RenameCommand.Execute(null);
        }
    }

    private void OnFlowListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F2 && _vm is { } vm)
        {
            vm.RenameCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnFilteredFlowsChanged(object? sender, NotifyCollectionChangedEventArgs e) => SyncFlowSelection();

    private void OnKeepValuesClick(object? sender, RoutedEventArgs e)
    {
        if (_vm is { } vm)
        {
            vm.KeepVariableValues = KeepValuesItem.IsChecked;
        }
    }

    // The flyout menu item is not bound (a popup does not inherit the data context), so the view keeps it in step.
    private void SyncKeepValues() => KeepValuesItem.IsChecked = _vm?.KeepVariableValues ?? true;

    private static IEnumerable<Control> Build(IReadOnlyList<FlowMenuItem> items)
    {
        foreach (var item in items)
        {
            if (item.IsSeparator)
            {
                yield return new Separator();
                continue;
            }

            var entry = new MenuItem { Header = item.Text, IsEnabled = item.IsEnabled };
            if (item.Shortcut is { } shortcut)
            {
                entry.InputGesture = KeyGesture.Parse(shortcut);
            }

            if (item.Children is { } children)
            {
                foreach (var child in Build(children))
                {
                    entry.Items.Add(child);
                }
            }
            else if (item.Execute is { } execute)
            {
                entry.Click += (_, _) => execute();
            }

            yield return entry;
        }
    }

    private void OnAddNodeCanExecuteChanged(object? sender, EventArgs e) =>
        AddNodeButton.IsEnabled = _vm?.Canvas.AddNodeCommand.CanExecute(FlowNodeKind.End) == true;

    private void Sync(Action apply)
    {
        _syncing = true;
        try
        {
            apply();
        }
        finally
        {
            _syncing = false;
        }
    }

    // The results panel shows from the first step of a run. Collapsed, it is its header row (Auto, no splitter); open, its last height,
    // first min(260, 35 % of the centre column) (the splitter resizes it).
    private void SyncResults()
    {
        var show = _vm is { IsRunning: true } or { HasResult: true };
        var open = show && _vm!.IsResultsExpanded;
        var grid = (Grid)ResultsPanel.Parent!;
        var row = grid.RowDefinitions[3];
        if (!open && row.Height.IsAbsolute && row.ActualHeight > 0)
        {
            _resultsHeight = row.ActualHeight;
        }

        ResultsPanel.IsVisible = show;
        Splitter.IsVisible = open;
        row.MinHeight = open ? MinResults : 0;
        if (!open)
        {
            row.Height = GridLength.Auto;
            return;
        }

        if (double.IsNaN(_resultsHeight))
        {
            _resultsHeight = grid.Bounds.Height > 0 ? Math.Max(MinResults, Math.Min(FirstResultsHeight, grid.Bounds.Height * 0.35)) : FirstResultsHeight;
        }

        row.Height = new GridLength(_resultsHeight);
    }

    // Keeps the list selection in step with the view model (a canceled switch, a deleted flow, a new one).
    private void SyncFlowSelection() => Sync(() => FlowList.SelectedItem = _vm?.SelectedFlow);

    // The match and source pickers are value based (enums cannot cross into XAML under Native AOT).
    private void SyncPickers() => Sync(() =>
    {
        if (_vm?.Inspector is not { } inspector)
        {
            return;
        }

        MatchBox.SelectedItem = FlowInspectorViewModel.Matches.FirstOrDefault(c => c.Value == inspector.Match);
        ForEachSourceBox.SelectedItem = FlowInspectorViewModel.Sources.FirstOrDefault(c => c.Value == inspector.ForEachSource);
    });

    private async void OnFlowSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        // A null selection is the list losing the selected flow to the search filter, not a user choice.
        if (_syncing || _vm is not { } vm || FlowList.SelectedItem is not FlowListItemViewModel chosen)
        {
            return;
        }

        // Only a user click reaches here; the view model asks about unsaved edits and may refuse.
        if (!await vm.SelectAsync(chosen))
        {
            SyncFlowSelection();
        }
    }

    private void OnFilterChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && _vm is { } vm && FilterChips.SelectedIndex >= 0)
        {
            vm.Filter = (FlowStepFilter)FilterChips.SelectedIndex;
        }
    }

    private void OnIssueSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncing || sender is not ListBox { SelectedItem: FlowIssueRow row } list)
        {
            return;
        }

        _vm?.Issues.SelectIssueCommand.Execute(row);
        Sync(() => list.SelectedItem = null);
        IssuesPill.Flyout?.Hide();
    }

    private void OnRequestSearchFocused(object? sender, RoutedEventArgs e) => RequestSearch.IsDropDownOpen = true;

    private void OnRequestSearchChanged(object? sender, TextChangedEventArgs e)
    {
        if (_vm is { } vm)
        {
            vm.Inspector.RequestSearch = RequestSearch.Text ?? "";
        }
    }

    private void OnRequestChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (_vm is { } vm && RequestSearch.SelectedItem is FlowRequestChoice choice)
        {
            vm.Inspector.SelectedRequest = choice;
        }
    }

    private void OnFlowSearchFocused(object? sender, RoutedEventArgs e) => FlowSearch.IsDropDownOpen = true;

    private void OnFlowSearchChanged(object? sender, TextChangedEventArgs e)
    {
        if (_vm is { } vm)
        {
            vm.Inspector.FlowSearch = FlowSearch.Text ?? "";
        }
    }

    private void OnFlowChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (_vm is { } vm && FlowSearch.SelectedItem is CalledFlowChoice choice)
        {
            vm.Inspector.SelectedFlowChoice = choice;
        }
    }

    private void OnScriptLanguageChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && _vm is { } vm && ScriptLanguages.SelectedIndex >= 0)
        {
            vm.Inspector.ScriptLanguage = FlowInspectorViewModel.Languages[ScriptLanguages.SelectedIndex].Language;
        }
    }

    private void OnMatchChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && _vm is { } vm && MatchBox.SelectedItem is FlowMatchChoice choice)
        {
            vm.Inspector.Match = choice.Value;
        }
    }

    private void OnForEachSourceChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && _vm is { } vm && ForEachSourceBox.SelectedItem is FlowChoice choice)
        {
            vm.Inspector.ForEachSource = choice.Value;
        }
    }

    // An emptied box reads null: the out-of-range value is reported by the inspector's error line.
    private static int Read(decimal? value) => value is { } v ? (int)v : -1;

    private void OnMaxItemsChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_vm is { } vm)
        {
            vm.Inspector.MaxItems = Read(e.NewValue);
        }
    }

    private void OnDelayChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_vm is { } vm)
        {
            vm.Inspector.DelayMs = Read(e.NewValue);
        }
    }

    // The rows share the static choice lists: select the row's value on load and write the pick back.
    private void SelectChoice(object? sender, string? value)
    {
        var box = (ComboBox)sender!;
        Sync(() => box.SelectedItem = box.Items.OfType<FlowChoice>().FirstOrDefault(c => c.Value == value));
    }

    private void OnInputSourceLoaded(object? sender, RoutedEventArgs e) =>
        SelectChoice(sender, ((FlowInputMappingViewModel)((ComboBox)sender!).Tag!).Source ?? FlowInputMappingViewModel.UnmappedValue);

    private void OnCheckSourceLoaded(object? sender, RoutedEventArgs e) =>
        SelectChoice(sender, ((FlowCheckViewModel)((ComboBox)sender!).Tag!).Source);

    private void OnCheckOperatorLoaded(object? sender, RoutedEventArgs e) =>
        SelectChoice(sender, ((FlowCheckViewModel)((ComboBox)sender!).Tag!).Operator);

    private void OnAssignmentSourceLoaded(object? sender, RoutedEventArgs e) =>
        SelectChoice(sender, ((FlowAssignmentViewModel)((ComboBox)sender!).Tag!).Source);

    private void OnInputSourceChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && sender is ComboBox { Tag: FlowInputMappingViewModel row, SelectedItem: FlowChoice choice })
        {
            row.Source = choice.Value;
        }
    }

    private void OnCheckSourceChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && sender is ComboBox { Tag: FlowCheckViewModel check, SelectedItem: FlowChoice choice })
        {
            check.Source = choice.Value;
        }
    }

    private void OnCheckOperatorChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && sender is ComboBox { Tag: FlowCheckViewModel check, SelectedItem: FlowChoice choice })
        {
            check.Operator = choice.Value;
        }
    }

    private void OnAssignmentSourceChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && sender is ComboBox { Tag: FlowAssignmentViewModel assignment, SelectedItem: FlowChoice choice })
        {
            assignment.Source = choice.Value;
        }
    }

    private void OnCheckLabelLoaded(object? sender, RoutedEventArgs e) =>
        ((Control)sender!).IsVisible = _vm?.Inspector.ShowCheckLabel == true;

    private void OnLinkLoaded(object? sender, RoutedEventArgs e)
    {
        var box = (ComboBox)sender!;
        Sync(() => box.SelectedItem = ((FlowPortLinkViewModel)box.Tag!).SelectedTarget);
    }

    private void OnLinkChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && sender is ComboBox { Tag: FlowPortLinkViewModel link, SelectedItem: FlowLinkChoice choice } && choice != link.SelectedTarget)
        {
            link.SelectedTarget = choice;
        }
    }
}
