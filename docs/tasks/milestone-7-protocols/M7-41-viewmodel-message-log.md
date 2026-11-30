# M7-41: ViewModel: message log

Status: done
Platform: any
Depends on: M7-09

## Goal

`MessageLogViewModel`, the shared view model of the message log shown by every protocol session (ADR 0024, "Message log").

## Design decisions

- Read first: ADR 0024; M7-09 (`MessageLog`, `PayloadCodec`); `src/Yaapic.ViewModels/Console/ConsoleViewModel.cs` (filterable list, UI
  marshalling), `src/Yaapic.ViewModels/ContextProgress.cs` (capture `SynchronizationContext.Current` in the constructor, post to it,
  inline when null).
- `src/Yaapic.ViewModels/Protocols/`:
  - `MessageFilter` enum: `All`, `Sent`, `Received`, `System`.
  - `MessageRowViewModel`: `Message` (`SessionMessage`), `Time` ("HH:mm:ss.fff", local time), `Direction`, `Label`, `Preview` (text: first
    200 characters with line breaks replaced by spaces; binary: `Strings.MessageBinary(size)` "Binary, {0} bytes"), `SizeText` (the
    existing size formatter used by the response panel), `IsTruncated`.
  - `MessageLogViewModel`, constructor `(MessageLog log, IDialogService dialogs)`: subscribes to `log.Changed` and mirrors it on the UI
    context. `ObservableCollection<MessageRowViewModel> Rows` (oldest first, filtered), `Filter`, `SearchText` (case-insensitive substring
    of label or text), `SelectedRow`; detail of the selection: `SelectedText` (`PayloadCodec.Pretty` for text, null for binary),
    `SelectedHex` (`PayloadCodec.HexDump` for binary, null for text), `SelectedDetails` (the `Details` pairs), `SelectedTruncatedText`
    (`Strings.MessageTruncated(size)` "Only the first 1 MiB of {0} is shown." when truncated); `bool FollowNewest` (default true; the views
    scroll to the last row when set); `CountText` (`Strings.MessageCount(shown, total)` "{0} of {1} messages"); `DroppedText`
    (`Strings.MessageDropped(n)` "{0} older messages were removed.", empty when 0); `ClearCommand`; `CopySelectedCommand`
    (`SetClipboardTextAsync` of the text, or the base64 of a binary payload).
  - Filtering is recomputed on filter or search change (rows rebuilt) and applied incrementally on each added message.
- Strings (EN and FR): the four above plus `message.filterAll` "All", `message.filterSent` "Sent", `message.filterReceived` "Received",
  `message.filterSystem` "System", `message.clear` "Clear", `message.copy` "Copy", `message.search` "Search messages".

## Out of scope

Protocol sessions (M7-47 onward), views.

## Acceptance criteria

- [x] Tests in `Yaapic.ViewModels.Tests/Protocols/`: rows follow log adds and clears; filters; search; detail for text, JSON (pretty),
  binary (hex) and truncated messages; details pairs; count and dropped texts; copy text and binary (base64) through `FakeDialogService`;
  adds from a background thread are posted to a test `SynchronizationContext`.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): add the message log view model`
