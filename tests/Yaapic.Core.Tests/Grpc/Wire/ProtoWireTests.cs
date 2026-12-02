using Yaapic.Core.Grpc.Wire;

namespace Yaapic.Core.Tests.Grpc.Wire;

public class ProtoWireTests
{
    private static byte[] Bytes(params byte[] b) => b;

    [Fact]
    public void Documentation_example_field_1_equals_150()
    {
        var w = new ProtoWireWriter();
        w.WriteTag(1, WireType.Varint);
        w.WriteVarint(150);
        Assert.Equal(Bytes(0x08, 0x96, 0x01), w.ToArray());

        var r = new ProtoWireReader(w.ToArray());
        Assert.True(r.TryReadTag(out var f, out var t));
        Assert.Equal(1, f);
        Assert.Equal(WireType.Varint, t);
        Assert.Equal(150UL, r.ReadVarint());
        Assert.True(r.IsAtEnd);
        Assert.False(r.TryReadTag(out _, out _));
    }

    [Fact]
    public void Documentation_example_string_field()
    {
        var w = new ProtoWireWriter();
        w.WriteTag(2, WireType.LengthDelimited);
        w.WriteString("testing");
        Assert.Equal(Bytes(0x12, 0x07, 0x74, 0x65, 0x73, 0x74, 0x69, 0x6e, 0x67), w.ToArray());
    }

    [Fact]
    public void Documentation_example_nested_message_round_trips()
    {
        var w = new ProtoWireWriter();
        w.WriteTag(3, WireType.LengthDelimited);
        var child = w.BeginLengthDelimited();
        child.WriteTag(1, WireType.Varint);
        child.WriteVarint(150);
        child.EndLengthDelimited();
        Assert.Equal(Bytes(0x1a, 0x03, 0x08, 0x96, 0x01), w.ToArray());

        var r = new ProtoWireReader(w.ToArray());
        r.TryReadTag(out _, out _);
        var inner = new ProtoWireReader(r.ReadLengthDelimited());
        inner.TryReadTag(out var f, out _);
        Assert.Equal(1, f);
        Assert.Equal(150UL, inner.ReadVarint());
    }

    [Fact]
    public void Ending_a_root_writer_throws() =>
        Assert.Throws<InvalidOperationException>(() => new ProtoWireWriter().EndLengthDelimited());

    [Theory]
    [InlineData(0UL, 1)]
    [InlineData(127UL, 1)]
    [InlineData(128UL, 2)]
    [InlineData(ulong.MaxValue, 10)]
    public void Varint_boundaries_round_trip(ulong value, int length)
    {
        var w = new ProtoWireWriter();
        w.WriteVarint(value);
        var bytes = w.ToArray();
        Assert.Equal(length, bytes.Length);
        Assert.Equal(value, new ProtoWireReader(bytes).ReadVarint());
    }

    [Fact]
    public void Negative_int32_is_a_ten_byte_varint()
    {
        var w = new ProtoWireWriter();
        w.WriteVarint(unchecked((ulong)(long)-1));
        Assert.Equal(10, w.ToArray().Length);
    }

    [Theory]
    [InlineData(0, 0u)]
    [InlineData(-1, 1u)]
    [InlineData(1, 2u)]
    [InlineData(int.MinValue, uint.MaxValue)]
    public void ZigZag32_both_ways(int value, uint encoded)
    {
        Assert.Equal(encoded, ProtoWireWriter.EncodeZigZag32(value));
        Assert.Equal(value, ProtoWireReader.DecodeZigZag32(encoded));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(1L)]
    [InlineData(long.MaxValue)]
    [InlineData(long.MinValue)]
    public void ZigZag64_round_trips(long value) =>
        Assert.Equal(value, ProtoWireReader.DecodeZigZag64(ProtoWireWriter.EncodeZigZag64(value)));

    [Fact]
    public void Fixed_values_are_little_endian()
    {
        var w = new ProtoWireWriter();
        w.WriteFixed32(0x01020304);
        w.WriteFixed64(0x0102030405060708);
        var bytes = w.ToArray();
        Assert.Equal(Bytes(4, 3, 2, 1, 8, 7, 6, 5, 4, 3, 2, 1), bytes);

        var r = new ProtoWireReader(bytes);
        Assert.Equal(0x01020304u, r.ReadFixed32());
        Assert.Equal(0x0102030405060708UL, r.ReadFixed64());
    }

    [Fact]
    public void Skip_handles_every_wire_type_including_nested_groups()
    {
        var w = new ProtoWireWriter();
        w.WriteTag(1, WireType.Varint);
        w.WriteVarint(300);
        w.WriteTag(2, WireType.Fixed64);
        w.WriteFixed64(1);
        w.WriteTag(3, WireType.LengthDelimited);
        w.WriteString("abc");
        w.WriteTag(4, WireType.StartGroup);
        w.WriteTag(1, WireType.Varint);
        w.WriteVarint(1);
        w.WriteTag(5, WireType.StartGroup);
        w.WriteTag(5, WireType.EndGroup);
        w.WriteTag(4, WireType.EndGroup);
        w.WriteTag(6, WireType.Fixed32);
        w.WriteFixed32(7);
        w.WriteTag(7, WireType.Varint);
        w.WriteVarint(42);

        var r = new ProtoWireReader(w.ToArray());
        var seen = new List<int>();
        while (r.TryReadTag(out var f, out var t))
        {
            if (f == 7)
            {
                Assert.Equal(42UL, r.ReadVarint());
            }
            else
            {
                r.Skip(t, f);
            }

            seen.Add(f);
        }

        Assert.Equal([1, 2, 3, 4, 6, 7], seen);
    }

    [Fact]
    public void Deeply_nested_groups_throw()
    {
        var w = new ProtoWireWriter();
        for (var i = 0; i < 101; i++)
        {
            w.WriteTag(1, WireType.StartGroup);
        }

        var bytes = w.ToArray();
        var ex = Record.Exception(() =>
        {
            var r = new ProtoWireReader(bytes);
            r.TryReadTag(out var f, out var t);
            r.Skip(t, f);
        });
        Assert.IsType<ProtoWireException>(ex);
    }

    [Fact]
    public void Malformed_varint_throws() =>
        Assert.Equal("Malformed varint", Assert.Throws<ProtoWireException>(() =>
            new ProtoWireReader(new byte[] { 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x01 }).ReadVarint()).Message);

    [Fact]
    public void Truncated_length_throws() =>
        Assert.Equal("Unexpected end of message", Assert.Throws<ProtoWireException>(() =>
            new ProtoWireReader(new byte[] { 0x05, 0x01 }).ReadLengthDelimited()).Message);

    [Fact]
    public void Truncated_fixed_throws() =>
        Assert.Throws<ProtoWireException>(() => new ProtoWireReader(new byte[] { 1, 2 }).ReadFixed32());

    [Fact]
    public void Field_zero_throws() =>
        Assert.Throws<ProtoWireException>(() => new ProtoWireReader(new byte[] { 0x00 }).TryReadTag(out _, out _));

    [Fact]
    public void Wire_type_seven_throws() =>
        Assert.Throws<ProtoWireException>(() => new ProtoWireReader(new byte[] { 0x0f }).TryReadTag(out _, out _));
}
