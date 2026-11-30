using System.Collections.Specialized;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Yaapic.ViewModels.Protocols;

namespace Yaapic.App.WinUI.Views;

/// <summary>Renders a <see cref="MessageLogViewModel"/>: filterable message list above the detail of the selected message.</summary>
public sealed partial class MessageLogView : UserControl
{
    /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(MessageLogViewModel), typeof(MessageLogView),
        new PropertyMetadata(null, (d, e) => ((MessageLogView)d).OnViewModelChanged((MessageLogViewModel?)e.OldValue)));

    private const double SplitterStep = 16;
    private const double BottomTolerance = 24;

    private ScrollViewer? _scroller;
    private bool _syncing;
    private bool _userInput;
    private bool _scrollQueued;
    private bool _dragging;
    private double _lastY;

    /// <summary>Initializes the view.</summary>
    public MessageLogView()
    {
        InitializeComponent();
        Rows.Loaded += OnRowsLoaded;
    }

    /// <summary>Gets or sets the message log shown.</summary>
    public MessageLogViewModel? ViewModel
    {
        get => (MessageLogViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private void OnViewModelChanged(MessageLogViewModel? old)
    {
        if (old is not null)
        {
            ((INotifyCollectionChanged)old.Rows).CollectionChanged -= OnRowsChanged;
        }

        if (ViewModel is { } vm)
        {
            ((INotifyCollectionChanged)vm.Rows).CollectionChanged += OnRowsChanged;
            _syncing = true;
            FilterChips.SelectedIndex = (int)vm.Filter;
            _syncing = false;
        }

        Bindings?.Update();
    }

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && ViewModel is { } vm && FilterChips.SelectedIndex >= 0)
        {
            vm.Filter = (MessageFilter)FilterChips.SelectedIndex;
        }
    }

    private void OnRowSelected(object sender, SelectionChangedEventArgs e)
    {
        // A rebuild of the rows clears the list selection; the view model keeps (and restores) its own.
        if (ViewModel is { } vm && Rows.SelectedItem is MessageRowViewModel row)
        {
            vm.SelectedRow = row;
        }
    }

    private void OnRowsLoaded(object sender, RoutedEventArgs e)
    {
        if (_scroller is not null)
        {
            return;
        }

        Rows.AddHandler(PointerWheelChangedEvent, new PointerEventHandler((_, _) => _userInput = true), true);
        Rows.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => _userInput = true), true);
        Rows.AddHandler(KeyDownEvent, new KeyEventHandler((_, _) => _userInput = true), true);
        _scroller = FindScroller(Rows);
        if (_scroller is not null)
        {
            _scroller.ViewChanged += OnViewChanged;
        }
    }

    private static ScrollViewer? FindScroller(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            var found = child as ScrollViewer ?? FindScroller(child);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    // Scrolling up by hand stops following the newest row; reaching the end resumes it.
    private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        if (e.IsIntermediate || !_userInput || _scroller is not { } scroller || ViewModel is not { } vm)
        {
            return;
        }

        _userInput = false;
        vm.FollowNewest = scroller.VerticalOffset >= scroller.ScrollableHeight - BottomTolerance;
    }

    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_scrollQueued || ViewModel is not { FollowNewest: true })
        {
            return;
        }

        // A burst of additions is coalesced into one scroll.
        _scrollQueued = true;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            _scrollQueued = false;
            if (ViewModel is { FollowNewest: true, Rows: { Count: > 0 } rows })
            {
                Rows.ScrollIntoView(rows[^1]);
            }
        });
    }

    private void OnSplitterPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (Splitter.CapturePointer(e.Pointer))
        {
            _dragging = true;
            _lastY = e.GetCurrentPoint(null).Position.Y;
            Splitter.Focus(FocusState.Pointer);
        }
    }

    private void OnSplitterPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_dragging)
        {
            var y = e.GetCurrentPoint(null).Position.Y;
            Resize(_lastY - y);
            _lastY = y;
        }
    }

    private void OnSplitterPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        _dragging = false;
        Splitter.ReleasePointerCaptures();
    }

    private void OnSplitterKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case Windows.System.VirtualKey.Up: Resize(SplitterStep); break;
            case Windows.System.VirtualKey.Down: Resize(-SplitterStep); break;
            default: return;
        }

        e.Handled = true;
    }

    // Dragging up grows the detail pane.
    private void Resize(double delta) =>
        DetailRow.Height = new GridLength(Math.Max(DetailRow.MinHeight, DetailRow.ActualHeight + delta));
}
