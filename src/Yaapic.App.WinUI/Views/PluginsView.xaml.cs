using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.System;
using Yaapic.ViewModels.Plugins;

namespace Yaapic.App.WinUI.Views;

/// <summary>The Plugins section: installed plugins, details, install, approve, enable and remove (ADR 0033).</summary>
public sealed partial class PluginsView : UserControl
{
    /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(PluginsViewModel), typeof(PluginsView),
        new PropertyMetadata(null, (d, _) => ((PluginsView)d).Bindings.Update()));

    /// <summary>Initializes the view.</summary>
    public PluginsView() => InitializeComponent();

    /// <summary>Gets or sets the Plugins view model.</summary>
    public PluginsViewModel? ViewModel
    {
        get => (PluginsViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    /// <summary>Shows an element only when the text is an https URL.</summary>
    /// <param name="text">The home page text.</param>
    /// <returns>Visible for an absolute https URL, else collapsed.</returns>
    public static Visibility WhenHttps(string? text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Shows an element only when the count is positive.</summary>
    /// <param name="count">The item count.</param>
    /// <returns>Visible when there is at least one item.</returns>
    public static Visibility WhenAny(int count) => count > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Shows an element only when the count is zero.</summary>
    /// <param name="count">The item count.</param>
    /// <returns>Visible when there is no item.</returns>
    public static Visibility WhenNone(int count) => count > 0 ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Gets the text of a network host line.</summary>
    /// <param name="text">The host.</param>
    /// <param name="isNew">Whether the host is new since the last approval.</param>
    /// <returns>The host, marked when new.</returns>
    public static string HostText(string text, bool isNew) => isNew ? Yaapic.Localization.Strings.PluginHostNew(text) : text;

    private async void OnHomepageClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedPlugin?.Homepage is { } text
            && Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
        {
            await Launcher.LaunchUriAsync(uri);
        }
    }
}
