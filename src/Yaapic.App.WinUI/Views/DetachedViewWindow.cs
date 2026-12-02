using System.Windows.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Yaapic.App.WinUI.Presentation;
using Yaapic.Localization;

namespace Yaapic.App.WinUI.Views;

/// <summary>A secondary window hosting one detached view under a title bar and a "back to the main window" toolbar (ADR 0029).</summary>
internal sealed class DetachedViewWindow : Window
{
    private const int MinWidth = 800;
    private const int MinHeight = 560;
    private static RectInt32? s_lastBounds;

    private readonly Grid _root;
    private readonly Grid _titleBar;
    private readonly Border _toolbar;

    /// <summary>Creates the window; the caller activates it.</summary>
    /// <param name="title">The window title and title bar text.</param>
    /// <param name="content">The view to host.</param>
    /// <param name="redock">The command behind the "back to the main window" button.</param>
    /// <param name="theme">The element theme of the main window.</param>
    internal DetachedViewWindow(string title, FrameworkElement content, ICommand redock, ElementTheme theme)
    {
        Title = title;
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;

        var caption = new TextBlock
        {
            Text = title,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 0, 0),
            Style = (Style)Application.Current.Resources["YaapicCaptionTextStyle"],
        };
        _titleBar = new Grid { Height = 48, Children = { caption } };

        var redockButton = new Button
        {
            Style = (Style)Application.Current.Resources["YaapicIconButtonStyle"],
            Width = 32,
            Height = 32,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            Command = redock,
            Content = new FontIcon { Glyph = "", FontSize = 16 }, // BackToWindow
        };
        AutomationProperties.SetName(redockButton, Strings.ShellRedockView);
        AutomationProperties.SetAutomationId(redockButton, "RedockView");
        ToolTipService.SetToolTip(redockButton, Strings.ShellRedockView);
        _toolbar = new Border { Height = 40, BorderThickness = new Thickness(0, 0, 0, 1), Child = redockButton };

        _root = new Grid { RequestedTheme = theme };
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(_toolbar, 1);
        Grid.SetRow(content, 2);
        _root.Children.Add(_titleBar);
        _root.Children.Add(_toolbar);
        _root.Children.Add(content);
        Content = _root;
        SetTitleBar(_titleBar);
        ApplyLook();
        _root.ActualThemeChanged += (_, _) => ApplyLook();

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = MinWidth;
            presenter.PreferredMinimumHeight = MinHeight;
        }

        if (s_lastBounds is { } bounds)
        {
            AppWindow.MoveAndResize(bounds);
        }
        else
        {
            AppWindow.Resize(new SizeInt32(1000, 700));
        }

        AppWindow.Closing += (_, _) => s_lastBounds = new RectInt32(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);
    }

    /// <summary>Gets or sets whether the whole application is closing, so the owner does not re-dock the view.</summary>
    internal bool ClosingForShutdown { get; set; }

    /// <summary>Applies the element theme of the main window.</summary>
    /// <param name="theme">The element theme.</param>
    internal void SetTheme(ElementTheme theme) => _root.RequestedTheme = theme;

    // Brushes come from the theme dictionary of the window theme (a code lookup only sees the application theme).
    private void ApplyLook()
    {
        var light = _root.ActualTheme == ElementTheme.Light;
        _root.Background = BrushMap.Themed("YaapicSurfaceAppBrush", light);
        _titleBar.Background = BrushMap.Themed("YaapicSurfaceAppBrush", light);
        _toolbar.BorderBrush = BrushMap.Themed("YaapicBorderDefaultBrush", light);
        CaptionColors.Apply(AppWindow.TitleBar, light);
    }
}
