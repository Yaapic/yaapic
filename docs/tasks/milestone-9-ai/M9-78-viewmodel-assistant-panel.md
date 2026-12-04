# M9-78: ViewModel: assistant panel

Status: todo
Platform: any
Depends on: M9-74, M9-75

## Goal

`AssistantPanelViewModel`: the conversation, input, context chips, send and stop, streaming, errors with manual retry, and the token and
cost status (ADR 0035, "Assistant panel", "Conversation", "Errors"; ADR 0036, "Tokens and cost").

## Design decisions

- Read first: ADR 0035, ADR 0036; M9-72, M9-74; `src/Yaapic.ViewModels/Console/ConsoleViewModel.cs` and
  `Protocols/MessageLogViewModel.cs` (list mirroring on the UI context).
- `src/Yaapic.ViewModels/Ai/`:
  - `AssistantEntryViewModel`: wraps `AiChatEntry`; `Kind` (`User`, `Assistant`, `System`), `Text`, `IsStreaming`, `StateText`
    ("Stopped", error message), `Segments` as `AssistantSegmentViewModel` (text, code with language and Copy, proposal card with title
    "Proposed request: {name}" / "Proposed script ({language})" / "Proposed documentation" and `ReviewCommand`, invalid proposal with its
    error), `RetryCommand` (visible for retryable errors; enabled when the `RetryAfter` countdown, ticked by `TimeProvider`, reaches 0;
    `RetryText` "Retry in {0} s").
  - `AssistantPanelViewModel`, constructor `(AiAssistantService service, AiTaskContext contexts, Func<AiEditorState> editorState,
    IAssistantDialogs dialogs, TimeProvider time)`; `IAssistantDialogs` (ViewModels) has `Task<AiOutboundPreview?>
    ShowPreviewAsync(AiOutboundPreviewViewModel)` and `Task ShowReviewAsync(ProposalReviewViewModel)` (implemented by the platforms, M9-79
    builds the view models).
  - Members: `IsOpen`, `Readiness`, `IsReady`, `NotReadyText` (off text of ADR 0035 or the readiness message), `SetUpCommand` (event
    `SettingsRequested`), `ProviderText` ("{provider} - {model}"), `Entries`, `InputText`, `IncludeActiveRequest` (default true),
    `ContextChips` (titles of the parts the next message attaches, each removable for the next message), `SendCommand` (Ctrl+Enter in
    the views), `StopCommand`, `NewConversationCommand`, `IsBusy`, `StatusText` ("Tokens: {0} in, {1} out (conversation: {2} in, {3}
    out)", plus " - Cost: ~{4}" when prices are set; "Tokens: unknown" without usage).
  - `Task RunAsync(AiTaskPlan plan, string userText)`: entry point for quick actions (M9-80): opens the panel, prepares the preview,
    shows it when `MustPreview` (cancel aborts with nothing sent), then `SendAsync`.
  - Send flow for typed text: plan from `contexts.Chat(editorState(), IncludeActiveRequest)` minus removed chips, then as above.
  - Readiness changes (vault lock, settings saved) update `IsReady` live; a send while not ready shows the readiness message as a system
    line and calls nothing.

## Out of scope

Preview and review view models (M9-79), entry points (M9-80), views.

## Acceptance criteria

- [ ] Tests with `FakeAiProvider` and a fake `IAssistantDialogs`: not-ready panel makes zero calls; typed message with preview accepted
  streams text into an entry; preview cancelled sends nothing; Stop gives "Stopped"; a proposal segment exposes `ReviewCommand`; a 429
  with `RetryAfter` 5 s enables Retry after a fake time advance and retries the same preview; status text with and without prices and
  usage; new conversation clears entries and totals; chips removal excludes the part; background stream events are posted to a test
  `SynchronizationContext`.
- [ ] Strings EN and FR; architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): add the assistant panel view model`
