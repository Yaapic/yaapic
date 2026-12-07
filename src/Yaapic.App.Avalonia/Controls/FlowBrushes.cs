using Avalonia.Controls;
using Avalonia.Media;

namespace Yaapic.App.Avalonia.Controls;

/// <summary>Looks up the design-token brushes the flow canvas draws with, for the theme variant a control displays.</summary>
internal static class FlowBrushes
{
    /// <summary>Gets the brush resource <paramref name="key"/> for the theme variant of <paramref name="control"/>.</summary>
    /// <param name="control">The control the brush is looked up from.</param>
    /// <param name="key">The resource key.</param>
    /// <returns>The brush, or gray when the resource is missing.</returns>
    public static IBrush Find(Control control, string key) =>
        control.TryFindResource(key, control.ActualThemeVariant, out var value) && value is IBrush brush ? brush : Brushes.Gray;
}
