using Microsoft.UI.Xaml.Controls;
using Yaapic.ViewModels.Protocols;

namespace Yaapic.App.WinUI.Views;

/// <summary>The Message tab of a Socket.IO request: event, arguments, acknowledgement and Emit.</summary>
public sealed partial class SocketIoPane : UserControl
{
    /// <summary>Initializes the pane.</summary>
    /// <param name="viewModel">The session of the request.</param>
    public SocketIoPane(SocketIoSessionViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    /// <summary>Gets the session the pane edits.</summary>
    public SocketIoSessionViewModel ViewModel { get; }
}
