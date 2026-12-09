namespace Yaapic.Core.Flows.Canvas;

/// <summary>An axis-aligned rectangle in canvas units.</summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public readonly record struct FlowRect(double X, double Y, double Width, double Height)
{
    /// <summary>Tells whether a point lies inside the rectangle, edges included.</summary>
    /// <param name="p">The point.</param>
    /// <returns><see langword="true"/> when the point is inside.</returns>
    public bool Contains(FlowPoint p) => p.X >= X && p.X <= X + Width && p.Y >= Y && p.Y <= Y + Height;

    /// <summary>Tells whether the rectangle shares at least one point with another, edges included.</summary>
    /// <param name="other">The other rectangle.</param>
    /// <returns><see langword="true"/> when they overlap or touch.</returns>
    public bool Intersects(FlowRect other) =>
        X <= other.X + other.Width && other.X <= X + Width && Y <= other.Y + other.Height && other.Y <= Y + Height;

    /// <summary>Gets the rectangle spanned by two opposite corners, in any order.</summary>
    /// <param name="a">One corner.</param>
    /// <param name="b">The opposite corner.</param>
    /// <returns>The rectangle.</returns>
    public static FlowRect FromCorners(FlowPoint a, FlowPoint b) =>
        new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    /// <summary>Gets the smallest rectangle holding this one and another.</summary>
    /// <param name="other">The other rectangle.</param>
    /// <returns>The union.</returns>
    public FlowRect Union(FlowRect other)
    {
        var left = Math.Min(X, other.X);
        var top = Math.Min(Y, other.Y);
        return new FlowRect(left, top, Math.Max(X + Width, other.X + other.Width) - left, Math.Max(Y + Height, other.Y + other.Height) - top);
    }

    /// <summary>Grows the rectangle by the same amount on every side.</summary>
    /// <param name="amount">The amount added on each side.</param>
    /// <returns>The inflated rectangle.</returns>
    public FlowRect Inflate(double amount) => new(X - amount, Y - amount, Width + 2 * amount, Height + 2 * amount);
}
