# M9-81: Composition: wire the AI services

Status: done
Platform: any
Depends on: M9-70, M9-71, M9-77, M9-80

## Goal

`AppComposition.CreateShell` builds the assistant services so both front-ends get the assistant with no further wiring, and a test
proves that nothing reaches the network while it is off (ADR 0036, "Testing").

## Design decisions

- Read first: `src/Yaapic.Composition/AppComposition.cs` (how M6/M7 services are built once and disposed with the shell),
  `HeadlessComposition.cs` (unchanged: no assistant in `yaapic-cli`), M7-52.
- `HttpAiProviderFactory` (Infrastructure, `IAiProviderFactory`): creates `AnthropicMessagesProvider` / `OpenAiCompatibleProvider` over a
  `SocketsHttpHandler` (`AllowAutoRedirect = false`, `UseCookies = false`, `PooledConnectionLifetime` 5 min) shared per factory and
  disposed with the shell; an optional `HttpMessageHandler` constructor parameter for tests.
- In `CreateShell`: `FileAiSettingsStore(workspaceRoot)`, `AiKeyStore(vault)`, `AiRedactor(secretRedactor)`, `AiContextBuilder`,
  `AiTaskContext`, `AiRequestGenerator`, `AiAssistantService(..., TimeProvider.System)`, the view models of M9-76 to M9-80; settings are
  loaded at shell start (file read only).
- Composition test: build the shell on a temporary workspace with a counting `HttpMessageHandler`; with default settings, run every
  assistant command (toggle, send typed text, each quick action, new request from text with non-cURL text, open settings): the handler
  sees **zero** requests and `.yaapic/ai.json` is not created. Then enable with a model, fake key in an unlocked test vault and consent
  accepted through `FakeDialogService`: one send produces exactly one request to the configured host.

## Out of scope

Views.

## Acceptance criteria

- [x] The composition test above passes; `HeadlessComposition` unchanged.
- [x] AOT publish of `Yaapic.App.WinUI` and `Yaapic.App.Avalonia` (host RID): 0 IL2xxx/IL3xxx warnings; both exes start.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(composition): wire the AI assistant`
