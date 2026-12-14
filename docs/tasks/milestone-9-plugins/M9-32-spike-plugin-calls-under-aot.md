# M9-32: Spike: plugin function calls on QuickJS-NG and Lua under Native AOT

Status: done
Platform: any
Depends on: M9-30, M9-31

## Goal

Check that a plugin call (prelude, entry script, named function, JSON in and out, a blocking host op) runs on the shipped engines in a
Native AOT build with acceptable cost, and record the numbers and the two implementation choices M9-39 to M9-42 rely on.

## Design decisions

- Read first: ADRs 0033 ("Plugin script API") and 0034 ("Sandbox", "Limits"), ADR 0009 ("Implementation notes"),
  `src/Yaapic.Scripting/QuickJs/QuickJsEngine.cs`, `QuickJsContext.cs`, `QuickJsRuntime.cs`, `src/Yaapic.Scripting/Lua/LuaEngine.cs`,
  `LuaState.cs`, `LuaPmJsonPrelude.cs`, the host bridge (`HostBridge`, `HostJsonContext`), `docs/spikes/m7-protocols/` (layout and
  AOT settings of a throwaway spike program).
- Throwaway console program under `docs/spikes/m9-plugins/` (not in `Yaapic.sln`), `PublishAot=true`, referencing
  `Yaapic.Scripting` (so the native libraries are copied as for the apps).
- For each engine, with a 20-line prelude (`yaapic.crypto.sha256` through `__host`, `console.log`) and an entry script defining
  `function generate(req)` that returns a string built from `req.method` and `req.url`:
  1. one call (fresh runtime, prelude, entry, call, JSON result) and its wall time;
  2. 1 000 calls in a row: median and p95 time per call, with a 2 KiB entry script and with a 200 KiB entry script (a bundled
     plugin);
  3. a host op that blocks 50 ms (simulates `http.send`) inside the call: the call completes and the time includes it;
  4. a JavaScript `async function` returning a value after `await Promise.resolve()`: settled by draining jobs;
  5. a missing function name: a clear error, no crash; an infinite loop: interrupted by the 1 s deadline; a 200 MiB allocation:
     memory limit hit.
- **Decisions to record** (later cards depend on them): (1) a fresh runtime per call (plan: yes when the median call with the
  200 KiB script is under 30 ms; fallback: a per-plugin pool of at most 2 runtimes reset between calls, which would amend ADR 0034
  "Sandbox" and M9-41/M9-42); (2) how the result returns: the value of the final `Eval` (plan) or a `plugin.return` host op;
  (3) whether `QuickJsEngine`/`LuaEngine` internals (runtime set-up, interrupt, console collector) are factored into a shared internal
  helper used by both the request engines and the plugin runtimes (plan: yes, `internal` in `Yaapic.Scripting`).
- Output: `docs/spikes/m9-plugins.md` with the results table, the machine and OS, and decisions (1) to (3). **If a decision differs
  from the plan**, say so at the end of this card: the parent session then updates ADR 0034 and M9-41/M9-42 before they are picked.

## Out of scope

Yaapic production code.

## Acceptance criteria

- [x] The spike program and `docs/spikes/m9-plugins.md` committed; the document gives the timings, the AOT publish warnings (must be
  0 IL2xxx/IL3xxx), the five checks per engine and the three decisions.
- [x] `Yaapic.sln` unchanged, build still 0 warnings; no process left running.

## Suggested commit message

`docs(spike): measure plugin calls on QuickJS-NG and Lua under Native AOT`

## Outcome

Results and decisions are in [`docs/spikes/m9-plugins.md`](../../spikes/m9-plugins.md). Decisions (1) and (3) follow the plan.
**Decision (2) differs for Lua:** `LuaState.Run` returns no value, so the Lua call returns its result through a `plugin.return`
host op (JavaScript still uses the value of the final `Eval`). M9-42 must be updated before it is picked.
