using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;
using Yaapic.Core.Preferences;
using Yaapic.Core.Flows.Canvas;
using Yaapic.Domain.Flows;
using Yaapic.ViewModels.Flows;

namespace Yaapic.App.WinUI.Views;

/// <summary>The Flows section: flow list, toolbar, canvas, results panel and inspector (ADR 0031). The code-behind forwards events only.</summary>
public sealed partial class FlowsView : UserControl
{
    /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(FlowsViewModel), typeof(FlowsView),
        new PropertyMetadata(null, (d, e) => ((FlowsView)d).OnViewModelChanged((FlowsViewModel?)e.OldValue)));

    private const double MinResults = 120;
    private const double MinCanvas = 120;
    private const double SplitterStep = 16;
    private const double FirstResultsHeight = 260;

    private double _resultsHeight = double.NaN;
    private bool _syncing;
    private bool _dragging;
    private double _lastY;

    /// <summary>Initializes the view.</summary>
    public FlowsView()
    {
        InitializeComponent();
        foreach (var kind in Enum.GetValues<FlowNodeKind>().Where(k => k != FlowNodeKind.Start))
        {
            var item = new MenuFlyoutItem { Text = FlowTexts.KindName(kind) };
            item.Click += (_, _) => ViewModel?.Canvas.AddNodeCommand.Execute(kind);
            AddNodeMenu.Items.Add(item);
        }

        foreach (var choice in FlowInspectorViewModel.Languages)
        {
            ScriptLanguages.Items.Add(new ListViewItem { Content = choice.Label });
        }

        FilterChips.SelectedIndex = 0;
        // Bubbling, so a text box or the canvas that handles a key itself keeps it; the rest reaches the section shortcuts.
        KeyDown += OnSectionKeyDown;
        _ = new ColumnResizer(Root, InspectorHost, InspectorSplitter, PaneId.FlowsInspector, ((App)Application.Current).Panes, 180 + 360, fromRight: true);
    }

    /// <summary>Gets or sets the Flows view model.</summary>
    public FlowsViewModel? ViewModel
    {
        get => (FlowsViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private void OnViewModelChanged(FlowsViewModel? old)
    {
        if (old is not null)
        {
            old.PropertyChanged -= OnViewModelPropertyChanged;
            old.FilteredFlows.CollectionChanged -= OnFilteredFlowsChanged;
            old.Inspector.PropertyChanged -= OnInspectorPropertyChanged;
            old.Canvas.AddNodeCommand.CanExecuteChanged -= OnAddNodeCanExecuteChanged;
            old.Canvas.RenameRequested -= OnRenameRequested;
            old.Canvas.ConnectionDropped -= OnConnectionDropped;
        }

        if (ViewModel is { } vm)
        {
            vm.PropertyChanged += OnViewModelPropertyChanged;
            vm.FilteredFlows.CollectionChanged += OnFilteredFlowsChanged;
            vm.Inspector.PropertyChanged += OnInspectorPropertyChanged;
            vm.Canvas.AddNodeCommand.CanExecuteChanged += OnAddNodeCanExecuteChanged;
            vm.Canvas.RenameRequested += OnRenameRequested;
            vm.Canvas.ConnectionDropped += OnConnectionDropped;
        }

        Bindings.Update();
        SyncFlowSelection();
        SyncPickers();
        OnAddNodeCanExecuteChanged(null, EventArgs.Empty);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(FlowsViewModel.SelectedFlow):
                SyncFlowSelection();
                break;
            case nameof(FlowsViewModel.IsResultsExpanded) or nameof(FlowsViewModel.IsRunning) or nameof(FlowsViewModel.HasResult):
                ApplyResultsHeight();
                break;
            case nameof(FlowsViewModel.Filter):
                Sync(() => FilterChips.SelectedIndex = (int)(ViewModel?.Filter ?? FlowStepFilter.All));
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

    private void OnSectionKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!e.Handled && ViewModel is { } vm && FlowCanvas.MapKey(e.Key) is { } key)
        {
            e.Handled = vm.HandleShortcut(key, FlowCanvas.HeldModifiers());
        }
    }

    // Queued so the focus survives a menu closing and handing focus back to the canvas.
    private void OnRenameRequested(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(() =>
    {
        NodeNameBox.Focus(FocusState.Keyboard);
        NodeNameBox.SelectAll();
    });

    private void OnCanvasContextMenu(object? sender, Windows.Foundation.Point position)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        ShowMenu(vm.BuildContextMenu(position.X, position.Y), position);
    }

    // Built on each click: the entries depend on the current selection.
    private void OnArrangeClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            ShowMenu(vm.BuildArrangeMenu(), new Windows.Foundation.Point(0, ArrangeButton.ActualHeight), ArrangeButton);
        }
    }

    private void OnTransferClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            ShowMenu(vm.BuildTransferMenu(), new Windows.Foundation.Point(0, TransferButton.ActualHeight), TransferButton);
        }
    }

    // A connection released on empty canvas: the node-kind menu opens where it was dropped.
    private void OnConnectionDropped(object? sender, FlowPoint point)
    {
        if (ViewModel is { } vm)
        {
            ShowMenu(vm.BuildDropMenu(point.X, point.Y), new Windows.Foundation.Point(point.X, point.Y));
        }
    }

    // The flow under the pointer is selected first (asking about unsaved edits), then the menu acts on it.
    private async void OnFlowListContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        args.Handled = true;
        var position = args.TryGetPosition(FlowList, out var p) ? p : new Windows.Foundation.Point(8, 8);
        if ((args.OriginalSource as FrameworkElement)?.DataContext is FlowListItemViewModel item && !await vm.SelectAsync(item))
        {
            return;
        }

        ShowMenu(vm.BuildFlowListMenu(), position, FlowList);
    }

    private void OnFlowListDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (ViewModel is { } vm && (e.OriginalSource as FrameworkElement)?.DataContext is FlowListItemViewModel)
        {
            vm.RenameCommand.Execute(null);
        }
    }

    private void OnFlowListKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.F2 && ViewModel is { } vm)
        {
            vm.RenameCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnFilteredFlowsChanged(object? sender, NotifyCollectionChangedEventArgs e) => SyncFlowSelection();

    private void ShowMenu(IReadOnlyList<FlowMenuItem> items, Windows.Foundation.Point position, FrameworkElement? target = null)
    {
        var menu = new MenuFlyout();
        foreach (var item in Build(items))
        {
            menu.Items.Add(item);
        }

        menu.ShowAt(target ?? CanvasView, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = position });
    }

    private static IEnumerable<MenuFlyoutItemBase> Build(IReadOnlyList<FlowMenuItem> items)
    {
        foreach (var item in items)
        {
            if (item.IsSeparator)
            {
                yield return new MenuFlyoutSeparator();
            }
            else if (item.Children is { } children)
            {
                var sub = new MenuFlyoutSubItem { Text = item.Text, IsEnabled = item.IsEnabled };
                foreach (var child in Build(children))
                {
                    sub.Items.Add(child);
                }

                yield return sub;
            }
            else
            {
                var entry = new MenuFlyoutItem { Text = item.Text, IsEnabled = item.IsEnabled, KeyboardAcceleratorTextOverride = item.Shortcut ?? "" };
                if (item.Execute is { } execute)
                {
                    entry.Click += (_, _) => execute();
                }

                yield return entry;
            }
        }
    }

    private void OnAddNodeCanExecuteChanged(object? sender, EventArgs e) =>
        AddNodeButton.IsEnabled = ViewModel?.Canvas.AddNodeCommand.CanExecute(FlowNodeKind.End) == true;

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

    // Keeps the list selection in step with the view model (a canceled switch, a deleted flow, a new one).
    private void SyncFlowSelection() => Sync(() => FlowList.SelectedItem = ViewModel?.SelectedFlow);

    // The language, match and source pickers are index or value based (enums cannot cross into XAML under Native AOT).
    private void SyncPickers() => Sync(() =>
    {
        if (ViewModel?.Inspector is not { } inspector)
        {
            return;
        }

        ScriptLanguages.SelectedIndex = IndexOf(FlowInspectorViewModel.Languages, c => c.Language == inspector.ScriptLanguage);
        MatchBox.SelectedItem = MatchBox.Items.OfType<FlowMatchChoice>().FirstOrDefault(c => c.Value == inspector.Match);
        ForEachSourceBox.SelectedItem = ForEachSourceBox.Items.OfType<FlowChoice>().FirstOrDefault(c => c.Value == inspector.ForEachSource);
    });

    private static int IndexOf<T>(IReadOnlyList<T> items, Func<T, bool> match)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (match(items[i]))
            {
                return i;
            }
        }

        return 0;
    }

    private async void OnFlowSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // A null selection is the list losing the selected flow to the search filter, not a user choice.
        if (_syncing || ViewModel is not { } vm || FlowList.SelectedItem is not FlowListItemViewModel chosen)
        {
            return;
        }

        // Only a user click reaches here; the view model asks about unsaved edits and may refuse.
        if (!await vm.SelectAsync(chosen))
        {
            SyncFlowSelection();
        }
    }

    // Tab and Shift+Tab select nodes while the flow has nodes, so Escape is the keyboard way out of the canvas.
    private void OnCanvasKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape || XamlRoot is null)
        {
            return;
        }

        var shift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);
        e.Handled = FocusManager.TryMoveFocus(
            shift ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next,
            new FindNextElementOptions { SearchRoot = XamlRoot.Content });
    }

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && ViewModel is { } vm && FilterChips.SelectedIndex >= 0)
        {
            vm.Filter = (FlowStepFilter)FilterChips.SelectedIndex;
        }
    }

    private void OnStepSelected(object sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.SelectedStep = StepList.SelectedItem as FlowStepRowViewModel;
        }
    }

    private void OnIssueClick(object sender, ItemClickEventArgs e)
    {
        ViewModel?.Issues.SelectIssueCommand.Execute(e.ClickedItem as FlowIssueRow);
        IssuesPill.Flyout?.Hide();
    }

    private void OnRequestSearchFocused(object sender, RoutedEventArgs e) => RequestSearch.IsSuggestionListOpen = true;

    private void OnRequestSearchChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput && ViewModel is { } vm)
        {
            vm.Inspector.RequestSearch = sender.Text;
        }
    }

    private void OnRequestChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (ViewModel is { } vm && args.SelectedItem is FlowRequestChoice choice)
        {
            vm.Inspector.SelectedRequest = choice;
        }
    }

    private void OnFlowSearchFocused(object sender, RoutedEventArgs e) => FlowSearch.IsSuggestionListOpen = true;

    private void OnFlowSearchChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput && ViewModel is { } vm)
        {
            vm.Inspector.FlowSearch = sender.Text;
        }
    }

    private void OnFlowChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (ViewModel is { } vm && args.SelectedItem is CalledFlowChoice choice)
        {
            vm.Inspector.SelectedFlowChoice = choice;
        }
    }

    private void OnInputSourceLoaded(object sender, RoutedEventArgs e)
    {
        var box = (ComboBox)sender;
        var source = ((FlowInputMappingViewModel)box.Tag).Source ?? FlowInputMappingViewModel.UnmappedValue;
        Sync(() => box.SelectedItem = box.Items.OfType<FlowChoice>().FirstOrDefault(c => c.Value == source));
    }

    private void OnInputSourceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && sender is ComboBox { Tag: FlowInputMappingViewModel row, SelectedItem: FlowChoice choice })
        {
            row.Source = choice.Value;
        }
    }

    private void OnScriptLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && ViewModel is { } vm && ScriptLanguages.SelectedIndex >= 0)
        {
            vm.Inspector.ScriptLanguage = FlowInspectorViewModel.Languages[ScriptLanguages.SelectedIndex].Language;
        }
    }

    private void OnMatchChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && ViewModel is { } vm && MatchBox.SelectedItem is FlowMatchChoice choice)
        {
            vm.Inspector.Match = choice.Value;
        }
    }

    private void OnForEachSourceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && ViewModel is { } vm && ForEachSourceBox.SelectedItem is FlowChoice choice)
        {
            vm.Inspector.ForEachSource = choice.Value;
        }
    }

    // An emptied box reads NaN: the out-of-range value is reported by the inspector's error line.
    private static int Read(double value) => double.IsNaN(value) ? -1 : (int)value;

    private void OnMaxItemsChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (ViewModel is { } vm)
        {
            vm.Inspector.MaxItems = Read(args.NewValue);
        }
    }

    private void OnDelayChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (ViewModel is { } vm)
        {
            vm.Inspector.DelayMs = Read(args.NewValue);
        }
    }

    // The rows show a fresh copy of the choices: select the row's value on load and write the pick back.
    private void SelectChoice(ComboBox box, string value) =>
        Sync(() => box.SelectedItem = box.Items.OfType<FlowChoice>().FirstOrDefault(c => c.Value == value));

    private void OnCheckSourceLoaded(object sender, RoutedEventArgs e) =>
        SelectChoice((ComboBox)sender, ((FlowCheckViewModel)((ComboBox)sender).Tag).Source);

    private void OnCheckOperatorLoaded(object sender, RoutedEventArgs e) =>
        SelectChoice((ComboBox)sender, ((FlowCheckViewModel)((ComboBox)sender).Tag).Operator);

    private void OnAssignmentSourceLoaded(object sender, RoutedEventArgs e) =>
        SelectChoice((ComboBox)sender, ((FlowAssignmentViewModel)((ComboBox)sender).Tag).Source);

    private void OnCheckSourceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && sender is ComboBox { Tag: FlowCheckViewModel check, SelectedItem: FlowChoice choice })
        {
            check.Source = choice.Value;
        }
    }

    private void OnCheckOperatorChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && sender is ComboBox { Tag: FlowCheckViewModel check, SelectedItem: FlowChoice choice })
        {
            check.Operator = choice.Value;
        }
    }

    private void OnAssignmentSourceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && sender is ComboBox { Tag: FlowAssignmentViewModel assignment, SelectedItem: FlowChoice choice })
        {
            assignment.Source = choice.Value;
        }
    }

    private void OnCheckLabelLoaded(object sender, RoutedEventArgs e) =>
        ((FrameworkElement)sender).Visibility = ViewModel?.Inspector.ShowCheckLabel == true ? Visibility.Visible : Visibility.Collapsed;

    private void OnLinkLoaded(object sender, RoutedEventArgs e)
    {
        var box = (ComboBox)sender;
        Sync(() => box.SelectedItem = ((FlowPortLinkViewModel)box.Tag).SelectedTarget);
    }

    private void OnLinkChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && sender is ComboBox { Tag: FlowPortLinkViewModel link, SelectedItem: FlowLinkChoice choice } && choice != link.SelectedTarget)
        {
            link.SelectedTarget = choice;
        }
    }

    private void OnSplitterPressed(object sender, PointerRoutedEventArgs e)
    {
        if (Splitter.CapturePointer(e.Pointer))
        {
            _dragging = true;
            _lastY = e.GetCurrentPoint(null).Position.Y;
            Splitter.Focus(FocusState.Pointer);
        }
    }

    private void OnSplitterMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_dragging)
        {
            var y = e.GetCurrentPoint(null).Position.Y;
            ResizeResults(_lastY - y);
            _lastY = y;
        }
    }

    private void OnSplitterReleased(object sender, PointerRoutedEventArgs e)
    {
        _dragging = false;
        Splitter.ReleasePointerCaptures();
    }

    private void OnSplitterKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Up: ResizeResults(SplitterStep); break;
            case VirtualKey.Down: ResizeResults(-SplitterStep); break;
            default: return;
        }

        e.Handled = true;
    }

    // shortcut: the results height is not remembered between sessions; add a PaneId when someone asks for it.
    private void ResizeResults(double delta)
    {
        var max = Math.Max(MinResults, CanvasView.ActualHeight + ResultsPanel.ActualHeight - MinCanvas);
        _resultsHeight = Math.Clamp(ResultsPanel.ActualHeight + delta, MinResults, max);
        ResultsPanel.Height = _resultsHeight;
    }

    // Collapsed: the panel is only its header row (Auto). Open: its last height, first 35 % of the centre column up to 260 dip.
    private void ApplyResultsHeight()
    {
        if (ViewModel?.IsResultsExpanded != true)
        {
            ResultsPanel.Height = double.NaN;
            return;
        }

        if (double.IsNaN(_resultsHeight) && ((FrameworkElement)ResultsPanel.Parent).ActualHeight is > 0 and var centre)
        {
            _resultsHeight = Math.Max(MinResults, Math.Min(FirstResultsHeight, centre * 0.35));
        }

        ResultsPanel.Height = double.IsNaN(_resultsHeight) ? FirstResultsHeight : _resultsHeight;
    }
}
