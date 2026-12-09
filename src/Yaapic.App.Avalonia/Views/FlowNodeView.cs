using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Yaapic.App.Avalonia.Controls;
using Yaapic.Domain.Flows;
using Yaapic.ViewModels.Flows;
using Path = Avalonia.Controls.Shapes.Path;

namespace Yaapic.App.Avalonia.Views;

/// <summary>
/// One node of <see cref="FlowCanvas"/>: a rounded card (kind glyph, title, summary, warning, run count and badge) with its port dots and
/// labels. It follows its <see cref="FlowNodeViewModel"/> (the data context) for everything but the position, which the item container
/// theme binds to <c>Canvas.Left</c> and <c>Canvas.Top</c>.
/// </summary>
public sealed class FlowNodeView : Canvas
{
    private const double PortSize = 10;
    private const double PortLabelWidth = 150;

    private static readonly Geometry Play = Geometry.Parse("M7 5l12 7-12 7z");
    private static readonly Geometry Stop = Geometry.Parse("M6 6h12v12h-12z");
    private static readonly Geometry Switch = Geometry.Parse("M4 8h10l-3-3M20 16h-10l3 3");
    private static readonly Geometry Repeat = Geometry.Parse("M4 11v-1a3 3 0 0 1 3-3h13l-3-3M20 13v1a3 3 0 0 1-3 3h-13l3 3");
    private static readonly Geometry Clock = Geometry.Parse("M12 4a8 8 0 1 0 0.01 0zM12 8v4l3 2");
    private static readonly Geometry Edit = Geometry.Parse("M4 20l1-4 11-11 3 3-11 11zM14 7l3 3");
    private static readonly Geometry Checklist = Geometry.Parse("M4 7l2 2 3-3M4 16l2 2 3-3M12 8h8M12 17h8");
    private static readonly Geometry Check = Geometry.Parse("M5 12l5 5 9-10");
    private static readonly Geometry Cross = Geometry.Parse("M6 6l12 12M18 6l-12 12");
    private static readonly Geometry Exclamation = Geometry.Parse("M12 5v9M12 18v1");
    private static readonly Geometry Dash = Geometry.Parse("M6 12h12");
    private static readonly Geometry ErrorMark = Geometry.Parse("M12 3a9 9 0 1 0 0.01 0zM12 8v5M12 16v1");
    private static readonly Geometry Triangle = Geometry.Parse("M12 4l9 16h-18zM12 10v4M12 17v1");

