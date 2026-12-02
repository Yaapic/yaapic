using System.Buffers;
using System.Buffers.Binary;
using System.Text;

namespace Yaapic.Core.Grpc.Wire;

/// <summary>Writes protobuf wire-format fields into a growing buffer.</summary>
public sealed class ProtoWireWriter
{
    private readonly ArrayBufferWriter<byte> _buffer = new();
    private readonly ProtoWireWriter? _parent;

    /// <summary>Creates an empty writer.</summary>
    public ProtoWireWriter()
    {
    }

    private ProtoWireWriter(ProtoWireWriter parent) => _parent = parent;

    /// <summary>Encodes a signed 32-bit value with zigzag.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The encoded value.</returns>
    public static uint EncodeZigZag32(int value) => (uint)((value << 1) ^ (value >> 31));

    /// <summary>Encodes a signed 64-bit value with zigzag.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The encoded value.</returns>
    public static ulong EncodeZigZag64(long value) => (ulong)((value << 1) ^ (value >> 63));

    /// <summary>Writes a field tag.</summary>
    /// <param name="field">The field number.</param>
    /// <param name="type">The wire type.</param>
    public void WriteTag(int field, WireType type) => WriteVarint(((ulong)(uint)field << 3) | (ulong)type);

    /// <summary>Writes a varint.</summary>
    /// <param name="value">The value.</param>
    public void WriteVarint(ulong value)
    {
        Span<byte> bytes = stackalloc byte[10];
        var count = 0;
        while (value >= 0x80)
        {
            bytes[count++] = (byte)(value | 0x80);
            value >>= 7;
        }

        bytes[count++] = (byte)value;
        _buffer.Write(bytes[..count]);
    }

    /// <summary>Writes four little-endian bytes.</summary>
    /// <param name="value">The value.</param>
    public void WriteFixed32(uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer.GetSpan(4), value);
        _buffer.Advance(4);
    }

    /// <summary>Writes eight little-endian bytes.</summary>
    /// <param name="value">The value.</param>
    public void WriteFixed64(ulong value)
    {
        BinaryPrimitives.WriteUInt64LittleEndian(_buffer.GetSpan(8), value);
        _buffer.Advance(8);
    }

    /// <summary>Writes a length prefix followed by <paramref name="value"/>.</summary>
    /// <param name="value">The bytes.</param>
    public void WriteBytes(ReadOnlySpan<byte> value)
    {
        WriteVarint((ulong)value.Length);
        _buffer.Write(value);
    }

    /// <summary>Writes a length-prefixed UTF-8 string.</summary>
    /// <param name="value">The string.</param>
    public void WriteString(string value) => WriteBytes(Encoding.UTF8.GetBytes(value));

    /// <summary>Starts a nested message.</summary>
    /// <returns>A writer for the nested message; finish it with <see cref="EndLengthDelimited"/>.</returns>
    public ProtoWireWriter BeginLengthDelimited() => new(this);

    /// <summary>Writes this nested message, with its length, into the writer it was started from.</summary>
    /// <exception cref="InvalidOperationException">This writer is not a nested one.</exception>
    public void EndLengthDelimited()
    {
        if (_parent is null)
        {
            throw new InvalidOperationException("This writer is not a nested message.");
        }

        _parent.WriteBytes(_buffer.WrittenSpan);
    }

    /// <summary>Copies the written bytes.</summary>
    /// <returns>The encoded data.</returns>
    public byte[] ToArray() => _buffer.WrittenSpan.ToArray();
}
