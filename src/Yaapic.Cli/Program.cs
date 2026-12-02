using System.Collections;
using System.Runtime.InteropServices;
using Yaapic.Cli;

using var cts = new CancellationTokenSource();
using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, c =>
{
    c.Cancel = true;
    cts.Cancel();
});
Console.CancelKeyPress += (_, e) =>
{
    if (!cts.IsCancellationRequested)
    {
        e.Cancel = true;
        cts.Cancel();
    }
};

try
{
    var env = new Dictionary<string, string?>();
    foreach (DictionaryEntry e in Environment.GetEnvironmentVariables())
        env[(string)e.Key] = e.Value as string;
    return await CliProgram.RunAsync(args, Console.Out, Console.Error, env, cts.Token);
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("canceled");
    return (int)CliExitCode.Canceled;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"error: {ex.Message}");
    return (int)CliExitCode.Internal;
}