    private readonly Border _card = new() { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 3, 8, 0) };
    private readonly Border _glow = new() { CornerRadius = new CornerRadius(10), IsVisible = false, IsHitTestVisible = false };
    private readonly Path _glyph = Icon(14);
    private readonly TextBlock _title = new()
    {
        FontWeight = FontWeight.SemiBold,
        FontSize = 13,
        TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private readonly TextBlock _summary = new() { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Path _warning = Icon(12);
    private readonly TextBlock _count = new() { FontSize = 11, Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Ellipse _ring = new() { Width = 12, Height = 12, StrokeThickness = 2 };
    private readonly Path _badge = Icon(12);
    private readonly Panel _badgeHost = new() { Width = 14, Height = 14, Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly List<Ellipse> _dots = [];
    private readonly List<TextBlock> _labels = [];
    private FlowNodeViewModel? _node;
    private FlowCanvasViewModel? _canvas;
    private CancellationTokenSource? _pulse;

    /// <summary>Initializes an empty node view; it binds itself when its data context is set.</summary>
    public FlowNodeView()
    {
        _warning.Margin = new Thickness(4, 0, 0, 0);
        _warning.Data = Triangle;
        _ring.HorizontalAlignment = _badge.HorizontalAlignment = HorizontalAlignment.Center;
        _ring.VerticalAlignment = _badge.VerticalAlignment = VerticalAlignment.Center;
        _badgeHost.Children.Add(_ring);
        _badgeHost.Children.Add(_badge);

        var header = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto),
            },
        };
        _glyph.Margin = new Thickness(0, 0, 6, 0);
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
        DataContextChanged += (_, _) => Bind(DataContext as FlowNodeViewModel);
        AttachedToVisualTree += (_, _) =>
        {
            ApplyBrushes();
            _canvas = this.FindAncestorOfType<FlowCanvas>()?.ViewModel;
            if (_canvas is not null)
            {
                _canvas.PropertyChanged += OnCanvasChanged;
            }

            ApplyMotion();
            ShowSelection();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            if (_canvas is not null)
            {
                _canvas.PropertyChanged -= OnCanvasChanged;
                _canvas = null;
            }

            StopPulse();
        };
        ActualThemeVariantChanged += (_, _) => ApplyBrushes();
    }

    private static Path Icon(double size) => new()
    {
        Width = size,
        Height = size,
        Stretch = Stretch.Uniform,
        StrokeThickness = 1.8,
        StrokeJoin = PenLineJoin.Round,
        StrokeLineCap = PenLineCap.Round,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private static Geometry KindGeometry(FlowNodeKind kind) => kind switch
    {
        FlowNodeKind.Start => Play,
        FlowNodeKind.End => Stop,
        FlowNodeKind.Request => (Geometry)Application.Current!.FindResource("YiSend")!,
        FlowNodeKind.Script => (Geometry)Application.Current!.FindResource("YiCodegen")!,
        FlowNodeKind.Condition => Switch,
        FlowNodeKind.ForEach => Repeat,
        FlowNodeKind.Delay => Clock,
        FlowNodeKind.SetVariable => Edit,
        FlowNodeKind.Flow => (Geometry)Application.Current!.FindResource("YiFlow")!,
        _ => Checklist,
    };

    private void Bind(FlowNodeViewModel? node)
    {
        if (_node is not null)
        {
            _node.PropertyChanged -= OnNodeChanged;
        }

        _node = node;
        if (node is null)
        {
            return;
        }

        Width = _card.Width = node.Width;
        Height = _card.Height = node.Height;
        _glow.Width = node.Width + 8;
        _glow.Height = node.Height + 8;
        _glyph.Data = KindGeometry(node.Kind);
        BuildPorts(node);
        node.PropertyChanged += OnNodeChanged;
        ShowTexts();
        ShowWarning();
        ApplyBrushes();
    }

    private void ApplyBrushes()
    {
        var muted = FlowBrushes.Find(this, "YaapicTextSecondaryBrush");
        _glow.Background = FlowBrushes.Find(this, "YaapicAccentFillBrush");
        _title.Foreground = FlowBrushes.Find(this, "YaapicTextPrimaryBrush");
        _summary.Foreground = _count.Foreground = _glyph.Stroke = muted;
        if (_node is not null)
        {
            ShowWarning();
        }

        _ring.Stroke = FlowBrushes.Find(this, "YaapicAccentFillBrush");
        foreach (var dot in _dots)
        {
            dot.Fill = muted;
        }

        foreach (var label in _labels)
        {
            label.Foreground = muted;
        }

        ShowSelection();
        ShowRunState();
    }

    private void BuildPorts(FlowNodeViewModel node)
    {
        foreach (var element in _dots.Cast<Control>().Concat(_labels))
        {
            Children.Remove(element);
        }

        _dots.Clear();
        _labels.Clear();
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
                    Text = port.Label,
                    FontSize = 11,
                    Width = PortLabelWidth,
                    TextAlignment = TextAlignment.Right,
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

    private void ShowTexts()
    {
        _title.Text = _node!.Title;
        _summary.Text = _node.Summary;
        AutomationProperties.SetName(this, _node.AccessibleName);
    }

    private void ShowWarning()
    {
        _warning.IsVisible = _node!.HasError || _node.HasWarning;
        _warning.Data = _node.HasError ? ErrorMark : Triangle;
        _warning.Stroke = FlowBrushes.Find(this, _node.HasError ? "YaapicDangerBrush" : "YaapicWarningBrush");
        AutomationProperties.SetHelpText(this, _node.IssueText);
        ToolTip.SetTip(this, _node.ToolTipText.Length == 0 ? null : _node.ToolTipText);
    }

    private void OnCanvasChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FlowCanvasViewModel.Zoom) && _node?.IsSelected == true)
        {
            ShowSelection();
        }
        else if (e.PropertyName is nameof(FlowCanvasViewModel.IsRunAnimated) or nameof(FlowCanvasViewModel.ReduceMotion))
        {
            ApplyMotion();
        }
    }

    private void ApplyMotion()
    {
        _card.Transitions = _canvas?.ReduceMotion == true
            ? null
            : [new BrushTransition { Property = Border.BackgroundProperty, Duration = TimeSpan.FromMilliseconds(FlowRunMotion.StateFadeMs) }];
        ShowRunState();
    }

    private void ShowSelection()
    {
        // While a connection is dragged, a node that can take it is outlined like a selected one.
        var selected = _node?.IsSelected == true || _node?.ConnectHint == FlowConnectHint.Target;
        var stateKey = (_node?.RunState ?? FlowNodeRunState.None) switch
        {
            FlowNodeRunState.Running => "YaapicAccentFillBrush",
            FlowNodeRunState.Passed => "YaapicSuccessBrush",
            FlowNodeRunState.Failed or FlowNodeRunState.Error => "YaapicDangerBrush",
            FlowNodeRunState.Skipped => "YaapicTextSecondaryBrush",
            _ => null,
        };
        _card.BorderBrush = FlowBrushes.Find(this, selected ? "YaapicAccentFillBrush" : stateKey ?? "YaapicBorderDefaultBrush");
        // The canvas scales the node by the zoom: widen the outline so it stays about 2 px on screen when zoomed out.
        _card.BorderThickness = new Thickness(selected || stateKey is not null ? Math.Max(2, 2 / (_canvas?.Zoom ?? 1)) : 1);
    }

    private void ShowRunState()
    {
        var state = _node?.RunState ?? FlowNodeRunState.None;
        _count.Text = _node?.RunCountText ?? "";
        ShowSelection();
        _card.Background = FlowBrushes.Find(this, state switch
        {
            FlowNodeRunState.Passed => "YaapicSuccessBackgroundBrush",
            FlowNodeRunState.Failed or FlowNodeRunState.Error => "YaapicDangerBackgroundBrush",
            _ => "YaapicSurfaceRaisedBrush",
        });
        Opacity = state == FlowNodeRunState.NotReached || _node?.ConnectHint == FlowConnectHint.Dimmed ? FlowRunMotion.NotReachedOpacity : 1;
        AutomationProperties.SetItemStatus(this, _node?.RunStateText ?? "");
        ShowGlow(state == FlowNodeRunState.Running);
        _badgeHost.IsVisible = state != FlowNodeRunState.None;
        _ring.IsVisible = state == FlowNodeRunState.Running;
        _badge.IsVisible = state != FlowNodeRunState.Running;
        (_badge.Data, _badge.Stroke) = state switch
        {
            FlowNodeRunState.Passed => (Check, FlowBrushes.Find(this, "YaapicSuccessBrush")),
            FlowNodeRunState.Failed => (Cross, FlowBrushes.Find(this, "YaapicDangerBrush")),
            FlowNodeRunState.Error => (Exclamation, FlowBrushes.Find(this, "YaapicDangerBrush")),
            _ => (Dash, FlowBrushes.Find(this, "YaapicTextSecondaryBrush")),
        };
    }

    private void ShowGlow(bool running)
    {
        _glow.IsVisible = running;
        var pulse = running && _canvas?.IsRunAnimated == true;
        if (pulse == (_pulse is not null))
        {
            return;
        }

        StopPulse();
        _glow.Opacity = 0.6;
        if (!pulse)
        {
            return;
        }

        _pulse = new CancellationTokenSource();
        var animation = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(FlowRunMotion.PulsePeriodMs),
            IterationCount = IterationCount.Infinite,
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0.25) } },
                new KeyFrame { Cue = new Cue(0.5), Setters = { new Setter(OpacityProperty, 0.8) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 0.25) } },
            },
        };
        _ = animation.RunAsync(_glow, _pulse.Token);
    }

    private void StopPulse()
    {
        _pulse?.Cancel();
        _pulse?.Dispose();
        _pulse = null;
    }
}
