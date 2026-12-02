using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.ViewModels.Protocols;

namespace Yaapic.App.WinUI.Views;

/// <summary>The response area of a gRPC request: the status line, then the unary response with its headers and trailers, or the message log.</summary>
public sealed partial class GrpcResponseView : UserControl
{
    /// <summary>Initializes the view.</summary>
    /// <param name="viewModel">The session of the request.</param>
    public GrpcResponseView(GrpcSessionViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    /// <summary>Gets the session shown.</summary>
    public GrpcSessionViewModel ViewModel { get; }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        ResponseTab.IsChecked = ReferenceEquals(sender, ResponseTab);
        HeadersTab.IsChecked = ReferenceEquals(sender, HeadersTab);
        TrailersTab.IsChecked = ReferenceEquals(sender, TrailersTab);
        ResponsePane.Visibility = ResponseTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        HeadersPane.Visibility = HeadersTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        TrailersPane.Visibility = TrailersTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }
}
