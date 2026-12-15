using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using Yaapic.Core.Ai;

namespace Yaapic.Infrastructure.Ai;

/// <summary>
/// An <see cref="IAiProvider"/> over a local agent command line (<c>claude -p</c>, ...): the prompt goes to its standard input and its
/// standard output is the answer. No shell is involved and the environment is inherited, so the agent signs in as it does on the machine
/// (ADR 0038).
/// </summary>
/// <param name="command">The command line: the program, then its arguments; double quotes group words.</param>
public sealed class CliAgentProvider(string command) : IAiProvider
{
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public AiProviderKind Kind => AiProviderKind.CliAgent;

    /// <summary>Splits a command line into words; double quotes group words and are dropped.</summary>
    /// <param name="line">The command line.</param>
    /// <returns>The program followed by its arguments.</returns>
    public static IReadOnlyList<string> Split(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        List<string> words = [];
        var word = new StringBuilder();
        var quoted = false;
        var started = false;
        foreach (var c in line)
        {
            if (c == '"')
            {
                quoted = !quoted;
                started = true;
            }
            else if (char.IsWhiteSpace(c) && !quoted)
            {
                if (started)
                {
                    words.Add(word.ToString());
                    word.Clear();
                    started = false;
                }
            }
            else
            {
                word.Append(c);
                started = true;
            }
        }

        if (started)
        {
            words.Add(word.ToString());
        }

        return words;
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<AiStreamEvent> StreamAsync(AiChatRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var process = Start();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TotalTimeout);
        try
        {
            var errors = process.StandardError.ReadToEndAsync(limit.Token);
            await WritePromptAsync(process, request, limit.Token).ConfigureAwait(false);
            var buffer = new char[4096];
            while (true)
            {
                var read = await ReadAsync(process, buffer, limit, ct).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                yield return new AiTextDelta(new string(buffer, 0, read));
            }

            await ExitedAsync(process, limit, ct).ConfigureAwait(false);
            if (process.ExitCode != 0)
            {
                var message = (await errors.ConfigureAwait(false)).Trim();
                throw new AiProviderException(
                    AiErrorKind.InvalidResponse,
                    $"The agent exited with code {process.ExitCode}{(message.Length == 0 ? "." : ": " + (message.Length > 500 ? message[..500] : message))}");
            }

            yield return new AiCompleted(AiStopReason.EndTurn);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([]);

    private static async Task WritePromptAsync(Process process, AiChatRequest request, CancellationToken ct)
    {
        var prompt = string.Join("\n\n", request.Messages.Select(m => m.Text).Prepend(request.System));
        try
        {
            await process.StandardInput.WriteAsync(prompt.AsMemory(), ct).ConfigureAwait(false);
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // The agent closed its input early: its exit code and output say why.
        }
    }

    private static async Task<int> ReadAsync(Process process, char[] buffer, CancellationTokenSource limit, CancellationToken ct)
    {
        try
        {
            return await process.StandardOutput.ReadAsync(buffer.AsMemory(), limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw TimedOut();
        }
    }

    private static async Task ExitedAsync(Process process, CancellationTokenSource limit, CancellationToken ct)
    {
        try
        {
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw TimedOut();
        }
    }

    private static AiProviderException TimedOut() => new(AiErrorKind.Timeout, "The agent did not finish in 10 minutes.");

    private Process Start()
    {
        var words = Split(command);
        if (words.Count == 0)
        {
            throw new AiProviderException(AiErrorKind.BadRequest, "The agent command is empty.");
        }

        var info = new ProcessStartInfo(words[0])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in words.Skip(1))
        {
            info.ArgumentList.Add(arg);
        }

        try
        {
            return Process.Start(info) ?? throw new AiProviderException(AiErrorKind.Network, $"Cannot start the agent '{words[0]}'.");
        }
        catch (Win32Exception ex)
        {
            throw new AiProviderException(AiErrorKind.Network, $"Cannot start the agent '{words[0]}': {ex.Message}");
        }
    }
}
