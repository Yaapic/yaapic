using System.Buffers.Binary;

namespace Yaapic.Core.Grpc.Wire;

/// <summary>Reads protobuf wire-format fields from a byte span.</summary>
public ref struct ProtoWireReader
{
    private const int MaxGroupDepth = 100;

    private readonly ReadOnlySpan<byte> _data;
    private int _position;

    /// <summary>Creates a reader over <paramref name="data"/>.</summary>
    /// <param name="data">The encoded message.</param>
    public ProtoWireReader(ReadOnlySpan<byte> data) => _data = data;

    /// <summary>Gets a value indicating whether every byte has been consumed.</summary>
    public readonly bool IsAtEnd => _position >= _data.Length;

    /// <summary>Decodes a zigzag-encoded 32-bit value.</summary>
    /// <param name="value">The encoded value.</param>
    /// <returns>The signed value.</returns>
    public static int DecodeZigZag32(uint value) => (int)(value >> 1) ^ -(int)(value & 1);

    /// <summary>Decodes a zigzag-encoded 64-bit value.</summary>
    /// <param name="value">The encoded value.</param>
    /// <returns>The signed value.</returns>
    public static long DecodeZigZag64(ulong value) => (long)(value >> 1) ^ -(long)(value & 1);

    /// <summary>Reads the next field tag.</summary>
    /// <param name="fieldNumber">The field number.</param>
    /// <param name="type">The wire type.</param>
    /// <returns><see langword="false"/> at the end of the data.</returns>
    /// <exception cref="ProtoWireException">The tag is malformed.</exception>
    public bool TryReadTag(out int fieldNumber, out WireType type)
    {
        fieldNumber = 0;
        type = WireType.Varint;
        if (IsAtEnd)
        {
            return false;
        }

        var tag = ReadVarint();
        var wire = (int)(tag & 7);
        var number = tag >> 3;
        if (number == 0 || number > int.MaxValue || wire > (int)WireType.Fixed32)
        {
            throw new ProtoWireException("Invalid field tag");
        }

        fieldNumber = (int)number;
        type = (WireType)wire;
        return true;
    }

    /// <summary>Reads a varint of at most ten bytes.</summary>
    /// <returns>The value.</returns>
    /// <exception cref="ProtoWireException">The varint is malformed or truncated.</exception>
    public ulong ReadVarint()
    {
        ulong result = 0;
        for (var shift = 0; shift < 70; shift += 7)
        {
            if (IsAtEnd)
            {
                throw new ProtoWireException("Unexpected end of message");
            }

            var b = _data[_position++];
            result |= (ulong)(b & 0x7F) << shift;
            if ((b & 0x80) == 0)
            {
                return result;
            }
        }

        throw new ProtoWireException("Malformed varint");
    }

    /// <summary>Reads four little-endian bytes.</summary>
    /// <returns>The value.</returns>
    /// <exception cref="ProtoWireException">The data is truncated.</exception>
    public uint ReadFixed32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));

    /// <summary>Reads eight little-endian bytes.</summary>
    /// <returns>The value.</returns>
    /// <exception cref="ProtoWireException">The data is truncated.</exception>
    public ulong ReadFixed64() => BinaryPrimitives.ReadUInt64LittleEndian(Take(8));

    /// <summary>Reads a length prefix and the bytes it announces.</summary>
    /// <returns>The payload.</returns>
    /// <exception cref="ProtoWireException">The length exceeds the remaining data.</exception>
    public ReadOnlySpan<byte> ReadLengthDelimited()
    {
        var length = ReadVarint();
        if (length > (ulong)(_data.Length - _position))
        {
            throw new ProtoWireException("Unexpected end of message");
        }

        return Take((int)length);
    }

    /// <summary>Skips a field whose tag was just read.</summary>
    /// <param name="type">The wire type of the field.</param>
    /// <param name="fieldNumber">The field number, used to match the end of a group.</param>
    /// <exception cref="ProtoWireException">The data is malformed or groups nest too deeply.</exception>
    public void Skip(WireType type, int fieldNumber) => Skip(type, fieldNumber, 0);

    private void Skip(WireType type, int fieldNumber, int depth)
    {
        switch (type)
        {
            case WireType.Varint:
                ReadVarint();
                break;
            case WireType.Fixed64:
                Take(8);
                break;
            case WireType.Fixed32:
                Take(4);
                break;
            case WireType.LengthDelimited:
                ReadLengthDelimited();
                break;
            case WireType.StartGroup:
                SkipGroup(fieldNumber, depth);
                break;
            default:
                throw new ProtoWireException("Unexpected end group");
        }
    }

    private void SkipGroup(int fieldNumber, int depth)
    {
        if (depth >= MaxGroupDepth)
        {
            throw new ProtoWireException("Groups are nested too deeply");
        }

        while (TryReadTag(out var inner, out var innerType))
        {
            if (innerType != WireType.EndGroup)
            {
                Skip(innerType, inner, depth + 1);
                continue;
            }

            if (inner != fieldNumber)
            {
                throw new ProtoWireException("Mismatched end group");
            }

            return;
        }

        throw new ProtoWireException("Unexpected end of message");
    }

    private ReadOnlySpan<byte> Take(int count)
    {
        if (count > _data.Length - _position)
        {
            throw new ProtoWireException("Unexpected end of message");
        }

        var slice = _data.Slice(_position, count);
        _position += count;
        return slice;
    }
}
