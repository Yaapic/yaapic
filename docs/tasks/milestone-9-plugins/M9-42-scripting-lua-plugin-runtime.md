# M9-42: Scripting: Lua plugin runtime

Status: done
Platform: any
Depends on: M9-41

## Goal

The Lua half of `PluginRuntime`, with the same prelude names and behaviour as the JavaScript runtime (ADR 0033, "Plugin script API").

## Design decisions

- Read first: M9-41 (behaviour to mirror), `docs/spikes/m9-plugins.md`, `src/Yaapic.Scripting/Lua/LuaEngine.cs`, `LuaState.cs`,
  `LuaPrelude.cs`, `LuaPmJsonPrelude.cs` (JSON codec and `yaapic.null`, reused as is), ADR 0009 "Lua shim" notes (no `longjmp` across
  managed frames: host errors are returned, never raised from C#).
- `src/Yaapic.Scripting/Plugins/LuaPluginPrelude.cs` (`const string`): `console`, `yaapic.plugin`, `yaapic.crypto`, `yaapic.base64`,
  `yaapic.uuid`, `yaapic.time.now`, `yaapic.http.send` (returns a table `{ status, headers = { get = fn, all = fn }, body, truncated }`),
  `yaapic.json`, `yaapic.null`, and `__pluginInvoke(name, inputJson)`: `_G[name]` must be a function ("The plugin has no function
  {0}."), called with `yaapic.json.decode(inputJson)`, result encoded with `yaapic.json.encode` (`nil` -> `null`) and returned through the `plugin.return` host op (`LuaState.Run`
  returns no value, spike M9-32). Calls use dots, as in ADR 0009.
- `src/Yaapic.Scripting/Plugins/LuaPluginRuntime.cs` (`internal`): the same thread, limits, cancel and status mapping as the request
  engine; the restricted libraries of ADR 0009; `PluginRuntime` routes `Lua` to it.

## Out of scope

Adapters, composition.

## Acceptance criteria

- [x] The M9-41 test list, in Lua (no `async` case; a table result encodes as a JSON object or array as the existing codec does).
- [x] A parity test runs the same small plugin (code generator returning `METHOD URL`) in both languages and compares results.
- [x] `io`, `os`, `require`, `load` of binary chunks are unavailable; the request-script Lua tests stay green unchanged.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(scripting): add the Lua plugin runtime`
