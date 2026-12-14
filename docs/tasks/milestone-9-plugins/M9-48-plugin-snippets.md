# M9-48: Plugin snippets in the script editors

Status: done
Platform: any
Depends on: M9-43

## Goal

Snippets declared by enabled plugins appear in both script editors' Snippets menu and completion, after the built-in ones, with no
plugin code involved (ADR 0033, "Extension points").

## Design decisions

- Read first: ADR 0033, M9-43, `src/Yaapic.UI.Abstractions/Editing/ScriptSnippetCatalogue.cs` (`ScriptSnippet`, `For`), its callers
  in both apps (`ScriptCompletionProvider`, `ScriptsEditorView`), `ScriptSnippetCatalogueTests`.
- `ScriptSnippetCatalogue` gains a contributed list: `static void SetContributed(IReadOnlyList<ScriptSnippet> snippets)` (replaces the
  list with a `Volatile.Write` of an immutable array; thread-safe) and `For(lua, phase)` returns the built-ins then the contributed
  snippets that apply. The callers in the apps do not change.
- Mapping (`src/Yaapic.ViewModels/Scripting/PluginSnippetSync.cs`, created by the composition, M9-52): on `IPluginContributions.Changed`
  and once at start, maps each `PluginSnippet` to `ScriptSnippet(Prefix, $"{Name} ({PluginName})", phase, JavaScript, Lua)` with
  `any` -> `Any`, `preRequest` -> `PreRequest`, `postResponse` -> `PostResponse`, and calls `SetContributed`. A contributed prefix
  equal to a built-in prefix is kept (both appear; built-ins first).
- Templates are inserted as text exactly like built-in snippets (TextMate placeholders allowed); they are never run by Yaapic when
  inserted. `ScriptSnippetCatalogueTests` (which runs built-ins against the engines) does not run contributed snippets.

## Out of scope

Snippets in other editors (body, GraphQL), snippet ordering options.

## Acceptance criteria

- [x] Tests: `SetContributed` then `For` returns built-ins first then contributed, filtered by language and phase; replacing the list;
  concurrent reads during a replace never throw; `PluginSnippetSync` maps names and phases and clears the list when the plugin is
  disabled.
- [x] Both apps still build; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(plugins): add plugin snippets to the script editors`
