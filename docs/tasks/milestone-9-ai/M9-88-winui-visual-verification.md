# M9-88: WinUI visual verification of the AI assistant

Status: todo
Platform: windows
Depends on: M9-84

## Goal

Drive the Native AOT WinUI build through the assistant screens, fix what looks wrong, and keep screenshots for the docs (the M7-72
practice).

## Design decisions

- Read first: M7-72 (how the visual check was driven and recorded, `docs/screenshots/m7/README.md`), ADR 0035, ADR 0036.
- Provider: a local OpenAI-compatible server (Ollama or LM Studio) when one is installed; otherwise a throwaway loopback stub under
  `docs/spikes/m9-ai/` (not in `Yaapic.sln`) that serves canned `/v1/models` and `/v1/chat/completions` SSE answers containing a request,
  a JavaScript script and Markdown blocks. **No paid provider and no real key are used.**
- Screens: panel off (default), settings dialog, consent prompt, panel on with a streamed answer, preview with a masked `Authorization`
  header, each review kind, a rate-limit error with the Retry countdown (stub answers 429 with `retry-after: 5`), dark and light themes,
  French UI for one screen.
- Screenshots in `docs/screenshots/m9/` with a README listing each and what was checked; defects found are fixed in this card (small) or
  recorded as new cards.

## Out of scope

Avalonia (runtime checks of M9-85 to M9-87).

## Acceptance criteria

- [ ] Screenshots and README committed; every screen above checked or its absence explained.
- [ ] With the assistant off, a network capture (or the stub's request log) shows no request during the whole session up to "Turn on".
- [ ] 0 warnings, all tests green; no process left running.

## Suggested commit message

`docs(winui): visual check of the AI assistant`
