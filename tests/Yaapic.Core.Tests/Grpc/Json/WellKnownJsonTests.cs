using System.Text.Json;
using System.Text.RegularExpressions;
using Yaapic.Core.Grpc.Json;
using Yaapic.Core.Grpc.Proto;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Core.Grpc.Wire;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Grpc.Json;

public class WellKnownJsonTests
{
    private const string Proto = """
        syntax = "proto3"; package t;
        import "google/protobuf/timestamp.proto";
        import "google/protobuf/duration.proto";
        import "google/protobuf/wrappers.proto";
        import "google/protobuf/empty.proto";
        import "google/protobuf/struct.proto";
        import "google/protobuf/field_mask.proto";
        import "google/protobuf/any.proto";
        message W {
          google.protobuf.Timestamp created = 1;
          google.protobuf.Duration ttl = 2;
          google.protobuf.DoubleValue dv = 3;
          google.protobuf.FloatValue fv = 4;
          google.protobuf.Int64Value i64 = 5;
          google.protobuf.UInt64Value u64 = 6;
          google.protobuf.Int32Value i32 = 7;
          google.protobuf.UInt32Value u32 = 8;
          google.protobuf.BoolValue bv = 9;
          google.protobuf.StringValue sv = 10;
          google.protobuf.BytesValue by = 11;
          google.protobuf.Empty empty = 12;
          google.protobuf.Struct st = 13;
          google.protobuf.Value val = 14;
          google.protobuf.ListValue list = 15;
          google.protobuf.FieldMask mask = 16;
          google.protobuf.Any any = 17;
          repeated google.protobuf.Int32Value ints = 18;
          map<string, google.protobuf.StringValue> strs = 19;
        }
        """;

    private static readonly ProtoSchema Schema = Load();

    private static ProtoSchema Load()
    {
        var reader = new InMemoryProtoSourceReader().Add("a.proto", Proto);
        return new ProtoSchemaLoader(reader).LoadAsync(["a.proto"], [], CancellationToken.None).GetAwaiter().GetResult().Schema!;
    }

    private static ProtoMessage W => Schema.FindMessage("t.W")!;

    private static string Hex(string json)
    {
        var result = ProtoJsonEncoder.Encode(W, json);
        Assert.Null(result.Error);
        return Convert.ToHexString(result.Bytes!);
    }

    private static string Error(string json)
    {
        var result = ProtoJsonEncoder.Encode(W, json);
        Assert.Null(result.Bytes);
        return result.Error!;
    }

    // The compact JSON of one property of the decoded message.
    private static string Back(string hex, string property)
    {
        var result = ProtoJsonDecoder.Decode(W, Convert.FromHexString(hex));
        Assert.Null(result.Error);
        using var doc = JsonDocument.Parse(result.Json!);
        return Regex.Replace(doc.RootElement.GetProperty(property).GetRawText(), @"\s+", "");
    }

    // A length-delimited field `number` holding a message { seconds = 1, nanos = 2 }.
    private static string Pair(int number, long seconds, int nanos)
    {
        var inner = new ProtoWireWriter();
        if (seconds != 0)
        {
            inner.WriteTag(1, WireType.Varint);
            inner.WriteVarint((ulong)seconds);
        }

        if (nanos != 0)
        {
            inner.WriteTag(2, WireType.Varint);
            inner.WriteVarint((ulong)(long)nanos);
        }

        var outer = new ProtoWireWriter();
        outer.WriteTag(number, WireType.LengthDelimited);
        outer.WriteBytes(inner.ToArray());
        return Convert.ToHexString(outer.ToArray());
    }

    [Theory]
    [InlineData("1970-01-01T00:00:01Z", 1, 0)]
    [InlineData("1970-01-01T00:00:01.500Z", 1, 500000000)]
    [InlineData("1970-01-01T00:00:01.000500Z", 1, 500000)]
    [InlineData("1970-01-01T00:00:00.000000001Z", 0, 1)]
    [InlineData("1969-12-31T23:59:59Z", -1, 0)]
    [InlineData("0001-01-01T00:00:00Z", -62135596800, 0)]
    [InlineData("9999-12-31T23:59:59.999999999Z", 253402300799, 999999999)]
    public void Timestamps_round_trip(string text, long seconds, int nanos)
    {
        var hex = Pair(1, seconds, nanos);
        Assert.Equal(hex, Hex("{\"created\":\"" + text + "\"}"));
        Assert.Equal("\"" + text + "\"", Back(hex, "created"));
    }

    [Fact]
    public void Timestamp_literal_bytes()
    {
        Assert.Equal("0A020801", Hex("{\"created\":\"1970-01-01T00:00:01Z\"}"));
    }

    [Theory]
    [InlineData("1970-01-01T01:00:01+01:00", 1, 0)]
    [InlineData("1970-01-01T00:30:01+00:30", 1, 0)]
    [InlineData("1969-12-31T19:00:01.5-05:00", 1, 500000000)]
    [InlineData("1970-01-01T00:00:01.5z", 1, 500000000)]
    public void Timestamp_offsets_are_converted_to_utc(string text, long seconds, int nanos)
    {
        Assert.Equal(Pair(1, seconds, nanos), Hex("{\"created\":\"" + text + "\"}"));
    }

    [Theory]
    [InlineData("1.500s", 1, 500000000)]
    [InlineData("-1.500s", -1, -500000000)]
    [InlineData("-0.000000001s", 0, -1)]
    [InlineData("0.000250s", 0, 250000)]
    [InlineData("315576000000s", 315576000000, 0)]
    [InlineData("-315576000000s", -315576000000, 0)]
    [InlineData("0s", 0, 0)]
    public void Durations_round_trip(string text, long seconds, int nanos)
    {
        var hex = Pair(2, seconds, nanos);
        Assert.Equal(hex, Hex("{\"ttl\":\"" + text + "\"}"));
        Assert.Equal("\"" + text + "\"", Back(hex, "ttl"));
    }

