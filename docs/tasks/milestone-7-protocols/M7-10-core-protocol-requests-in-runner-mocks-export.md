# M7-10: Core: protocol requests in the Runner, mock generation and export

Status: todo
Platform: any
Depends on: M7-06

## Goal

The features that only understand HTTP leave protocol requests alone, visibly (ADR 0024, "Rest of Yaapic").

## Design decisions

- Read first: ADR 0024; `src/Yaapic.Core/Runner/RunStepExecutor.cs`, `src/Yaapic.Core/Mocks/MockGenerator.cs`,
  `src/Yaapic.Core/Export/ExportSourceReader.cs` (and the report it returns).
- **Runner** (`RunStepExecutor`, so the Runner, monitors, load tests and `yaapic-cli` all get it): a request whose `Protocol` is not
  `Http` is not sent and no script runs; the result has outcome `Skipped` and error
  `Strings.RunProtocolNotRun(p.DisplayName())` ("{0} requests are not run by the Runner."). Flow control is unchanged
  (the next request follows).
- **Mock generation** (`MockGenerator`): protocol requests are skipped and counted with the duplicates in the "skipped" number.
- **Export** (`ExportSourceReader`): protocol requests are left out of the source handed to every exporter; when at least one was left
  out, the report gets one warning `Strings.ExportProtocolRequestsSkipped(n)` ("{0} WebSocket, SSE, Socket.IO, MQTT or gRPC requests
  were not exported.").
- Strings (EN and FR): the two above.

## Out of scope

Code generation and the editor (M7-42), history (protocol sessions never reach `SendCommand`).

## Acceptance criteria

- [ ] Tests: `RunStepExecutor` skips a WebSocket request without calling the sender (fake) and reports the message; a run mixing HTTP and
  gRPC requests sends only the HTTP ones; `MockGenerator` skips an MQTT request and counts it; `ExportSourceReader` leaves out an SSE
  request and reports the warning once; an HTTP-only export has no new warning.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): skip protocol requests in runs, mocks and exports`
