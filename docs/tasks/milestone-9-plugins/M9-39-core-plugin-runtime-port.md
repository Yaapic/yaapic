# M9-39: Core: plugin runtime port, host contract and limits

Status: done
Platform: any
Depends on: M9-32

## Goal

The Core port through which a plugin function is called, what the runtime asks of the application during a call, and the per-kind
limits (ADR 0033, "Plugin script API"; ADR 0034, "Limits"). Engines implement it in M9-41 and M9-42.

## Design decisions

- Read first: ADRs 0033, 0034, `docs/spikes/m9-plugins.md` (M9-32 decisions), `src/Yaapic.Core/Scripting/IScriptEngine.cs`,
  `IScriptHost.cs`, `ScriptLimits`, `src/Yaapic.Domain/Scripting/` (`ConsoleEntry`, `ScriptLanguage`).
- `src/Yaapic.Core/Plugins/Runtime/`:
  - `PluginCallKind` enum: `CodeGenerator`, `Sniff`, `Import`, `Export`, `Auth`.
  - `PluginLimits(TimeSpan Timeout, long MemoryLimitBytes, int MaxHttpCalls, int MaxResultBytes, int MaxConsoleEntries = 200,
    int MaxConsoleEntryLength = 8192)` with `static PluginLimits For(PluginCallKind kind)` giving the ADR 0034 table;
    `const int MaxInputBytes = 20 * 1024 * 1024`; `const int MaxHttpBodyBytes = 5 * 1024 * 1024`.
  - `PluginCall(string PluginId, string PluginVersion, ScriptLanguage Language, string EntryName, string Source, string Function,
    string InputJson, PluginCallKind Kind, PluginLimits Limits, IPluginHost Host)` (sealed record).
  - `PluginCallStatus` enum: `Succeeded`, `Failed`, `TimedOut`, `MemoryLimit`, `Canceled`, `Unavailable`.
  - `PluginCallResult(PluginCallStatus Status, string? ResultJson, string? Error, IReadOnlyList<ConsoleEntry> Console,
    TimeSpan Duration)`; `bool IsSuccess`; a result over `MaxResultBytes` is `Failed` with "The plugin returned more than {0}."
    (enforced by the runtime).
  - `IPluginRuntime`: `bool IsAvailable(ScriptLanguage language, out string? reason)`;
    `Task<PluginCallResult> CallAsync(PluginCall call, CancellationToken ct)`. Contract (XML doc): never throws for plugin problems,
    only `ArgumentNullException`; input over `MaxInputBytes` -> `Failed` "The input is larger than 20 MiB." without running.
  - `IPluginHost` (called on the engine thread, may block): `PluginHttpResponse Send(PluginHttpRequest request)`;
    `string Hash(string algorithm, string text)`; `string Hmac(string algorithm, string key, string data, bool base64)`;
    `string Base64Encode(string text)`; `string Base64Decode(string text)`; `string NewUuid()`; `long NowMilliseconds()`.
    Each throws `PluginHostException(string message)` for a refusal or bad argument; runtimes turn it into a script exception with
    the message.
  - `PluginHttpRequest(string Method, string Url, IReadOnlyList<KeyValueEntry> Headers, string? Body)`;
    `PluginHttpResponse(int Status, IReadOnlyList<KeyValueEntry> Headers, string Body, bool Truncated)`.
  - JSON source-generated context `PluginJsonContext` for the request/response and the result envelope shapes used by M9-41/M9-42 (if
    the spike chose the `plugin.return` op, its payload shape too: it did, for Lua only, as `PluginReturnJson`).
- `FakePluginRuntime` in `tests/Yaapic.TestDoubles/`: returns scripted results per function name and records calls.

## Out of scope

The host implementation (M9-40), the engines (M9-41, M9-42).

## Acceptance criteria

- [x] Tests: `PluginLimits.For` matches the ADR 0034 table for each kind; record equality; the fake records calls.
- [x] Architecture tests green (Core references neither Scripting nor Infrastructure), 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the plugin runtime port`
