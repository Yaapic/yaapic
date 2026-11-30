using System.Collections;
using Yaapic.Cli;

try
{
    var env = new Dictionary<string, string?>();
    foreach (DictionaryEntry e in Environment.GetEnvironmentVariables())
        env[(string)e.Key] = e.Value as string;
    return await CliProgram.RunAsync(args, Console.Out, Console.Error, env, CancellationToken.None);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"error: {ex.Message}");
    return (int)CliExitCode.Internal;
}
