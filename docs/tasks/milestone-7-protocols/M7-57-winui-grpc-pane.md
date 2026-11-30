# M7-57: WinUI: gRPC pane and response

Status: done
Platform: windows
Depends on: M7-53, M7-54

## Goal

The gRPC request tabs and the gRPC response area (ADR 0027).

## Design decisions

- Read first: M7-50 and M7-51 (members, strings), M7-54 (placeholders), `Views/ResponsePanelView.xaml` (status line, headers table, time and
  size, the style the unary response follows).
- URL bar addition for gRPC: the method picker area shows two `ComboBox`es, service and method (searchable through `IsEditable` text
  filtering), and `MethodKindText` as a small badge.
- `Message` tab: code editor (JSON) for `Message`, **Example**, `ComposerError`; when `CanSend`: **Send** and **End stream**.
- `Service` tab: source radio buttons (Server reflection, `.proto` files); for files: the files list with **Add .proto file** and remove
  buttons, the import paths list with **Add import path**; **Load**/**Reload**, `SchemaStatus` or `SchemaError`, a progress ring while
  `IsLoadingSchema`.
- `Metadata` tab: the headers `KeyValueEditorView` relabelled "Metadata".
- Response area: when `ShowsResponse`: status line (`StatusText` in the ok or error brush, `StatusDetail`, `TimeText`, `SizeText`), tabs
  Response (read-only code editor, JSON), Headers, Trailers; when `ShowsLog`: `MessageLogView` with the status line above it.

## Out of scope

GraphQL and SOAP (M7-58, M7-59).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Runtime check against a local gRPC server with reflection (for example the M7-39 test server run for the check and stopped after):
  load by reflection, pick a unary method, Example, Invoke, see the response, status and trailers; a server-streaming method fills the
  log; load the same service from its `.proto` file. Record anything not run in Notes.
- [x] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): add the gRPC pane`

## Notes

- `GrpcPane` (Message and Service sections, tabs next to Metadata), `GrpcMethodPicker` (service and method combo boxes and the kind badge in the URL bar) and `GrpcResponseView` (status line, Response/Headers/Trailers tabs or the message log) are hosted by `RequestEditorView`. The Headers tab reads "Metadata" for gRPC (`request.tabMetadata`). Ctrl+Enter invokes.
- Deviation: the service and method combo boxes are not `IsEditable` (editable combo boxes do not bind a selected item to a view model row cleanly); they are plain drop-downs.
- AOT publish: 0 IL2xxx/IL3xxx warnings; the exe starts and stays responsive.
- Runtime check against a local gRPC server was not run (no UI automation of the WinUI window in this session): reflection load, unary invoke, server streaming log and `.proto` loading are not verified in the running app. The session is covered by the M7-50 and M7-51 view model tests.
- M7-72 verified load by reflection, the unary `Echo` call with its JSON response and a server-streaming `Count` call against a local server. Not driven: loading from a `.proto` file, cancel, trailers, so the box stays open. Open: the message editor does not paint and the URL box collapses in the header row (O1, O3).
