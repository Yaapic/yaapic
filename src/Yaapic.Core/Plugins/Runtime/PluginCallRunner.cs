using Yaapic.Core.Http;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Permissions;
using Yaapic.Core.Secrets;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Runtime;

/// <summary>Runs one plugin function: builds the host and the call, runs it, redacts and forwards the console.</summary>
/// <param name="runtime">The plugin runtime.</param>
/// <param name="transport">The transport behind <c>http.send</c> (without client certificates).</param>
/// <param name="redactor">Scrubs secrets out of console lines and errors.</param>
/// <param name="time">The clock.</param>
/// <param name="console">The console sink: the entry and its origin, <c>plugin:&lt;id&gt;</c>.</param>
public sealed class PluginCallRunner(
    IPluginRuntime runtime,
    IHttpTransport transport,
    ISecretRedactor redactor,
    TimeProvider time,
    Action<ConsoleEntry, string> console)
{
    /// <summary>Calls a function of a plugin.</summary>
    /// <param name="plugin">The plugin.</param>
    /// <param name="kind">The kind of call.</param>
    /// <param name="function">The function name.</param>
    /// <param name="inputJson">The JSON argument, passed unchanged.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome, with redacted console entries and error.</returns>
    public async Task<PluginCallResult> RunAsync(PluginEntry plugin, PluginCallKind kind, string function, string inputJson, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        var origin = "plugin:" + plugin.Id;
        var spec = plugin.Manifest?.Runtime;
        var file = spec is null ? null : plugin.Package?.Find(spec.Entry);
        if (plugin.Manifest is null || spec is null || file is null)
        {
            return Report(plugin, origin, new PluginCallResult(PluginCallStatus.Failed, null, Strings.PluginRunNoEntry, [], TimeSpan.Zero));
        }

        var granted = plugin.Approval is { } a
            ? ParsePatterns(a.GrantedNetwork)
            : plugin.Manifest.Network;
        var limits = PluginLimits.For(kind);
        var host = new PluginHost(
            plugin.Id,
            kind,
            new PluginNetworkPolicy(granted),
            limits,
            transport,
            time,
            ct,
            message => console(new ConsoleEntry(time.GetUtcNow(), ConsoleLevel.Warn, ConsoleSource.System, message, origin), origin));
        var call = new PluginCall(
            plugin.Id,
            plugin.Manifest.Version.ToString(),
            spec.Language,
            spec.Entry,
            System.Text.Encoding.UTF8.GetString(file.Content.Span),
            function,
            inputJson,
            kind,
            limits,
            host);

        var result = await runtime.CallAsync(call, ct).ConfigureAwait(false);
        return Report(plugin, origin, result);
    }

    private static List<HostPattern> ParsePatterns(IReadOnlyList<string> texts)
    {
        var list = new List<HostPattern>();
        foreach (var text in texts)
        {
            if (HostPattern.TryParse(text, out var pattern, out _))
            {
                list.Add(pattern!);
            }
        }

        return list;
    }

    private PluginCallResult Report(PluginEntry plugin, string origin, PluginCallResult result)
    {
        var entries = result.Console
            .Select(e => e with { Message = redactor.Redact(e.Message) })
            .ToList();
        foreach (var entry in entries)
        {
            console(entry, origin);
        }

        var error = result.Error is null ? null : redactor.Redact(result.Error);
        if (result.Status is not (PluginCallStatus.Succeeded or PluginCallStatus.Canceled))
        {
            var text = error ?? result.Status switch
            {
                PluginCallStatus.TimedOut => Strings.PluginRunTimedOut,
                PluginCallStatus.MemoryLimit => Strings.PluginRunMemory,
                PluginCallStatus.Unavailable => Strings.PluginRunUnavailable,
                _ => "",
            };
            console(new ConsoleEntry(time.GetUtcNow(), ConsoleLevel.Warn, ConsoleSource.System, Strings.PluginRunFailed(plugin.Id, text), origin), origin);
        }

        return result with { Console = entries, Error = error };
    }
}
