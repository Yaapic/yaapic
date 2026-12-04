using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace FlowSpike;

/// <summary>Base for the hand-written view models: raises <see cref="PropertyChanged"/>.</summary>
public abstract class Observable : INotifyPropertyChanged
{
    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Sets a field and raises the event when the value changes.</summary>
    protected void Set(ref double field, double value, [CallerMemberName] string name = "")
    {
        if (field != value)
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}

/// <summary>One node: top-left corner in canvas units, 200 × 64, an input port and two output ports.</summary>
public sealed partial class NodeVm(int index, double x, double y) : Observable
{
    public const double Width = 200;
    public const double Height = 64;

    private double _x = x;
    private double _y = y;

    public int Index { get; } = index;
    public string Title { get; } = "Node " + index.ToString(CultureInfo.InvariantCulture);
    public string Summary { get; } = index % 3 == 0 ? "GET /users/{{id}}" : index % 3 == 1 ? "status lessThan 400" : "500 ms";
    public double X { get => _x; set => Set(ref _x, value); }
    public double Y { get => _y; set => Set(ref _y, value); }

    /// <summary>Port dot centres relative to the node: input, output 0, output 1.</summary>
    public static readonly (double X, double Y)[] Ports = [(0, 20), (Width, 36), (Width, 52)];
}

/// <summary>One edge from an output port of <see cref="From"/> to the input of <see cref="To"/>.</summary>
public sealed record EdgeVm(NodeVm From, int Port, NodeVm To)
{
    /// <summary>Cubic Bézier points in canvas units (ADR 0031 "Canvas geometry").</summary>
    public (double X0, double Y0, double X1, double Y1, double X2, double Y2, double X3, double Y3) Curve()
    {
        var p0x = From.X + NodeVm.Ports[Port + 1].X;
        var p0y = From.Y + NodeVm.Ports[Port + 1].Y;
        var p3x = To.X + NodeVm.Ports[0].X;
        var p3y = To.Y + NodeVm.Ports[0].Y;
        var d = Math.Max(40, Math.Abs(p3x - p0x) / 2);
        return (p0x, p0y, p0x + d, p0y, p3x - d, p3y, p3x, p3y);
    }
}

/// <summary>The canvas: nodes, edges and the viewport (<c>screen = canvas × zoom + offset</c>).</summary>
public sealed partial class CanvasVm : Observable
{
    public const double Grid = 20;
    private double _zoom = 1;
    private double _offsetX;
    private double _offsetY;

    public List<NodeVm> Nodes { get; } = [];
    public List<EdgeVm> Edges { get; } = [];
    public double Zoom { get => _zoom; private set => Set(ref _zoom, value); }
    public double OffsetX { get => _offsetX; private set => Set(ref _offsetX, value); }
    public double OffsetY { get => _offsetY; private set => Set(ref _offsetY, value); }

    /// <summary>Raised once after a viewport change (zoom and offset set together).</summary>
    public event Action? ViewportChanged;

    /// <summary>300 nodes and 400 edges from a fixed seed; node 0 has 20 attached edges.</summary>
    public static CanvasVm Generate(int seed = 42)
    {
        var random = new Random(seed);
        var vm = new CanvasVm();
        for (var i = 0; i < 300; i++)
        {
            var x = i % 20 * 280 + random.Next(0, 4) * Grid;
            var y = i / 20 * 120 + random.Next(0, 2) * Grid;
            vm.Nodes.Add(new NodeVm(i, x, y));
        }

        for (var i = 0; i < 20; i++)
        {
            var other = vm.Nodes[1 + random.Next(299)];
            vm.Edges.Add(i % 2 == 0 ? new EdgeVm(vm.Nodes[0], i % 4 / 2, other) : new EdgeVm(other, 0, vm.Nodes[0]));
        }

        while (vm.Edges.Count < 400)
        {
            var from = vm.Nodes[1 + random.Next(299)];
            var to = vm.Nodes[1 + random.Next(299)];
            if (from != to)
            {
                vm.Edges.Add(new EdgeVm(from, random.Next(2), to));
            }
        }

        return vm;
    }

    /// <summary>Sets zoom (clamped to 0.25..2) and offset.</summary>
    public void SetViewport(double zoom, double offsetX, double offsetY)
    {
        Zoom = Math.Clamp(zoom, 0.25, 2);
        OffsetX = offsetX;
        OffsetY = offsetY;
        ViewportChanged?.Invoke();
    }

