using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.ViewModels.Requests;

namespace Yaapic.App.WinUI.Views;

/// <summary>The GraphQL body of a request: query, variables, operation name, and the collapsible schema explorer.</summary>
public sealed partial class GraphQlBodyView : UserControl
{
    /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(RequestEditorViewModel), typeof(GraphQlBodyView),
        new PropertyMetadata(null, (d, _) => ((GraphQlBodyView)d).Bindings?.Update()));

    /// <summary>Initializes the view.</summary>
    public GraphQlBodyView() => InitializeComponent();

    /// <summary>Gets or sets the request editor whose GraphQL body is edited.</summary>
    public RequestEditorViewModel? ViewModel
    {
        get => (RequestEditorViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private void OnSchemaToggled(object sender, RoutedEventArgs e)
    {
        if (SchemaPane is null)
        {
            return; // Checked fires from the initial IsChecked while the XAML is still loading.
        }

        var shown = SchemaToggle.IsChecked == true;
        SchemaColumn.Width = shown ? new GridLength(300) : new GridLength(0);
        SchemaPane.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
    }
}
