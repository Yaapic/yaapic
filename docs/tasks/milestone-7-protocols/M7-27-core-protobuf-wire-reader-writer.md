# M7-27: Core: protobuf wire reader and writer

Status: done
Platform: any
Depends on: M7-05

## Goal

Low-level protobuf wire encoding and decoding, the base of every gRPC card (ADR 0027, "Wire").

## Design decisions

- Read first: ADR 0027; the protobuf "Encoding" documentation (varints, zigzag, wire types, packed repeated fields).
- `src/Yaapic.Core/Grpc/Wire/`:
  - `WireType` enum: `Varint` (0), `Fixed64` (1), `LengthDelimited` (2), `StartGroup` (3), `EndGroup` (4), `Fixed32` (5).
  - `ProtoWireReader` (`ref struct` over `ReadOnlySpan<byte>`): `bool IsAtEnd`, `bool TryReadTag(out int fieldNumber, out WireType type)`,
    `ulong ReadVarint()` (at most 10 bytes, else `ProtoWireException("Malformed varint")`), `uint ReadFixed32()`, `ulong ReadFixed64()`
    (little endian), `ReadOnlySpan<byte> ReadLengthDelimited()` (length checked against the remaining bytes), `void Skip(WireType type,
    int fieldNumber)` (groups skipped up to the matching end group, nesting depth limit 100), static helpers `int DecodeZigZag32(uint)`,
    `long DecodeZigZag64(ulong)`. Truncated input throws `ProtoWireException("Unexpected end of message")`. Field number 0 or a wire type
    6/7 throws.
  - `ProtoWireWriter` (class over an `ArrayBufferWriter<byte>`): `WriteTag(int field, WireType type)`, `WriteVarint(ulong)`,
    `WriteFixed32(uint)`, `WriteFixed64(ulong)`, `WriteBytes(ReadOnlySpan<byte>)` (length prefix), `WriteString(string)` (UTF-8),
    `ProtoWireWriter BeginLengthDelimited()` / `EndLengthDelimited()` (nested message: buffered child then written with its length),
    static `uint EncodeZigZag32(int)`, `ulong EncodeZigZag64(long)`, `byte[] ToArray()`.
  - `ProtoWireException : Exception`.
- Negative `int32` values are written as 10-byte varints (sign-extended), as protobuf does.

## Out of scope

Schemas and JSON (M7-28 onward).

## Acceptance criteria

- [x] Tests in `Yaapic.Core.Tests/Grpc/Wire/`: the documentation examples (`08 96 01` for field 1 = 150, a string field, a nested message);
  varint boundaries (0, 127, 128, `ulong.MaxValue`), negative int32 as 10 bytes; zigzag both ways for 0, -1, 1, `int.MinValue`,
  `long.MaxValue`; fixed32/64; skip of each wire type including a nested group; malformed varint, truncated length, field 0 and wire
  type 7 throw; nested `BeginLengthDelimited` round trip.
- [x] Architecture tests green, 0 warnings, XML docs, all tests green.

## Suggested commit message

`feat(core): add the protobuf wire reader and writer`
