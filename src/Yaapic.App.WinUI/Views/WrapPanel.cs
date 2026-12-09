using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Yaapic.App.WinUI.Views;

/// <summary>Lays its children out left to right and starts a new line when the next child no longer fits (WinUI has no built-in wrap panel).</summary>
public sealed partial class WrapPanel : Panel
{
    /// <inheritdoc/>
    protected override Windows.Foundation.Size MeasureOverride(Windows.Foundation.Size availableSize)
    {
        double x = 0, lineHeight = 0, height = 0, width = 0;
        foreach (var child in Children)
        {
            child.Measure(new Windows.Foundation.Size(availableSize.Width, availableSize.Height));
            var size = child.DesiredSize;
            if (x > 0 && x + size.Width > availableSize.Width)
            {
                height += lineHeight;
                x = 0;
                lineHeight = 0;
            }

            x += size.Width;
            lineHeight = Math.Max(lineHeight, size.Height);
            width = Math.Max(width, x);
        }

        return new Windows.Foundation.Size(double.IsInfinity(availableSize.Width) ? width : Math.Min(width, availableSize.Width), height + lineHeight);
    }

    /// <inheritdoc/>
    protected override Windows.Foundation.Size ArrangeOverride(Windows.Foundation.Size finalSize)
    {
        double x = 0, y = 0, lineHeight = 0;
        foreach (var child in Children)
        {
            var size = child.DesiredSize;
            if (x > 0 && x + size.Width > finalSize.Width)
            {
                y += lineHeight;
                x = 0;
                lineHeight = 0;
            }

            child.Arrange(new Windows.Foundation.Rect(x, y, size.Width, size.Height));
            x += size.Width;
            lineHeight = Math.Max(lineHeight, size.Height);
        }

        return finalSize;
    }
}