    /// <summary>Pans by a screen delta.</summary>
    public void Pan(double dx, double dy) => SetViewport(Zoom, OffsetX + dx, OffsetY + dy);

    /// <summary>Wheel zoom about a screen point: factor 1.1 per notch of 120.</summary>
    public void ZoomAt(double screenX, double screenY, double delta)
    {
        var zoom = Math.Clamp(Zoom * Math.Pow(1.1, delta / 120), 0.25, 2);
        var ratio = zoom / Zoom;
        SetViewport(zoom, screenX - (screenX - OffsetX) * ratio, screenY - (screenY - OffsetY) * ratio);
    }

    /// <summary>Moves a node by a screen delta.</summary>
    public void DragNode(NodeVm node, double dx, double dy)
    {
        node.X += dx / Zoom;
        node.Y += dy / Zoom;
    }

    /// <summary>The edges attached to a node.</summary>
    public IEnumerable<EdgeVm> EdgesOf(NodeVm node) => Edges.Where(e => e.From == node || e.To == node);
}

/// <summary>Records frame intervals and per-tick update costs, and formats a result line.</summary>
public sealed class FrameStats
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<double> _frames = [];
    private readonly List<double> _updates = [];
    private double _last = -1;

    public void Frame()
    {
        var now = _clock.Elapsed.TotalMilliseconds;
        if (_last >= 0)
        {
            _frames.Add(now - _last);
        }

        _last = now;
    }

    public void Update(double ms) => _updates.Add(ms);

    public string Report(string phase)
    {
        var line = string.Create(CultureInfo.InvariantCulture,
            $"{phase}: frames={_frames.Count} fps={_frames.Count * 1000 / Math.Max(1, _frames.Sum()):F0} median={P(_frames, 0.5):F1}ms p95={P(_frames, 0.95):F1}ms max={P(_frames, 1):F1}ms "
            + $"over33={_frames.Count(f => f > 33.4)} update median={P(_updates, 0.5):F2}ms p95={P(_updates, 0.95):F2}ms");
        return line;
    }

    private static double P(List<double> values, double q)
    {
        if (values.Count == 0)
        {
            return double.NaN;
        }

        var sorted = values.Order().ToList();
        return sorted[(int)Math.Min(sorted.Count - 1, Math.Floor(q * sorted.Count))];
    }
}

/// <summary>The scripted benchmark, driven by a 16 ms timer: 5 s of pan and zoom, 5 s of wheel bursts, 5 s dragging node 0 (20 edges).</summary>
public sealed class BenchScript(CanvasVm vm)
{
    public const double PhaseSeconds = 5;
    private readonly double _startX = vm.Nodes[0].X;
    private readonly double _startY = vm.Nodes[0].Y;
    private int _lastNotch = -1;

    /// <summary>Applies the state at time <paramref name="t"/>; returns false once both phases are over.</summary>
    public bool Step(double t, out string phase)
    {
        if (t < PhaseSeconds)
        {
            phase = "pan-zoom";
            var zoom = Environment.GetCommandLineArgs().Contains("--no-zoom") ? 1 : 1.125 + 0.875 * Math.Sin(t * Math.PI); // 0.25..2, one cycle every 2 s
            vm.SetViewport(zoom, -400 * t + 100 * Math.Cos(t * 3), -150 * t + 100 * Math.Sin(t * 3));
            return true;
        }

        if (t < 2 * PhaseSeconds)
        {
            // Wheel bursts: 10 notches 50 ms apart (in, then out on the next burst), then 0.5 s without input.
            phase = "wheel";
            var u = t - PhaseSeconds;
            var burst = (int)u;
            var notch = (int)((u - burst) * 20);
            if (notch < 10 && notch != _lastNotch)
            {
                vm.ZoomAt(800, 500, burst % 2 == 0 ? 120 : -120);
            }

            _lastNotch = notch;
            return true;
        }

        if (t < 3 * PhaseSeconds)
        {
            phase = "drag";
            if (vm.Zoom != 1 || vm.OffsetX != 200)
            {
                vm.SetViewport(1, 200, 200);
            }

            var a = (t - 2 * PhaseSeconds) * 2;
            var node = vm.Nodes[0];
            vm.DragNode(node, _startX + 300 * Math.Sin(a) - node.X, _startY + 200 * (1 - Math.Cos(a)) - node.Y);
            return true;
        }

        phase = "done";
        return false;
    }
}
