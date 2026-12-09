using System.ComponentModel;
using Microsoft.UI.Composition;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Yaapic.App.WinUI.Presentation;
using Yaapic.Domain.Flows;
using Yaapic.ViewModels.Flows;

namespace Yaapic.App.WinUI.Views;

/// <summary>
/// One node of <see cref="FlowCanvas"/>: a rounded card (kind glyph, title, summary, warning, run count and badge) with its port dots and
/// labels, positioned on the node layer from <see cref="FlowNodeViewModel.X"/> and <see cref="FlowNodeViewModel.Y"/> in code-behind
/// (WinUI does not evaluate bindings in container style setters, ADR 0031).
/// </summary>
public sealed partial class FlowNodeView : Canvas
{
    private const double PortSize = 10;
    private const double PortLabelWidth = 150;

    private readonly Border _card = new() { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 3, 8, 0) };
    private readonly Border _glow = new() { CornerRadius = new CornerRadius(10), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
    private readonly FontIcon _glyph = new() { FontSize = 14, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _title = new()
    {
        FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap,
    };

    private readonly TextBlock _summary = new() { TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap };
    private readonly FontIcon _warning = new()
    {
        Glyph = "", FontSize = 12, Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
    };

    private readonly TextBlock _count = new() { Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Ellipse _ring = new() { Width = 12, Height = 12, StrokeThickness = 2 };
    private readonly FontIcon _badge = new() { FontSize = 12 };
    private readonly Grid _badgeHost = new() { Width = 14, Height = 14, Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly List<Ellipse> _dots = [];
    private readonly List<TextBlock> _labels = [];
    private FlowCanvasBrushes _brushes = FlowCanvasBrushes.For(false);
    private FlowNodeViewModel? _node;
    private double _zoom = 1;
    private bool _animated;
    private bool _reduceMotion;
    private bool _pulsing;

    /// <summary>Initializes an empty node view; <see cref="FlowNodeHost"/> binds it to a node.</summary>
    public FlowNodeView()
    {
        var resources = Application.Current.Resources;
        _title.Style = (Style)resources["YaapicBodyStrongTextStyle"];
        _summary.Style = (Style)resources["YaapicCaptionTextStyle"];
        _count.Style = (Style)resources["YaapicCaptionTextStyle"];
        _badgeHost.Children.Add(_ring);
        _badgeHost.Children.Add(_badge);
        _ring.HorizontalAlignment = _badge.HorizontalAlignment = HorizontalAlignment.Center;
        _ring.VerticalAlignment = _badge.VerticalAlignment = VerticalAlignment.Center;

        var header = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition(),
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = GridLength.Auto },
            },
        };
        Grid.SetColumn(_title, 1);
        Grid.SetColumn(_warning, 2);
        Grid.SetColumn(_count, 3);
        Grid.SetColumn(_badgeHost, 4);
        header.Children.Add(_glyph);
        header.Children.Add(_title);
        header.Children.Add(_warning);
        header.Children.Add(_count);
        header.Children.Add(_badgeHost);
        _card.Child = new StackPanel { Children = { header, _summary } };
        SetLeft(_glow, -4);
        SetTop(_glow, -4);
        Children.Add(_glow);
        Children.Add(_card);
    }

    /// <summary>Shows a node and follows its changes.</summary>
    /// <param name="node">The node view model.</param>
    public void Bind(FlowNodeViewModel node)
    {
        ArgumentNullException.ThrowIfNull(node);
        Unbind();
        _node = node;
        Width = _card.Width = node.Width;
        Height = _card.Height = node.Height;
        _glow.Width = node.Width + 8;
        _glow.Height = node.Height + 8;
        _glyph.Glyph = KindGlyph(node.Kind);
        BuildPorts(node);
        node.PropertyChanged += OnNodeChanged;
        Place();
        ShowTexts();
        ShowWarning();
        ApplyBrushes(_brushes);
    }

    /// <summary>Stops following the bound node.</summary>
    public void Unbind()
    {
        if (_node is not null)
        {
            _node.PropertyChanged -= OnNodeChanged;
            _node = null;
        }
    }

    /// <summary>Applies the brushes of the displayed theme.</summary>
    /// <param name="brushes">The canvas brushes.</param>
    internal void ApplyBrushes(FlowCanvasBrushes brushes)
    {
        _brushes = brushes;
        _glow.Background = brushes.Accent;
        _summary.Foreground = _count.Foreground = _glyph.Foreground = brushes.Muted;
        if (_node is not null)
        {
            ShowWarning();
        }
        _ring.Stroke = brushes.Accent;
        foreach (var dot in _dots)
        {
            dot.Fill = brushes.Muted;
        }

        foreach (var label in _labels)
        {
            label.Foreground = brushes.Muted;
        }

        ShowSelection();
        ShowRunState();
    }

    private static string KindGlyph(FlowNodeKind kind) => kind switch
    {
        FlowNodeKind.Start => "", // Play
        FlowNodeKind.End => "", // Stop
        FlowNodeKind.Request => "", // Send
        FlowNodeKind.Script => "", // Code
        FlowNodeKind.Condition => "", // Switch
        FlowNodeKind.ForEach => "", // RepeatAll
        FlowNodeKind.Delay => "", // Recent
        FlowNodeKind.SetVariable => "", // Edit
        FlowNodeKind.Flow => "", // Link
        _ => "", // Checklist (assert)
    };

    private void BuildPorts(FlowNodeViewModel node)
    {
        foreach (var element in _dots.Cast<UIElement>().Concat(_labels))
        {
            Children.Remove(element);
        }

        _dots.Clear();
        _labels.Clear();
        var caption = (Style)Application.Current.Resources["YaapicCaptionTextStyle"];
        foreach (var port in node.Ports)
        {
            var dot = new Ellipse { Width = PortSize, Height = PortSize };
            SetLeft(dot, port.X - PortSize / 2);
            SetTop(dot, port.Y - PortSize / 2);
            _dots.Add(dot);
            Children.Add(dot);
            if (port.Label.Length > 0)
            {
                var label = new TextBlock
                {
                    Text = port.Label, Style = caption, Width = PortLabelWidth, TextAlignment = TextAlignment.Right,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                };
                SetLeft(label, port.X - PortSize - PortLabelWidth);
                SetTop(label, port.Y - 8);
                _labels.Add(label);
                Children.Add(label);
            }
        }
    }

    private void OnNodeChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(FlowNodeViewModel.X) or nameof(FlowNodeViewModel.Y):
                Place();
                break;
            case nameof(FlowNodeViewModel.Title) or nameof(FlowNodeViewModel.Summary) or nameof(FlowNodeViewModel.AccessibleName):
                ShowTexts();
                break;
            case nameof(FlowNodeViewModel.IsSelected):
                ShowSelection();
                break;
            case nameof(FlowNodeViewModel.RunState) or nameof(FlowNodeViewModel.RunCountText) or nameof(FlowNodeViewModel.RunStateText)
                or nameof(FlowNodeViewModel.ConnectHint):
                ShowRunState();
                break;
            case nameof(FlowNodeViewModel.HasError) or nameof(FlowNodeViewModel.HasWarning) or nameof(FlowNodeViewModel.IssueText) or nameof(FlowNodeViewModel.ToolTipText):
                ShowWarning();
                break;
        }
    }

    private void Place()
    {
        SetLeft(this, _node!.X);
        SetTop(this, _node.Y);
    }

    private void ShowTexts()
    {
        _title.Text = _node!.Title;
        _summary.Text = _node.Summary;
        AutomationProperties.SetName(this, _node.AccessibleName);
    }

    // The issues are also the node's help text and its outcome the full description: the content layer is not hit-tested
    // (composition viewport), so there is no hover tooltip.
    private void ShowWarning()
    {
        _warning.Visibility = _node!.HasError || _node.HasWarning ? Visibility.Visible : Visibility.Collapsed;
        _warning.Glyph = FlowMap.IssueGlyph(_node.HasError ? FlowIssueSeverity.Error : FlowIssueSeverity.Warning);
        _warning.Foreground = _node.HasError ? _brushes.Error : _brushes.Warning;
        AutomationProperties.SetHelpText(this, _node.IssueText);
        AutomationProperties.SetFullDescription(this, _node.ToolTipText);
    }

    private void ShowSelection()
    {
        // While a connection is dragged, a node that can take it is outlined like a selected one.
        var selected = _node?.IsSelected == true || _node?.ConnectHint == FlowConnectHint.Target;
        var state = _node?.RunState ?? FlowNodeRunState.None;
        var stateBrush = state switch
        {
            FlowNodeRunState.Running => _brushes.Accent,
            FlowNodeRunState.Passed => _brushes.Ok,
            FlowNodeRunState.Failed or FlowNodeRunState.Error => _brushes.Error,
            FlowNodeRunState.Skipped => _brushes.Muted,
            _ => null,
        };
        _card.BorderBrush = selected ? _brushes.Accent : stateBrush ?? _brushes.Border;
        // The canvas scales the node by the zoom: widen the outline so it stays about 2 px on screen when zoomed out.
        _card.BorderThickness = new Thickness(selected || stateBrush is not null ? Math.Max(2, 2 / _zoom) : 1);
    }

    /// <summary>Sets the motion flags of the canvas (run animation and operating-system reduced motion).</summary>
    /// <param name="animated">Whether a run is in progress and motion is allowed.</param>
    /// <param name="reduceMotion">Whether the operating system asks for no animation.</param>
    internal void ApplyMotion(bool animated, bool reduceMotion)
    {
        _animated = animated;
        _reduceMotion = reduceMotion;
        _card.BackgroundTransition = reduceMotion ? null : new BrushTransition { Duration = TimeSpan.FromMilliseconds(FlowRunMotion.StateFadeMs) };
        ShowRunState();
    }

    /// <summary>Sets the canvas zoom the selection outline compensates for.</summary>
    /// <param name="zoom">The canvas zoom factor.</param>
    internal void ApplyZoom(double zoom)
    {
        _zoom = zoom;
        ShowSelection();
    }

    private void ShowRunState()
    {
        var state = _node?.RunState ?? FlowNodeRunState.None;
        _count.Text = _node?.RunCountText ?? "";
        ShowSelection();
        _card.Background = state switch
        {
            FlowNodeRunState.Passed => _brushes.OkBackground,
            FlowNodeRunState.Failed or FlowNodeRunState.Error => _brushes.ErrorBackground,
            _ => _brushes.Card,
        };
        Opacity = state == FlowNodeRunState.NotReached || _node?.ConnectHint == FlowConnectHint.Dimmed ? FlowRunMotion.NotReachedOpacity : 1;
        AutomationProperties.SetItemStatus(this, _node?.RunStateText ?? "");
        ShowGlow(state == FlowNodeRunState.Running);
        _badgeHost.Visibility = state == FlowNodeRunState.None ? Visibility.Collapsed : Visibility.Visible;
        _ring.Visibility = state == FlowNodeRunState.Running ? Visibility.Visible : Visibility.Collapsed;
        (_badge.Glyph, _badge.Foreground) = state switch
        {
            FlowNodeRunState.Passed => ("", _brushes.Ok), // CheckMark
            FlowNodeRunState.Failed => ("", _brushes.Error), // Cancel
            FlowNodeRunState.Error => ("", _brushes.Error), // Error
            FlowNodeRunState.Skipped => ("", _brushes.Muted), // Remove
            _ => ("", _brushes.Muted),
        };
    }

    private void ShowGlow(bool running)
    {
        _glow.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        var pulse = running && _animated && !_reduceMotion;
        if (pulse == _pulsing)
        {
            if (!pulse && running)
            {
                ElementCompositionPreview.GetElementVisual(_glow).Opacity = 0.6f;
            }

            return;
        }

        _pulsing = pulse;
        var visual = ElementCompositionPreview.GetElementVisual(_glow);
        visual.StopAnimation("Opacity");
        visual.Opacity = 0.6f;
        if (!pulse)
        {
            return;
        }

        var animation = visual.Compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0f, 0.25f);
        animation.InsertKeyFrame(0.5f, 0.8f);
        animation.InsertKeyFrame(1f, 0.25f);
        animation.Duration = TimeSpan.FromMilliseconds(FlowRunMotion.PulsePeriodMs);
        animation.IterationBehavior = AnimationIterationBehavior.Forever;
        visual.StartAnimation("Opacity", animation);
    }
}
