using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.ViewModels.GraphQl;

namespace Yaapic.App.WinUI.Views;

/// <summary>Renders a <see cref="GraphQlSchemaViewModel"/>: fetch button, search, root and type lists, and the fields of the selected type.</summary>
public sealed partial class GraphQlSchemaView : UserControl
{
    /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(GraphQlSchemaViewModel), typeof(GraphQlSchemaView),
        new PropertyMetadata(null, (d, _) => ((GraphQlSchemaView)d).Bindings?.Update()));

    /// <summary>Initializes the view.</summary>
    public GraphQlSchemaView() => InitializeComponent();

    /// <summary>Gets or sets the explorer shown; null while the body kind is not GraphQL.</summary>
    public GraphQlSchemaViewModel? ViewModel
    {
        get => (GraphQlSchemaViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private void OnTypeClick(object sender, ItemClickEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.SelectedType = (GraphQlTypeRowViewModel)e.ClickedItem;
        }
    }

    private void OnFieldTypeClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm && ((FrameworkElement)sender).Tag is GraphQlFieldRowViewModel row)
        {
            vm.OpenFieldTypeCommand.Execute(row);
        }
    }

    // Back walks the navigation stack; from the first selected type it returns to the type list.
    private void OnBackClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        if (vm.CanGoBack)
        {
            vm.BackCommand.Execute(null);
        }
        else
        {
            vm.SelectedType = null;
        }
    }
}
