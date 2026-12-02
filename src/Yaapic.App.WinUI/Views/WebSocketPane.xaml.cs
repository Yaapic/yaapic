using System.ComponentModel;
using Microsoft.UI.Xaml.Controls;
using Yaapic.App.WinUI.Presentation;
using Yaapic.ViewModels.Protocols;

namespace Yaapic.App.WinUI.Views;

/// <summary>The Message tab of a WebSocket request: format, message editor and Send.</summary>
public sealed partial class WebSocketPane : UserControl
{
    private bool _syncing;

    /// <summary>Initializes the pane.</summary>
    /// <param name="viewModel">The session of the request.</param>
    public WebSocketPane(WebSocketSessionViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        FormatBox.ItemsSource = ListMap.MessageFormats(WebSocketSessionViewModel.MessageFormats);
        SyncFormat();
        viewModel.PropertyChanged += OnViewModelChanged;
        Unloaded += (_, _) => viewModel.PropertyChanged -= OnViewModelChanged;
    }

    /// <summary>Gets the session the pane edits.</summary>
    public WebSocketSessionViewModel ViewModel { get; }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WebSocketSessionViewModel.MessageFormat))
        {
            SyncFormat();
        }
    }

    private void SyncFormat()
    {
        _syncing = true;
        FormatBox.SelectedIndex = WebSocketSessionViewModel.MessageFormats.ToList().FindIndex(o => o.Format == ViewModel.MessageFormat);
        _syncing = false;
        MessageEditor.EditorLanguage = ViewModel.MessageFormat == Yaapic.Domain.Http.MessageFormat.Json ? "json" : "text";
    }

    private void OnFormatChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && FormatBox.SelectedItem is MessageFormatOption option)
        {
            ViewModel.MessageFormat = option.Format;
        }
    }
}
