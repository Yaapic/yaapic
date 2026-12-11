using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Yaapic.ViewModels.Requests;

namespace Yaapic.App.WinUI.Views;

/// <summary>Authentication editor bound to an <see cref="AuthEditorViewModel"/>.</summary>
public sealed partial class AuthEditorView : UserControl
{
    /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(AuthEditorViewModel), typeof(AuthEditorView),
        new PropertyMetadata(null, (d, _) => ((AuthEditorView)d).OnViewModelChanged()));

    private readonly List<AuthChoiceViewModel?> _shown = [];
    private AuthEditorViewModel? _observed;
    private bool _filling;

    /// <summary>Initializes the view.</summary>
    public AuthEditorView() => InitializeComponent();

    /// <summary>Gets or sets the edited authentication.</summary>
    public AuthEditorViewModel? ViewModel
    {
        get => (AuthEditorViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    private void OnViewModelChanged()
    {
        if (_observed is not null)
        {
            _observed.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _observed = ViewModel;
        Bindings?.Update();
        if (ViewModel is { } vm)
        {
            vm.PropertyChanged += OnViewModelPropertyChanged;
            FillKinds();
            // The pickers are index based: boxed managed enums cannot cross into XAML under Native AOT.
            LocationBox.SelectedIndex = IndexOf(AuthEditorViewModel.Locations, vm.Location);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AuthEditorViewModel.Choices))
        {
            FillKinds();
        }
        else if (e.PropertyName == nameof(AuthEditorViewModel.SelectedChoice))
        {
            SelectCurrent();
        }
    }

    // Built-in kinds, a separator, then the plugin choices (a disabled item with a thin line: ComboBox has no Separator in WinUI 3).
    private void FillKinds()
    {
        _filling = true;
        KindBox.Items.Clear();
        _shown.Clear();
        var addedSeparator = false;
        foreach (var choice in ViewModel?.Choices ?? [])
        {
            if (choice.IsPlugin && !addedSeparator)
            {
                KindBox.Items.Add(new ComboBoxItem { IsEnabled = false, IsHitTestVisible = false, Content = new Border { Height = 1, MinWidth = 160, Background = new SolidColorBrush(Microsoft.UI.Colors.Gray) { Opacity = 0.5 } } });
                _shown.Add(null);
                addedSeparator = true;
            }

            KindBox.Items.Add(new ComboBoxItem { Content = choice.Text });
            _shown.Add(choice);
        }

        _filling = false;
        SelectCurrent();
    }

    private void SelectCurrent()
    {
        _filling = true;
        KindBox.SelectedIndex = ViewModel?.SelectedChoice is { } c ? _shown.IndexOf(c) : -1;
        _filling = false;
    }

    private void OnKindChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_filling && ViewModel is not null && KindBox.SelectedIndex >= 0 && _shown[KindBox.SelectedIndex] is { } choice)
        {
            ViewModel.SelectedChoice = choice;
        }
    }

    private void OnLocationChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is not null && LocationBox.SelectedIndex >= 0)
        {
            ViewModel.Location = AuthEditorViewModel.Locations[LocationBox.SelectedIndex];
        }
    }

    private static int IndexOf<T>(IReadOnlyList<T> items, T value)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (EqualityComparer<T>.Default.Equals(items[i], value))
            {
                return i;
            }
        }

        return 0;
    }
}
