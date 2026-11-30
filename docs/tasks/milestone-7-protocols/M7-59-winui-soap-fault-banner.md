# M7-59: WinUI: SOAP fault banner

Status: done
Platform: windows
Depends on: M7-52

## Goal

The response panel shows the SOAP fault banner (ADR 0025, "Fault display"). "New SOAP request" is already in the menus (M7-54).

## Design decisions

- Read first: M7-46 (members); `Views/ResponsePanelView.xaml` (where the "Request skipped by a script" and error messages show).
- An `InfoBar` (severity Error) above the response tabs, visible when `HasSoapFault`, title `SoapFaultText`, an expander with
  `SoapFaultDetail` (code font) when it is not empty.

## Out of scope

WSDL (M7-17).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Runtime check: "New SOAP request" creates the template; a response with a fault (for example from a local mock server route returning a
  fault envelope with status 500) shows the banner and its detail; a normal response shows none. Record anything not run in Notes.
- [x] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): show SOAP faults`

## Notes

- Added the `soap.faultDetail` string (expander header). The runtime check (New SOAP request template, fault from a mock route, banner shown)
  was not run: the app was not driven through its UI in this session.
- M7-72 showed the SOAP fault banner (code, reason, collapsible detail) for a 500 answer from a local server. Not driven: the "New SOAP request" template and a normal answer without a banner, so the box stays open. Layout finding O7 in `docs/screenshots/m7/README.md`.
