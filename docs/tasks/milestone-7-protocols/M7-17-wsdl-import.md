# M7-17: WSDL import

Status: blocked
Platform: any
Depends on: M7-16

## Goal

Create SOAP requests from a WSDL description (deferred by M5: "WSDL/SOAP").

## Open question (product decision, answer before picking this card)

M7 gives SOAP a request template and fault display (ADR 0025); the user still writes each envelope by hand. A WSDL importer would add
one request per operation with a generated envelope. It is a sizeable piece (WSDL 1.1 and 2.0, embedded and imported XSD schemas,
SOAP 1.1 and 1.2 bindings, document/literal and rpc/encoded styles, example XML from XSD types). What should M7 do?

1. **WSDL 1.1, SOAP 1.1 and 1.2, document/literal only**, from a file or a URL: one folder per service, one request per operation with
   the endpoint URL, `SOAPAction` and an envelope whose body element is generated from the XSD (elements, sequences, simple types,
   one level of `xs:import`/`xs:include`; `rpc` styles and WSDL 2.0 reported as Skipped). About 6 cards.
2. **Option 1 plus rpc/literal and WSDL 2.0.** About 9 cards.
3. **Operations only**: one request per operation with the URL, `SOAPAction` and an empty envelope (no XSD example). About 3 cards.
4. **No WSDL import** in M7; revisit with the M8 API-description work.

Until answered, no other card depends on this one.

## Acceptance criteria

- [ ] Rewritten after the answer; nothing to implement as is.

## Suggested commit message

`docs: record the decision on WSDL import`
