namespace Yaapic.Core.Flows.Canvas;

/// <summary>The canvas viewport: <c>screen = canvas × zoom + offset</c>, the offset in screen pixels.</summary>
/// <param name="Zoom">The zoom, from <see cref="FlowGeometry.MinZoom"/> to <see cref="FlowGeometry.MaxZoom"/>.</param>
/// <param name="OffsetX">The horizontal offset, in screen pixels.</param>
/// <param name="OffsetY">The vertical offset, in screen pixels.</param>
public readonly record struct FlowViewport(double Zoom, double OffsetX, double OffsetY)
{
    /// <summary>Gets the viewport at zoom 1 without offset.</summary>
    public static FlowViewport Default { get; } = new(1, 0, 0);

    /// <summary>Converts a screen point to canvas units.</summary>
    /// <param name="screen">The screen point.</param>
    /// <returns>The canvas point.</returns>
    public FlowPoint ToCanvas(FlowPoint screen) => new((screen.X - OffsetX) / Zoom, (screen.Y - OffsetY) / Zoom);

    /// <summary>Converts a canvas point to screen pixels.</summary>
    /// <param name="canvas">The canvas point.</param>
    /// <returns>The screen point.</returns>
    public FlowPoint ToScreen(FlowPoint canvas) => new(canvas.X * Zoom + OffsetX, canvas.Y * Zoom + OffsetY);

    /// <summary>Zooms about a screen point, which keeps the same canvas point under it.</summary>
    /// <param name="screen">The screen point (usually the pointer).</param>
    /// <param name="factor">The zoom factor; the result is clamped to the zoom range.</param>
    /// <returns>The new viewport.</returns>
    public FlowViewport ZoomAt(FlowPoint screen, double factor) =>
        WithZoomAt(screen, Math.Clamp(Zoom * factor, FlowGeometry.MinZoom, FlowGeometry.MaxZoom));

    /// <summary>Moves the viewport by a screen delta.</summary>
    /// <param name="dx">The horizontal delta, in screen pixels.</param>
    /// <param name="dy">The vertical delta, in screen pixels.</param>
    /// <returns>The new viewport.</returns>
    public FlowViewport PanBy(double dx, double dy) => this with { OffsetX = OffsetX + dx, OffsetY = OffsetY + dy };

    /// <summary>Fits content, plus <see cref="FlowGeometry.FitMargin"/>, centred in the viewport, zoom at most 1.</summary>
    /// <param name="content">The content bounds, in canvas units.</param>
    /// <param name="viewportWidth">The viewport width, in screen pixels.</param>
    /// <param name="viewportHeight">The viewport height, in screen pixels.</param>
    /// <returns>The new viewport.</returns>
    public static FlowViewport Fit(FlowRect content, double viewportWidth, double viewportHeight)
    {
        var area = content.Inflate(FlowGeometry.FitMargin);
        var zoom = Math.Clamp(Math.Min(viewportWidth / area.Width, viewportHeight / area.Height), FlowGeometry.MinZoom, 1);
        return new FlowViewport(
            zoom,
            (viewportWidth - area.Width * zoom) / 2 - area.X * zoom,
            (viewportHeight - area.Height * zoom) / 2 - area.Y * zoom);
    }

    /// <summary>Sets the zoom to 1 about the viewport centre.</summary>
    /// <param name="viewportWidth">The viewport width, in screen pixels.</param>
    /// <param name="viewportHeight">The viewport height, in screen pixels.</param>
    /// <returns>The new viewport.</returns>
    public FlowViewport ResetZoom(double viewportWidth, double viewportHeight) =>
        WithZoomAt(new FlowPoint(viewportWidth / 2, viewportHeight / 2), 1);

    private FlowViewport WithZoomAt(FlowPoint screen, double zoom)
    {
        var canvas = ToCanvas(screen);
        return new FlowViewport(zoom, screen.X - canvas.X * zoom, screen.Y - canvas.Y * zoom);
    }
}
