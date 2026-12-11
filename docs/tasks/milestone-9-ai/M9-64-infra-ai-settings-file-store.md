# M9-64: Infrastructure: AI settings file store

Status: done
Platform: any
Depends on: M9-63

## Goal

`FileAiSettingsStore`, which keeps the AI settings in `.yaapic/ai.json` of the workspace (ADR 0036).

## Design decisions

- Read first: ADR 0036; the store that writes `.yaapic/monitor-runs.jsonl` (M6-38) and the preferences file store (JSON source-generated
  context, atomic write: temp file then move).
- `src/Yaapic.Infrastructure/Ai/FileAiSettingsStore.cs` (`IAiSettingsStore`), constructor `(string workspaceRoot)`: file
  `<root>/.yaapic/ai.json`, `{ "version": 1, "enabled", "consentVersion", "consentedAt", "provider" ("anthropic" |
  "openai-compatible"), "baseUrl", "model", "maxOutputTokens", "responseExcerptBytes", "previewEachMessage", "inputPricePerMillion",
  "outputPricePerMillion" }`, camelCase, indented, UTF-8 without BOM, written atomically; the `.yaapic/` directory is created when
  missing (it is already git-ignored by the workspace bootstrap).
- Reading: missing file, invalid JSON, unknown `version` or unknown provider id -> `AiSettings.Default` (assistant off). Values out of
  range are kept as read (the validator reports them).
- No key and no secret is ever written to this file (the record has no such field).
- `AiSettingsJsonContext` source-generated, no reflection.

## Out of scope

Settings UI (M9-78).

## Acceptance criteria

- [x] Tests on a temporary directory: round trip of every field; missing file, corrupt JSON, `version: 2` and an unknown provider read as
  defaults; the write is atomic (no temp file left); the written JSON contains no `key` property.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(infra): store the AI settings in .yaapic/ai.json`
