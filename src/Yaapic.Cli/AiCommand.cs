using System.Text;
using Yaapic.Core.Ai;
using Yaapic.Core.Secrets;
using Yaapic.Core.Variables;
using Yaapic.Domain.Scripting;
using Yaapic.Infrastructure.Ai;

namespace Yaapic.Cli;

/// <summary>The <c>ai</c> command: asks a model to explain a run report, without vault, preview or user interface (ADR 0038).</summary>
internal static class AiCommand
{
    private const int MaxReportBytes = 64 * 1024;

    /// <summary>The environment variable that holds the API key of a remote provider.</summary>
    public const string KeyVariable = "YAAPIC_AI_KEY";

    /// <summary>Explains a report.</summary>
    /// <param name="args">The parsed arguments.</param>
    /// <param name="stdout">Standard output, where the answer goes unless <c>--output</c> is given.</param>
    /// <param name="stderr">Standard error, where what was sent is announced.</param>
    /// <param name="environment">The process environment variables.</param>
    /// <param name="currentDirectory">Directory that relative paths resolve against.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="provider">The provider to use, for tests; <see langword="null"/> builds the one the arguments name.</param>
    /// <returns>The process exit code: 0 answered, 3 input error, 4 provider failure, 130 canceled.</returns>
    public static async Task<int> ExecuteAsync(
        AiArguments args, TextWriter stdout, TextWriter stderr, IReadOnlyDictionary<string, string?> environment, string currentDirectory, CancellationToken ct, IAiProvider? provider = null)
    {
        var reportPath = Path.GetFullPath(args.Report, currentDirectory);
        if (!File.Exists(reportPath))
        {
            return Fail(stderr, $"report '{reportPath}' does not exist");
        }

        environment.TryGetValue(KeyVariable, out var key);
        string target;
        using var factory = provider is null ? new HttpAiProviderFactory() : null;
        if (provider is null)
        {
            if (args.Agent is { } agent)
            {
                provider = new CliAgentProvider(agent);
                target = $"agent '{CliAgentProvider.Split(agent).FirstOrDefault()}'";
            }
            else
            {
                var settings = new AiSettings { Provider = args.Provider!.Value, BaseUrl = args.BaseUrl, Model = args.Model! };
                if (AiSettingsValidator.Validate(settings) is { Count: > 0 } errors)
                {
                    return Fail(stderr, string.Join(' ', errors));
                }

                if (string.IsNullOrWhiteSpace(key) && !settings.IsLoopback)
                {
                    return Fail(stderr, $"a remote provider needs its API key in {KeyVariable}");
                }

                var url = new Uri(settings.EffectiveBaseUrl);
                provider = factory!.Create(settings.Provider, url, string.IsNullOrWhiteSpace(key) ? null : key);
                target = url.Host;
            }
        }
        else
        {
            target = "test provider";
        }

        // The vault redactor of the app, for the CLI: the YAAPIC_VAR_ values and the API key.
        var secrets = VariableOverrides.FromEnvironment(environment).Select(o => o.Value).Append(key ?? "");
        var redactions = 0;
        var report = new AiRedactor(new FixedSecretRedactor(secrets)).RedactText(await ReadReportAsync(reportPath, ct), ref redactions);
        var model = args.Model ?? "";
        var request = new AiChatRequest(
            model,
            AiPromptBuilder.System(AiTask.ExplainResponse, ScriptLanguage.JavaScript, "English"),
            [new AiMessage(AiRole.User, AiPromptBuilder.TaskText(AiTask.ExplainResponse, "This is the report of a CI run of API requests. Explain what failed and why:\n\n" + report))],
            new AiSettings().MaxOutputTokens);
        // The preview of the app is replaced by this line in the CI log: what is sent is the report only, redacted.
        stderr.WriteLine($"Sending the report ({Encoding.UTF8.GetByteCount(report)} bytes, {redactions} redactions) to {target}.");
        var answer = new StringBuilder();
        try
        {
            await foreach (var e in provider.StreamAsync(request, ct))
            {
                if (e is AiTextDelta d)
                {
                    answer.Append(d.Text);
                }
            }
        }
        catch (AiProviderException ex)
        {
            stderr.WriteLine($"error: the AI call failed ({ex.Message})");
            return (int)CliExitCode.Internal;
        }
        catch (OperationCanceledException)
        {
            stderr.WriteLine("canceled");
            return (int)CliExitCode.Canceled;
        }

        if (args.Output is not { } output)
        {
            stdout.WriteLine(answer.ToString());
            return (int)CliExitCode.Success;
        }

        var path = Path.GetFullPath(output, currentDirectory);
        try
        {
            if (Path.GetDirectoryName(path) is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
            }

            await File.WriteAllTextAsync(path, answer.ToString(), new UTF8Encoding(false), CancellationToken.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail(stderr, $"cannot write '{path}': {ex.Message}");
        }

        stdout.WriteLine($"Answer: {path}");
        return (int)CliExitCode.Success;
    }

    // Reports can be huge: the model gets the start only, which is where the failures are listed first.
    private static async Task<string> ReadReportAsync(string path, CancellationToken ct)
    {
        var bytes = await File.ReadAllBytesAsync(path, ct);
        if (bytes.Length <= MaxReportBytes)
        {
            return Encoding.UTF8.GetString(bytes);
        }

        // A cut inside a character becomes U+FFFD at the end, which is harmless.
        return Encoding.UTF8.GetString(bytes, 0, MaxReportBytes) + $"\n[truncated, {bytes.Length} bytes total]";
    }

    private static int Fail(TextWriter stderr, string message)
    {
        stderr.WriteLine($"error: {message}");
        return (int)CliExitCode.Input;
    }
}
