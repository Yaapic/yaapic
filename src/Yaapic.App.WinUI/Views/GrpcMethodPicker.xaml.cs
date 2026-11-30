using Microsoft.UI.Xaml.Controls;
using Yaapic.ViewModels.Protocols;

namespace Yaapic.App.WinUI.Views;

/// <summary>The service and method pickers of a gRPC request, with the streaming kind of the method, shown in the URL bar.</summary>
public sealed partial class GrpcMethodPicker : UserControl
{
    /// <summary>Initializes the picker.</summary>
    /// <param name="viewModel">The session of the request.</param>
    public GrpcMethodPicker(GrpcSessionViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    /// <summary>Gets the session the picker edits.</summary>
    public GrpcSessionViewModel ViewModel { get; }
}
