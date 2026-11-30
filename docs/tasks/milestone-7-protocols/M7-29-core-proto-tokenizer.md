# M7-29: Core: `.proto` tokenizer

Status: todo
Platform: any
Depends on: M7-05

## Goal

Split `.proto` text into tokens with positions, for the parser (ADR 0027, "`.proto` scope").

## Design decisions

- Read first: ADR 0027; the protobuf language specification (proto3), "Lexical elements".
- `src/Yaapic.Core/Grpc/Proto/`:
  - `ProtoTokenKind` enum: `Identifier` (letters, digits, `_`, dots allowed inside for full names such as `google.protobuf.Empty` and a
    leading `.`), `Integer` (decimal, `0x` hex, leading-`0` octal), `Float` (including `inf`, `nan` handled by the parser as identifiers),
    `String` (single or double quotes; escapes `\n \t \r \\ \' \" \xHH \OOO \uHHHH`; adjacent string tokens are **not** merged here),
    `Symbol` (one of `= ; { } [ ] ( ) < > , : -` and `+`), `End`.
  - `ProtoToken(ProtoTokenKind Kind, string Text, int Line, int Column)` (1-based; `Text` of a string is the decoded value).
  - `ProtoTokenizer.Tokenize(string text, string fileName)` -> `IReadOnlyList<ProtoToken>`; `//` and `/* */` comments skipped (an
    unterminated block comment is an error); any other character throws `ProtoParseException(file, line, column, message)` whose `Message`
    is "{file}:{line}:{column}: {message}". Max input 4 MiB (`ProtoParseException` "File too large").
  - `ProtoParseException : Exception` with `File`, `Line`, `Column`.

## Out of scope

Grammar (M7-30).

## Acceptance criteria

- [ ] Tests in `Yaapic.Core.Tests/Grpc/Proto/`: a small message definition tokenized with exact kinds, texts and positions; full and leading-dot
  identifiers; the three integer forms and floats; every escape; both comment forms and an unterminated one; an invalid character with its
  position in the message; CRLF line counting.
- [ ] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): tokenize proto files`
