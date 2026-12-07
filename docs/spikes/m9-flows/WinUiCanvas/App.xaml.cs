using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace FlowSpike;

/// <summary>
/// Usage: <c>WinUiCanvas [a|b] [--comp|--hybrid] [--no-grid] [--no-zoom] [--interactive] [--out file] [--show zoom]</c>. Variant a =
/// ItemsControl on a Canvas, b = ItemsRepeater with an X/Y layout. Runs the scripted pan/zoom, wheel and drag, appends the results to the output file, then exits (unless --interactive).
/// </summary>
public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) => File.AppendAllText("m9-winui-crash.txt", e.Exception + Environment.NewLine);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var argv = Environment.GetCommandLineArgs().Skip(1).ToList();
        var variant = argv.Contains("b") ? 'b' : 'a';
        var interactive = argv.Contains("--interactive");
        var outIndex = argv.IndexOf("--out");
        var output = outIndex >= 0 && outIndex + 1 < argv.Count ? argv[outIndex + 1] : $"m9-winui-{variant}.txt";

        var vm = CanvasVm.Generate();
        var view = new CanvasView(vm, variant);
        _window = new Window { Title = $"WinUiCanvas ({variant})", Content = view };
        _window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(100, 100, 1600, 1000));
        _window.Activate();

        var showIndex = argv.IndexOf("--show");
        if (showIndex >= 0)
        {
            // --show <zoom>: no benchmark, a still view for screenshots.
            var zoom = double.Parse(argv[showIndex + 1], System.Globalization.CultureInfo.InvariantCulture);
            view.Loaded += (_, _) =>
            {
                vm.SetViewport(0.5, 300, 200);
                var later = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                later.Tick += (_, _) =>
                {
                    later.Stop();
                    vm.SetViewport(zoom, 20, 20);
                };
                later.Start();
            };
            return;
        }

        var lines = new List<string>
        {
            $"WinUI variant {variant}, {(RuntimeFeature.IsDynamicCodeSupported ? "JIT" : "Native AOT")}, {DateTime.Now:yyyy-MM-dd HH:mm}",
        };
        var started = Process.GetCurrentProcess().StartTime;
        var firstFrame = true;
        var stats = new FrameStats();
        var script = new BenchScript(vm);
        var phase = "pan-zoom";
        var clock = Stopwatch.StartNew();
        var warmup = Stopwatch.StartNew();
        var started2 = false;
        EventHandler<object> onFrame = (_, _) =>
        {
            if (firstFrame)
            {
                firstFrame = false;
                lines.Add($"first frame {(DateTime.Now - started).TotalMilliseconds:F0} ms after process start");
                warmup.Restart();
            }

            stats.Frame();
        };
        CompositionTarget.Rendering += onFrame;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += (_, _) =>
        {
            // 2 s warm-up after the first frame: the first layout of 300 nodes is start-up cost, not frame time.
            if (firstFrame || warmup.Elapsed.TotalSeconds < 2)
            {
                return;
            }

            if (!started2)
            {
                started2 = true;
                stats = new FrameStats();
                clock.Restart();
            }

            var tick = Stopwatch.StartNew();
            var running = script.Step(clock.Elapsed.TotalSeconds, out var current);
            stats.Update(tick.Elapsed.TotalMilliseconds);
            if (current != phase)
            {
                lines.Add(stats.Report(phase));
                stats = new FrameStats();
                phase = current;
            }

            if (!running)
            {
                timer.Stop();
                CompositionTarget.Rendering -= onFrame;
                lines.Add("steps: pan-zoom ok, wheel ok, drag ok");
                File.AppendAllLines(output, lines);
                if (!interactive)
                {
                    Exit();
                }
            }
        };
        timer.Start();
    }
}
