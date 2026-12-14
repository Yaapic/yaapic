# M9-41: Scripting: JavaScript plugin runtime

Status: done
Platform: any
Depends on: M9-32, M9-39

## Goal

Run a JavaScript plugin function on QuickJS-NG with the plugin prelude, the limits and the host ops (ADR 0033, "Plugin script API";
ADR 0034, "Sandbox", "Limits").

## Design decisions

- Read first: ADRs 0033 and 0034, `docs/spikes/m9-plugins.md` (decisions 1 to 3: fresh runtime, how the result returns, the shared
  internal helper), M9-39, `src/Yaapic.Scripting/QuickJs/QuickJsEngine.cs`, `QuickJsPrelude.cs`, `HostBridge.cs`, `HostOps.cs`,
  `HostDtos.cs`, `RunCollector.cs`.
- If the spike chose the shared helper, first extract it (`internal`) from `QuickJsEngine` with no behaviour change: the request
  engine's tests must stay green unchanged.
- `src/Yaapic.Scripting/Plugins/PluginHostOps.cs`: op names `plugin.info`, `console`, `crypto.hash`, `crypto.hmac`, `base64.encode`,
  `base64.decode`, `uuid`, `time.now`, `http.send` (and `plugin.return` if the spike chose it). A separate `PluginHostBridge` maps them
  to `IPluginHost`; request-script ops are unknown here ("Unknown host operation {0}.").
- `src/Yaapic.Scripting/Plugins/JsPluginPrelude.cs` (`const string`): defines `console`, `yaapic.plugin` (frozen
  `{ id, version, apiVersion: 1 }`), `yaapic.crypto` (`sha256`, `sha512`, `hmac`, `hmacBase64`), `yaapic.base64` (`encode`, `decode`),
  `yaapic.uuid`, `yaapic.time.now`, `yaapic.http.send` (returns `{ status, headers: { get(name), all() }, body, truncated }`), and
  `__pluginInvoke(name, inputJson)`: looks up `globalThis[name]`, throws "The plugin has no function {0}." when it is not a function,
  calls it with `JSON.parse(inputJson)`, awaits a thenable, returns `JSON.stringify(result === undefined ? null : result)`.
  `yaapic` is frozen; no `require` stub, no request-script names.
- `src/Yaapic.Scripting/Plugins/QuickJsPluginRuntime.cs` (the JavaScript half of `PluginRuntime`, `internal`): dedicated thread as the
  engine; fresh runtime with `call.Limits.MemoryLimitBytes`, deadline `call.Limits.Timeout`, cancellation; evaluates the prelude, the
  entry source (file name = `call.EntryName` in stack traces), then `__pluginInvoke`; drains jobs; maps interrupt/memory/errors to
  `PluginCallStatus` like the request engine; enforces `MaxResultBytes` and the console caps.
- `src/Yaapic.Scripting/Plugins/PluginRuntime.cs` (public, `IPluginRuntime`): routes by `call.Language`; Lua returns `Unavailable`
  "Lua plugins are not supported yet." until M9-42; `IsAvailable` reuses the engine probes.

## Out of scope

Lua (M9-42), adapters, composition.

## Acceptance criteria

- [x] Tests in `Yaapic.Scripting.Tests/Plugins/` with a fake `IPluginHost`: a function returning a string, an object, `undefined`
  (-> `null`); `async` function; missing function; a thrown error with line number in the entry file; timeout on `while(true){}`;
  memory limit; cancel; result over the limit; console capture and caps; every host op reaches the host and a `PluginHostException`
  becomes a catchable JavaScript error with its message; `yaapic.request`, `require`, `std` and `os` are undefined; two calls share
  no global state.
- [x] The request-script engine tests and conformance suite stay green unchanged.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(scripting): add the JavaScript plugin runtime`