    [Fact]
    public void Duration_accepts_short_fractions()
    {
        Assert.Equal(Pair(2, 1, 500000000), Hex("{\"ttl\":\"1.5s\"}"));
    }

    [Theory]
    [InlineData("{\"dv\":1.5}", "1A0909000000000000F83F", "dv", "1.5")]
    [InlineData("{\"fv\":2.5}", "22050D00002040", "fv", "2.5")]
    [InlineData("{\"i64\":\"7\"}", "2A020807", "i64", "\"7\"")]
    [InlineData("{\"u64\":\"7\"}", "32020807", "u64", "\"7\"")]
    [InlineData("{\"i32\":-1}", "3A0B08FFFFFFFFFFFFFFFFFF01", "i32", "-1")]
    [InlineData("{\"u32\":9}", "42020809", "u32", "9")]
    [InlineData("{\"bv\":true}", "4A020801", "bv", "true")]
    [InlineData("{\"sv\":\"hi\"}", "52040A026869", "sv", "\"hi\"")]
    [InlineData("{\"by\":\"AQI=\"}", "5A040A020102", "by", "\"AQI=\"")]
    [InlineData("{\"sv\":\"\"}", "5200", "sv", "\"\"")]
    [InlineData("{\"empty\":{}}", "6200", "empty", "{}")]
    [InlineData("{\"val\":null}", "72020800", "val", "null")]
    [InlineData("{\"ints\":[1]}", "920102" + "0801", "ints", "[1]")]
    [InlineData("{\"strs\":{\"k\":\"v\"}}", "9A01080A016B12030A0176", "strs", "{\"k\":\"v\"}")]
    public void Wrappers_and_empty(string json, string hex, string property, string back)
    {
        Assert.Equal(hex, Hex(json));
        Assert.Equal(back, Back(hex, property));
    }

    [Fact]
    public void Struct_bytes_are_exact()
    {
        // st { fields["a"] = Value { number_value = 1 } }
        Assert.Equal("6A100A0E0A01611209" + "11000000000000F03F", Hex("{\"st\":{\"a\":1}}"));
    }

    [Fact]
    public void Struct_value_and_list_round_trip()
    {
        var hex = Hex("{\"st\":{\"a\":1,\"b\":[true,null,\"x\"],\"c\":{\"d\":null}},\"list\":[1,\"two\",[3]]}");
        Assert.Equal("{\"a\":1,\"b\":[true,null,\"x\"],\"c\":{\"d\":null}}", Back(hex, "st"));
        Assert.Equal("[1,\"two\",[3]]", Back(hex, "list"));
    }

    [Fact]
    public void Field_masks_convert_case_both_ways()
    {
        var hex = Hex("{\"mask\":\"fooBar,a.bC\"}");
        Assert.Equal("820110" + "0A07666F6F5F626172" + "0A05612E625F63", hex);
        Assert.Equal("\"fooBar,a.bC\"", Back(hex, "mask"));
    }

    [Fact]
    public void Any_uses_the_type_url_and_base64_value()
    {
        var hex = Hex("{\"any\":{\"@type\":\"x/y\",\"value\":\"AQI=\"}}");
        Assert.Equal("8A0109" + "0A03782F79" + "12020102", hex);
        Assert.Equal("{\"@type\":\"x/y\",\"value\":\"AQI=\"}", Back(hex, "any"));
    }

    [Theory]
    [InlineData("{\"created\":5}", "$.created: expected an RFC 3339 timestamp, found 5")]
    [InlineData("{\"created\":\"yesterday\"}", "$.created: expected an RFC 3339 timestamp, found \"yesterday\"")]
    [InlineData("{\"created\":\"10000-01-01T00:00:00Z\"}", "$.created: expected an RFC 3339 timestamp, found \"10000-01-01T00:00:00Z\"")]
    [InlineData("{\"ttl\":\"1.5\"}", "$.ttl: expected a duration such as \"1.5s\", found \"1.5\"")]
    [InlineData("{\"ttl\":\"315576000001s\"}", "$.ttl: expected a duration such as \"1.5s\", found \"315576000001s\"")]
    [InlineData("{\"empty\":{\"a\":1}}", "Unknown field $.empty.a")]
    [InlineData("{\"st\":[]}", "$.st: expected object, found array")]
    [InlineData("{\"list\":{}}", "$.list: expected array, found object")]
    [InlineData("{\"mask\":\"foo_bar\"}", "$.mask: expected lowerCamelCase field mask paths, found \"foo_bar\"")]
    [InlineData("{\"any\":{\"value\":\"AQI=\"}}", "$.any.@type: expected a type URL, found nothing")]
    [InlineData("{\"any\":{\"@type\":\"x\",\"z\":1}}", "Unknown field $.any.z")]
    [InlineData("{\"i32\":\"x\"}", "$.i32: expected int32, found \"x\"")]
    [InlineData("{\"ints\":[1,\"x\"]}", "$.ints[1]: expected int32, found \"x\"")]
    [InlineData("{\"strs\":{\"k\":5}}", "$.strs.k: expected string, found 5")]
    public void Invalid_inputs_name_the_path(string json, string message)
    {
        Assert.Equal(message, Error(json));
    }

    [Fact]
    public void Out_of_range_wire_timestamp_is_an_error()
    {
        var result = ProtoJsonDecoder.Decode(W, Convert.FromHexString(Pair(1, 253402300800, 0)));
        Assert.Null(result.Json);
        Assert.Equal("google.protobuf.Timestamp is out of range", result.Error);
    }
}
