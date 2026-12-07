namespace Yaapic.Core.Flows.Canvas;

/// <summary>A cubic Bézier curve.</summary>
/// <param name="P0">The start point.</param>
/// <param name="P1">The first control point.</param>
/// <param name="P2">The second control point.</param>
/// <param name="P3">The end point.</param>
public readonly record struct FlowBezier(FlowPoint P0, FlowPoint P1, FlowPoint P2, FlowPoint P3)
{
    /// <summary>Evaluates the curve.</summary>
    /// <param name="t">The parameter, from 0 (start) to 1 (end).</param>
    /// <returns>The point of the curve at <paramref name="t"/>.</returns>
    public FlowPoint At(double t)
    {
        var u = 1 - t;
        var a = u * u * u;
        var b = 3 * u * u * t;
        var c = 3 * u * t * t;
        var d = t * t * t;
        return new FlowPoint(
            a * P0.X + b * P1.X + c * P2.X + d * P3.X,
            a * P0.Y + b * P1.Y + c * P2.Y + d * P3.Y);
    }

    /// <summary>Gets the minimum distance from a point to the curve, sampled as a polyline.</summary>
    /// <param name="p">The point.</param>
    /// <param name="segments">The number of polyline pieces.</param>
    /// <returns>The distance.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="segments"/> is less than 1.</exception>
    public double DistanceTo(FlowPoint p, int segments = 24)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(segments, 1);
        var best = double.MaxValue;
        var previous = P0;
        for (var i = 1; i <= segments; i++)
        {
            var next = At((double)i / segments);
            best = Math.Min(best, SegmentDistance(p, previous, next));
            previous = next;
        }

        return best;
    }

    private static double SegmentDistance(FlowPoint p, FlowPoint a, FlowPoint b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var lengthSquared = dx * dx + dy * dy;
        var t = lengthSquared == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lengthSquared, 0, 1);
        return Math.Sqrt(Math.Pow(p.X - (a.X + t * dx), 2) + Math.Pow(p.Y - (a.Y + t * dy), 2));
    }
}
