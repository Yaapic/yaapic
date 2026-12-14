# Spike M9-32: plugin function calls on QuickJS-NG and Lua under Native AOT

Program: [`docs/spikes/m9-plugins/`](m9-plugins/) (throwaway, not in `Yaapic.sln`, own empty `Directory.Build.props` and
`Directory.Packages.props`, `PublishAot=true`). Assembly name `NativeSmoke` so that it can use the `internal` runtime types of
`Yaapic.Scripting` (`QuickJsRuntime`, `QuickJsContext`, `LuaState`, the Lua prelude chunks). Production code is referenced, never
changed.

```
dotnet publish docs/spikes/m9-plugins/PluginCalls.csproj -c Release -r win-x64
docs/spikes/m9-plugins/bin/Release/net11.0/win-x64/publish/NativeSmoke.exe [--quick]
```

## What one call does

Each call runs on a new dedicated thread (2 MiB stack, as the request engines do) and:

1. creates a fresh runtime or state with the memory limit (64 MiB), the deadline (2 s unless stated) and the script stack limit;
2. evaluates the prelude. JavaScript: a 20-line prelude (`yaapic.crypto.sha256` and `yaapic.http.send` through `__host`,
   `console.*`, a `__call(name, req)` helper). Lua: the shipped `LuaPrelude.Core` and `LuaPmJsonPrelude` (console, `yaapic.json`
   encode and decode) plus the same small plugin prelude;
3. evaluates the entry script (`generate`, `blocking`, `asyncGenerate`, `spin`, `alloc`, plus generated filler functions to reach
   2 KiB or 200 KiB);
4. calls `generate(req)` with `{"method":"POST","url":"https://api.example.com/items?id=42"}` and reads the JSON result
   (`"POST https://api.example.com/items?id=42 <8 hex of sha256(url)>"`).

`__host` is a host function of the spike: `sha256`, `sleep` (blocks 50 ms), `plugin.return`, anything else is ignored.

## Machine

13th Gen Intel Core i7-13700H, 63.8 GiB RAM, Windows 11 10.0.26300, .NET SDK 11.0.100, QuickJS-NG and Lua 5.4 as pinned in
`native/versions.json`, Native AOT build (`win-x64`).

## Results

AOT publish: 0 warnings, in particular 0 IL2xxx and 0 IL3xxx.

| Check | QuickJS-NG | Lua 5.4 |
|---|---|---|
| 1. First call in the process (2 KiB entry, includes library load) | 6.2 ms | 3.5 ms |
| 2. 1 000 calls, 2 KiB entry: median / p95 | 0.45 / 0.51 ms | 0.51 / 0.61 ms |
| 2. 1 000 calls, 200 KiB entry: median / p95 | 6.8 / 7.5 ms | 4.6 / 5.1 ms |
| 3. Host op blocking 50 ms inside the call | completes, 54.0 ms | completes, 64.3 ms (timer granularity of `Thread.Sleep`) |
| 4. `async function` after `await Promise.resolve()` | settled by draining jobs, 4.5 ms | not applicable |
| 5a. Missing function name | `Exception`: `The plugin does not define the function "nope"` | `Runtime`: same message |
| 5b. Infinite loop, 1 s deadline | stopped after 1 000 ms, `Interrupted` | stopped after 1 002 ms, `Timeout` |
| 5c. 200 MiB allocation, 64 MiB limit | `OutOfMemory`, 92 ms | `OutOfMemory`, 1 ms |
| After the failures: a normal call | succeeds | succeeds |

Nothing crashed in any check; the process stayed healthy after the timeout and the out-of-memory failures (the next call, with a
new runtime, succeeded).

Notes for the implementing cards:

- JavaScript async: the call is `Promise.resolve(__call(name, req)).then(v => { __r = JSON.stringify(v); })`, then
  `QuickJsRuntime.RunPendingJobs()`, then a read of `__r`. A value still `undefined` after the queue is empty means the promise
  never settles (no timers exist), a failed call as in `QuickJsEngine`.
- The 200 KiB cost is parsing and compiling the entry script, so it scales with the plugin size; a typical bundled plugin stays
  well below the 30 ms threshold of decision (1) (4 times below).
- Lua timeout messages carry a chunk prefix (`call:1: script timed out`): classify by `LuaErrorKind`, not by text.

## Decisions

1. **A fresh runtime per call: yes.** The median call with the 200 KiB entry script is 6.8 ms (JavaScript) and 4.6 ms (Lua), far
   under the 30 ms limit. The per-plugin pool fallback is not needed; ADR 0034 "Sandbox" and M9-41/M9-42 stand as written.
2. **How the result returns: the value of the final `Eval` for JavaScript, a `plugin.return` host op for Lua.** The JavaScript
   `QuickJsContext.Eval` already returns the value (objects as JSON); the call expression is wrapped in `JSON.stringify(...)` so a
   string result is unambiguous. `LuaState.Run` returns no value (the native `yl_run` shim only reports success or an error), so the
   Lua call chunk ends with `__host('plugin.return', yaapic.json.encode(result))` and the host keeps the last value. Changing the
   shim and rebuilding the natives was judged not worth it. **This differs from the plan for Lua** (the plan said the `Eval` value
   for both): M9-42 uses `plugin.return`, M9-41 uses the `Eval` value.
3. **A shared internal helper in `Yaapic.Scripting`: yes.** `QuickJsEngine.Execute` and `LuaEngine.Execute` inline the runtime
   set-up (memory and stack limits, interrupt and cancellation registration, prelude chaining, error and status mapping) and the
   console collector is `RunCollector`. M9-41 and M9-42 factor that set-up out into `internal` types of `Yaapic.Scripting` used by
   the request engines and the plugin runtimes, instead of copying it. The spike showed what is needed: a runtime created with a
   limit and a deadline, ordered prelude chunks, a way to define the `__host` function, and mapping of the engine error kinds
   (`Interrupted`/`Timeout`, `OutOfMemory`) to a call failure.
