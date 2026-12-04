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

    /// <inheritdoc/>
    protected override DependencyObject GetContainerForItemOverride() => new FlowNodeView();

    /// <inheritdoc/>
    protected override bool IsItemItsOwnContainerOverride(object item) => item is FlowNodeView;

    /// <inheritdoc/>
    protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
    {
        var view = (FlowNodeView)element;
        view.ApplyBrushes(_brushes);
        view.Bind((FlowNodeViewModel)item);
    }

    /// <inheritdoc/>
    protected override void ClearContainerForItemOverride(DependencyObject element, object item) => ((FlowNodeView)element).Unbind();
}
