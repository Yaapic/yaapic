using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.ViewModels.Flows;

namespace Yaapic.App.WinUI.Views;

/// <summary>
/// The node layer of <see cref="FlowCanvas"/>: an <see cref="ItemsControl"/> (its <c>Canvas</c> panel is set in XAML) whose containers
/// are <see cref="FlowNodeView"/>s, created and removed on <c>Nodes</c> collection changes only.
/// </summary>
public sealed partial class FlowNodeHost : ItemsControl
{
    private FlowCanvasBrushes _brushes = FlowCanvasBrushes.For(false);
    private double _zoom = 1;
    private bool _animated;
    private bool _reduceMotion;

    /// <summary>Sets the brushes of every node; called by the canvas on load and theme changes.</summary>
    internal FlowCanvasBrushes Brushes
    {
        set
        {
            _brushes = value;
            if (ItemsPanelRoot is not { } panel)
            {
                return;
            }

            foreach (var child in panel.Children)
            {
                (child as FlowNodeView)?.ApplyBrushes(value);
            }
        }
    }

    /// <summary>Sets the canvas zoom of every node; called by the canvas when the viewport changes.</summary>
    internal double Zoom
    {
        set
        {
            if (value == _zoom)
            {
                return;
            }

            _zoom = value;
            if (ItemsPanelRoot is not { } panel)
            {
                return;
            }

            foreach (var child in panel.Children)
            {
                (child as FlowNodeView)?.ApplyZoom(value);
            }
        }
    }

    /// <summary>Sets the motion flags of every node; called by the canvas when the run animation or reduced motion changes.</summary>
    /// <param name="animated">Whether a run is in progress and motion is allowed.</param>
    /// <param name="reduceMotion">Whether the operating system asks for no animation.</param>
    internal void SetMotion(bool animated, bool reduceMotion)
    {
        _animated = animated;
        _reduceMotion = reduceMotion;
        if (ItemsPanelRoot is not { } panel)
        {
            return;
        }

        foreach (var child in panel.Children)
        {
            (child as FlowNodeView)?.ApplyMotion(animated, reduceMotion);
        }
    }

    /// <inheritdoc/>
    protected override DependencyObject GetContainerForItemOverride() => new FlowNodeView();

    /// <inheritdoc/>
    protected override bool IsItemItsOwnContainerOverride(object item) => item is FlowNodeView;

    /// <inheritdoc/>
    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        var view = (FlowNodeView)element;
        view.ApplyBrushes(_brushes);
        view.ApplyZoom(_zoom);
        view.ApplyMotion(_animated, _reduceMotion);
        view.Bind((FlowNodeViewModel)item);
    }

    /// <inheritdoc/>
    protected override void ClearContainerForItemOverride(DependencyObject element, object item) => ((FlowNodeView)element).Unbind();
}
