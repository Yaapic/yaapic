# M7-16: Core: SOAP request template and fault reader

Status: done
Platform: any
Depends on: M7-03

## Goal

Build a new SOAP 1.1 request and read SOAP faults from responses (ADR 0025, "SOAP").

## Design decisions

- Read first: ADR 0025; `src/Yaapic.Domain/Http/HttpRequestDefinition.cs`, `RequestBody.cs`, `KeyValueEntry.cs`;
  `src/Yaapic.Domain/Http/HttpResponseData.cs` (body bytes and headers).
- `src/Yaapic.Core/Soap/`:
  - `SoapTemplate.Create(string name)` -> `HttpRequestDefinition`: `HttpRequestDefinition.Create(name)` with method POST, body
    `RequestBody.Raw(RawContentType.Xml, Envelope11)` where `Envelope11` is the exact skeleton of ADR 0025 (`\n` line ends), headers
    `Content-Type: text/xml; charset=utf-8` and `SOAPAction: ""` (the value is two double quotes), both enabled.
  - `SoapFault(string Version, string Code, string Reason, string? Detail)` (`Version` "1.1" or "1.2"; `Detail` = the inner XML of
    `detail`/`Detail`, trimmed, first 4 096 characters).
  - `SoapFaultReader.TryRead(HttpResponseData response, out SoapFault? fault)`: only when the body is at most 10 MiB and the
    `Content-Type` contains `xml` or the trimmed body starts with `<`; `XmlReader` with `DtdProcessing.Prohibit`, `XmlResolver = null`;
    root `Envelope` in either SOAP namespace, child `Body`, child `Fault`. 1.1: `faultcode` and `faultstring` (unqualified children);
    1.2: `Code/Value` (with `/{Subcode/Value}` appended when present) and the first `Reason/Text`. Any XML error -> false. Never throws.
  - `string SoapFault.Banner` -> `Strings.SoapFaultBanner(code, reason)` ("SOAP fault: {0}: {1}").
- Strings (EN and FR): the banner.

## Out of scope

The tree command and the response panel (M7-46), WSDL (M7-17).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Soap/`: template (method, exact body text, headers); 1.1 fault with detail; 1.2 fault with subcode; a
  normal SOAP response (no fault) -> false; non-XML body -> false; malformed XML -> false; a DTD in the body -> false (no expansion); a
  body over 10 MiB is not parsed.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the SOAP template and fault reader`
