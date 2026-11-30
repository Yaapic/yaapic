# M7-66: Avalonia: SOAP fault banner

Status: todo
Platform: unix
Depends on: M7-52, M7-59

## Goal

The Avalonia response panel shows the SOAP fault banner, matching M7-59.

## Design decisions

- Read first: M7-59, M7-46; `src/Yaapic.App.Avalonia/Views/ResponsePanelView.axaml` (where error messages show).
- A banner border in the error brush above the response tabs, visible when `HasSoapFault`, with `SoapFaultText` and an `Expander` holding
  `SoapFaultDetail` (code font) when it is not empty.

## Out of scope

WSDL (M7-17).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime check on macOS or Linux as in M7-59; if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): show SOAP faults`
