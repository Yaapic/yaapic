using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.Localization;
using Yaapic.UI.Abstractions.Plugins;

namespace Yaapic.App.WinUI.Views;

/// <summary>Builds the consent dialog of a plugin: what it adds, where it can reach, and the warning (ADR 0034).</summary>
internal static class PluginConsentDialog
{
    /// <summary>Creates the dialog; focus starts on Cancel.</summary>
    /// <param name="request">What the user is asked to approve.</param>
    /// <returns>The dialog, not yet shown.</returns>
    public static ContentDialog Create(PluginConsentRequest request)
    {
        var panel = new StackPanel { Spacing = 8, Width = 460 };
        panel.Children.Add(new TextBlock
        {
            Text = $"{request.PluginName} {request.Version}",
            Style = (Style)Application.Current.Resources["YaapicBodyStrongTextStyle"],
        });
        panel.Children.Add(Line(request.Publisher));
        panel.Children.Add(Line(request.LocationText));
        panel.Children.Add(Section(Strings.PluginsContributes, request.Contributions));
        panel.Children.Add(Section(Strings.PluginsNetwork, request.NetworkHosts));
        panel.Children.Add(new InfoBar
        {
            Severity = InfoBarSeverity.Warning,
            IsOpen = true,
            IsClosable = false,
            Message = request.Warning,
        });
        return new ContentDialog
        {
            Title = request.Title,
            Content = new ScrollViewer { MaxHeight = 520, Content = panel },
            PrimaryButtonText = request.ConfirmText,
            PrimaryButtonStyle = (Style)Application.Current.Resources["YaapicPrimaryButtonStyle"],
            CloseButtonText = Strings.CommonCancel,
            CloseButtonStyle = (Style)Application.Current.Resources["YaapicDialogButtonStyle"],
            DefaultButton = ContentDialogButton.Close,
        };
    }

    private static TextBlock Line(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Style = (Style)Application.Current.Resources["YaapicDialogBodyTextStyle"],
    };

    private static StackPanel Section(string header, IReadOnlyList<PluginConsentLine> lines)
    {
        var section = new StackPanel { Spacing = 2 };
        section.Children.Add(new TextBlock { Text = header, Style = (Style)Application.Current.Resources["YaapicBodyStrongTextStyle"] });
        foreach (var line in lines)
        {
            var row = Line(line.Text);
            if (line.IsNew)
            {
                row.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["YaapicWarningBrush"];
            }

            section.Children.Add(row);
        }

        return section;
    }
}
