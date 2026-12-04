using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace FlowSpike;

/// <summary>
/// Usage: <c>AvaloniaCanvas [--per-edge] [--no-grid] [--no-edges] [--no-zoom] [--interactive] [--out file] [--show zoom]</c>. Runs the scripted pan/zoom, wheel and drag, appends the
/// results to the output file, then exits (unless --interactive).
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args) =>
        AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
}

public sealed class App : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var argv = (desktop.Args ?? []).ToList();
            var vm = CanvasVm.Generate();
            var window = new MainWindow(vm) { Position = new PixelPoint(100, 100) };
            desktop.MainWindow = window;
            var showIndex = argv.IndexOf("--show");
            if (showIndex >= 0)
            {
                window.Opened += (_, _) => vm.SetViewport(double.Parse(argv[showIndex + 1], CultureInfo.InvariantCulture), 20, 20);
            }
            else
            {
                var outIndex = argv.IndexOf("--out");
                var output = outIndex >= 0 && outIndex + 1 < argv.Count ? argv[outIndex + 1] : "m9-avalonia-a.txt";
                window.Opened += (_, _) => Bench.Run(window, vm, output, () =>
                {
                    if (!argv.Contains("--interactive"))
                    {
                        desktop.Shutdown();
                    }
                });
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}

/// <summary>The scripted benchmark, as in the WinUI spike: 2 s warm-up, then <see cref="BenchScript"/> on a 16 ms timer.</summary>
internal static class Bench
{
    public static void Run(Window window, CanvasVm vm, string output, Action done)
    {
        var lines = new List<string>
        {
            $"Avalonia variant a, {(RuntimeFeature.IsDynamicCodeSupported ? "JIT" : "Native AOT")}, {DateTime.Now:yyyy-MM-dd HH:mm}",
        };
        var started = Process.GetCurrentProcess().StartTime;
        var firstFrame = true;
        var running = true;
        var stats = new FrameStats();
        var script = new BenchScript(vm);
        var phase = "pan-zoom";
        var clock = Stopwatch.StartNew();
        var warmup = Stopwatch.StartNew();
        var benchStarted = false;

        void OnFrame(TimeSpan _)
        {
            if (firstFrame)
            {
                firstFrame = false;
                lines.Add($"first frame {(DateTime.Now - started).TotalMilliseconds:F0} ms after process start");
                warmup.Restart();
            }

            stats.Frame();
            if (running)
            {
                window.RequestAnimationFrame(OnFrame);
            }
        }

        window.RequestAnimationFrame(OnFrame);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += (_, _) =>
        {
            if (firstFrame || warmup.Elapsed.TotalSeconds < 2)
            {
                return;
            }

            if (!benchStarted)
            {
                benchStarted = true;
                stats = new FrameStats();
                clock.Restart();
            }

            var tick = Stopwatch.StartNew();
            running = script.Step(clock.Elapsed.TotalSeconds, out var current);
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
                lines.Add("steps: pan-zoom ok, wheel ok, drag ok");
                File.AppendAllLines(output, lines);
                done();
            }
        };
        timer.Start();
    }
}
