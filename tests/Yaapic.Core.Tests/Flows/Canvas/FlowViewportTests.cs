using Yaapic.Core.Flows.Canvas;
using Yaapic.Domain.Flows;

namespace Yaapic.Core.Tests.Flows.Canvas;

public class FlowViewportTests
{
    private static void Near(FlowPoint expected, FlowPoint actual)
    {
        Assert.Equal(expected.X, actual.X, 9);
        Assert.Equal(expected.Y, actual.Y, 9);
    }

    [Fact]
    public void Round_trip_between_canvas_and_screen()
    {
        var viewport = new FlowViewport(0.75, 13, -7);
        var p = new FlowPoint(123.4, -56.7);

        Near(p, viewport.ToCanvas(viewport.ToScreen(p)));
        Near(new FlowPoint(105.55, -49.525), viewport.ToScreen(p));
    }

    [Fact]
    public void Zoom_at_keeps_the_point_under_the_pointer()
    {
        var viewport = new FlowViewport(1, 10, 20);
        var pointer = new FlowPoint(300, 200);
        var canvas = viewport.ToCanvas(pointer);

        var zoomed = viewport.ZoomAt(pointer, FlowGeometry.WheelFactor);

        Assert.Equal(1.1, zoomed.Zoom, 9);
        Near(pointer, zoomed.ToScreen(canvas));
    }

    [Fact]
    public void Zoom_at_clamps_and_still_keeps_the_point()
    {
        var pointer = new FlowPoint(300, 200);
        var canvas = FlowViewport.Default.ToCanvas(pointer);

        var max = FlowViewport.Default.ZoomAt(pointer, 100);
        var min = FlowViewport.Default.ZoomAt(pointer, 0.001);

        Assert.Equal(FlowGeometry.MaxZoom, max.Zoom);
        Assert.Equal(FlowGeometry.MinZoom, min.Zoom);
        Near(pointer, max.ToScreen(canvas));
        Near(pointer, min.ToScreen(canvas));
    }

    [Fact]
    public void Pan_by_moves_the_offset() =>
        Assert.Equal(new FlowViewport(1, 15, 15), new FlowViewport(1, 10, 20).PanBy(5, -5));

    [Fact]
    public void Fit_a_wide_content()
    {
        var fit = FlowViewport.Fit(new FlowRect(0, 0, 1920, 80), 1000, 600);

        Assert.Equal(new FlowViewport(0.5, 20, 280), fit);
    }

    [Fact]
    public void Fit_a_tall_content()
    {
        var fit = FlowViewport.Fit(new FlowRect(0, 0, 200, 1120), 1000, 600);

        Assert.Equal(new FlowViewport(0.5, 450, 20), fit);
    }

    [Fact]
    public void Fit_never_zooms_in_past_1_and_centres()
    {
        var fit = FlowViewport.Fit(new FlowRect(100, 100, 200, 64), 1000, 600);

        Assert.Equal(new FlowViewport(1, 300, 168), fit);
    }

    [Fact]
    public void Fit_is_not_called_for_an_empty_flow() =>
        Assert.Null(FlowGeometry.ContentBounds(new FlowDefinition(Guid.NewGuid(), "f", [], [], []).Nodes));

    [Fact]
    public void Reset_zoom_keeps_the_centre()
    {
        var viewport = new FlowViewport(0.5, 40, -30);
        var centre = new FlowPoint(500, 300);
        var canvas = viewport.ToCanvas(centre);

        var reset = viewport.ResetZoom(1000, 600);

        Assert.Equal(1, reset.Zoom);
        Near(centre, reset.ToScreen(canvas));
    }
}
