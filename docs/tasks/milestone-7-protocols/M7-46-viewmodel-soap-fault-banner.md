# M7-46: ViewModel: SOAP fault in the response panel

Status: todo
Platform: any
Depends on: M7-16

## Goal

The response panel shows a banner when the response is a SOAP fault (ADR 0025, "Fault display").

## Design decisions

- Read first: ADR 0025; M7-16 (`SoapFaultReader`, `SoapFault.Banner`); `src/Yaapic.ViewModels/Responses/ResponsePanelViewModel.cs` (where a
  new response is shown and cleared).
- `ResponsePanelViewModel`: `string? SoapFaultText` (the banner, set from `SoapFaultReader.TryRead` each time a response is shown, null
  otherwise and on clear), `bool HasSoapFault`, `string? SoapFaultDetail` (the fault detail, for a tooltip or an expander).
- The reader runs off the UI thread only if the body is over 1 MiB (`Task.Run`); smaller bodies inline.

## Out of scope

Creating SOAP requests (M7-43), views (M7-59, M7-66).

## Acceptance criteria

- [ ] Tests in `Yaapic.ViewModels.Tests/Responses/`: a SOAP 1.1 fault response sets the banner and detail; a 1.2 fault; a normal XML response
  and a JSON response leave it null; a new response clears it.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(viewmodels): show SOAP faults in the response panel`
