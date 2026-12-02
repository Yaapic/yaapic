using Yaapic.Core.Runner;
using Yaapic.Domain.Http;

namespace Yaapic.Cli;

/// <summary>Prints one line per request as the run goes; writes synchronously so lines keep their order.</summary>
/// <param name="stdout">Standard output.</param>
internal sealed class ConsoleRunProgress(TextWriter stdout) : IProgress<RunProgress>
{
    private int _iteration = -1;

    /// <summary>Prints the progress lines of one notification.</summary>
    /// <param name="value">The notification.</param>
    public void Report(RunProgress value)
    {
        if (value.Iteration != _iteration)
        {
            _iteration = value.Iteration;
            if (value.IterationCount > 1)
            {
                stdout.WriteLine($"Iteration {value.Iteration + 1}/{value.IterationCount}");
            }
        }

        if (value.Last is not { } r)
        {
            return;
        }

        var label = r.Outcome switch
        {
            RunRequestOutcome.Passed => "PASS",
            RunRequestOutcome.Failed => "FAIL",
            RunRequestOutcome.Error => "ERROR",
            _ => "SKIP",
        };
        var line = $"  {label,-5} {r.Method.ToText()} {r.Path}/{r.Name}";
        if (r.StatusCode is { } code)
        {
            line += $" -> {code}";
        }

        if (r.Outcome != RunRequestOutcome.Skipped)
        {
            line += $" ({(long)r.Duration.TotalMilliseconds} ms)";
        }

        if (r.Error is { Length: > 0 } error)
        {
            line += $": {error}";
        }

        stdout.WriteLine(line);
        foreach (var t in r.Tests.Where(t => !t.Passed))
        {
            stdout.WriteLine($"        x {t.Name}{(string.IsNullOrEmpty(t.Message) ? "" : ": " + t.Message)}");
        }
    }
}
