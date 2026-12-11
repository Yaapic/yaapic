using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using VirtualKey = Windows.System.VirtualKey;
using Windows.UI.Core;
using Yaapic.ViewModels.Ai;

namespace Yaapic.App.WinUI.Views;

/// <summary>The assistant panel docked at the right of the main window, bound to an <see cref="AssistantPanelViewModel"/>.</summary>
public sealed partial class AssistantPanelView : UserControl
{
    private const double BottomTolerance = 24;

    /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(AssistantPanelViewModel), typeof(AssistantPanelView),
        new PropertyMetadata(null, (d, e) => ((AssistantPanelView)d).OnViewModelChanged((AssistantPanelViewModel?)e.OldValue, (AssistantPanelViewModel?)e.NewValue)));

    private bool _follow = true;
    private bool _userInput;
    private bool _scrollQueued;

    /// <summary>Initializes the view.</summary>
    public AssistantPanelView()
    {
        InitializeComponent();
        Scroller.AddHandler(PointerWheelChangedEvent, new PointerEventHandler((_, _) => _userInput = true), true);
        Scroller.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => _userInput = true), true);
        Scroller.AddHandler(KeyDownEvent, new KeyEventHandler((_, _) => _userInput = true), true);
        Scroller.ViewChanged += OnViewChanged;
        Entries.SizeChanged += (_, _) => ScrollToNewest();
    }

    /// <summary>Gets or sets the assistant shown.</summary>
    public AssistantPanelViewModel? ViewModel
    {
        get => (AssistantPanelViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private void OnViewModelChanged(AssistantPanelViewModel? old, AssistantPanelViewModel? value)
    {
        if (old is not null)
        {
            old.PropertyChanged -= OnViewModelPropertyChanged;
            old.Entries.CollectionChanged -= OnEntriesChanged;
        }

        Bindings.Update();
        if (value is not null)
        {
            value.PropertyChanged += OnViewModelPropertyChanged;
            value.Entries.CollectionChanged += OnEntriesChanged;
        }
    }

    // Opening the panel puts the caret in the input.
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AssistantPanelViewModel.IsOpen) && ViewModel is { IsOpen: true, IsReady: true })
        {
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => InputBox.Focus(FocusState.Programmatic));
        }
    }

    // A new line (the user's message, the answer) follows again, even after the user scrolled up earlier.
    private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
        {
            _follow = true;
        }
    }

    // Scrolling up by hand stops following the newest line; reaching the end resumes it.
    private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        if (e.IsIntermediate || !_userInput)
        {
            return;
        }

        _userInput = false;
        _follow = Scroller.VerticalOffset >= Scroller.ScrollableHeight - BottomTolerance;
    }

    private void ScrollToNewest()
    {
        if (!_follow || _scrollQueued)
        {
            return;
        }

        _scrollQueued = true;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            _scrollQueued = false;
            Scroller.ChangeView(null, Scroller.ScrollableHeight, null, true);
        });
    }

    private void OnClose(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.IsOpen = false;
        }
    }

    // Ctrl+Enter sends; plain Enter adds a line.
    private void OnInputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down)
            && ViewModel?.SendCommand is { } send && send.CanExecute(null))
        {
            send.Execute(null);
            e.Handled = true;
        }
    }
}
