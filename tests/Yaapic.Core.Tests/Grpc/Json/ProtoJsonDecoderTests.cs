using System.Text.Json;
using Yaapic.Core.Grpc.Json;
using Yaapic.Core.Grpc.Proto;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Localization;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Grpc.Json;

public class ProtoJsonDecoderTests
{
    private const string Proto3 = """
        syntax = "proto3"; package t;
        enum Color { RED = 0; GREEN = 1; BLUE = 2; }
        message Inner { int32 id = 1; string name = 2; }
        message M {
          int32 i32 = 1; int64 i64 = 2; uint32 u32 = 3; uint64 u64 = 4; sint32 s32 = 5; sint64 s64 = 6;
          fixed32 f32 = 7; fixed64 f64 = 8; sfixed32 sf32 = 9; sfixed64 sf64 = 10;
          float fl = 11; double db = 12; bool b = 13; string s = 14; bytes by = 15; Color c = 16;
          Inner inner = 17; repeated int32 packed = 18; repeated string strs = 19;
          repeated int32 unpacked = 20 [packed = false];
          map<string, int32> smap = 21; map<int32, string> imap = 22; map<bool, int32> bmap = 23;
          optional int32 opt = 24;
          oneof pick { string a = 25; int32 b2 = 26; }
          int32 some_value = 27;
        }
        message Rec { Rec next = 1; }
        """;

    private static readonly ProtoSchema Schema = Load();

    private static ProtoSchema Load()
    {
        var reader = new InMemoryProtoSourceReader().Add("a.proto", Proto3);
        return new ProtoSchemaLoader(reader).LoadAsync(["a.proto"], [], CancellationToken.None).GetAwaiter().GetResult().Schema!;
    }

    private static ProtoMessage M => Schema.FindMessage("t.M")!;

    private static JsonElement Decode(string hex, ProtoMessage? type = null)
    {
        var result = ProtoJsonDecoder.Decode(type ?? M, Convert.FromHexString(hex));
        Assert.Null(result.Error);
        return JsonDocument.Parse(result.Json!).RootElement.Clone();
    }

    private static string Error(string hex, ProtoMessage? type = null)
    {
        var result = ProtoJsonDecoder.Decode(type ?? M, Convert.FromHexString(hex));
        Assert.Null(result.Json);
        return result.Error!;
    }

    [Theory]
    [InlineData("08FFFFFFFFFFFFFFFFFF01", "i32", "-1")]
    [InlineData("10FFFFFFFFFFFFFFFFFF01", "i64", "\"-1\"")]
    [InlineData("18FFFFFFFF0F", "u32", "4294967295")]
    [InlineData("20FFFFFFFFFFFFFFFFFF01", "u64", "\"18446744073709551615\"")]
    [InlineData("2801", "s32", "-1")]
    [InlineData("3003", "s64", "\"-2\"")]
    [InlineData("3D01000000", "f32", "1")]
    [InlineData("410200000000000000", "f64", "\"2\"")]
    [InlineData("4DFFFFFFFF", "sf32", "-1")]
    [InlineData("51FFFFFFFFFFFFFFFF", "sf64", "\"-1\"")]
    [InlineData("5D0000C03F", "fl", "1.5")]
    [InlineData("61000000000000F83F", "db", "1.5")]
    [InlineData("61000000000000F07F", "db", "\"Infinity\"")]
    [InlineData("61000000000000F0FF", "db", "\"-Infinity\"")]
    [InlineData("61000000000000F87F", "db", "\"NaN\"")]
    [InlineData("6801", "b", "true")]
    [InlineData("72026869", "s", "\"hi\"")]
    [InlineData("7A03010203", "by", "\"AQID\"")]
    [InlineData("800101", "c", "\"GREEN\"")]
    [InlineData("800163", "c", "99")]
    [InlineData("8A01020805", "inner", "{\"id\":5,\"name\":\"\"}")]
    [InlineData("8A0100", "inner", "{\"id\":0,\"name\":\"\"}")]
    public void Decodes_scalars_and_messages(string hex, string property, string expected) =>
        Assert.Equal(expected, Decode(hex).GetProperty(property).GetRawText().Replace(" ", "").Replace("\n", ""));

    [Theory]
    [InlineData("0801", "i32", "1")]
    [InlineData("08010802", "i32", "2")]
    [InlineData("D80101", "someValue", "1")]
    [InlineData("C00100", "opt", "0")]
    [InlineData("CA010178", "a", "\"x\"")]
    [InlineData("D00100", "b2", "0")]
    public void Last_value_wins_and_names_are_json_names(string hex, string property, string expected) =>
        Assert.Equal(expected, Decode(hex).GetProperty(property).GetRawText());

    [Fact]
    public void Emits_defaults_and_omits_absent_messages_options_and_oneofs()
    {
        var json = Decode("");
        Assert.Equal(0, json.GetProperty("i32").GetInt32());
        Assert.Equal("0", json.GetProperty("i64").GetString());
        Assert.Equal("", json.GetProperty("s").GetString());
        Assert.Equal("", json.GetProperty("by").GetString());
        Assert.False(json.GetProperty("b").GetBoolean());
        Assert.Equal("RED", json.GetProperty("c").GetString());
        Assert.Equal(0, json.GetProperty("packed").GetArrayLength());
        Assert.Equal(JsonValueKind.Object, json.GetProperty("smap").ValueKind);
        Assert.False(json.TryGetProperty("inner", out _));
        Assert.False(json.TryGetProperty("opt", out _));
        Assert.False(json.TryGetProperty("a", out _));
        Assert.False(json.TryGetProperty("b2", out _));
    }

    [Fact]
    public void Writes_exact_indented_json()
    {
        var result = ProtoJsonDecoder.Decode(Schema.FindMessage("t.Inner")!, Convert.FromHexString("0807120165"));
        Assert.Equal("{\n  \"id\": 7,\n  \"name\": \"e\"\n}", result.Json);
    }

    [Fact]
    public void Keeps_non_ascii_text_readable()
    {
        var result = ProtoJsonDecoder.Decode(M, Convert.FromHexString("7202C3A9"));
        Assert.Contains("\"s\": \"é\"", result.Json);
    }

    [Theory]
    [InlineData("920103010203")]
    [InlineData("900101900102900103")]
    public void Accepts_packed_and_unpacked_input(string hex)
    {
        var packed = Decode(hex).GetProperty("packed");
        Assert.Equal(3, packed.GetArrayLength());
        Assert.Equal(3, packed[2].GetInt32());
    }

    [Fact]
    public void Accepts_packed_input_for_unpacked_fields() =>
        Assert.Equal("[1,2]", Decode("A2010201" + "02").GetProperty("unpacked").GetRawText().Replace("\n", "").Replace(" ", ""));

    [Fact]
    public void Decodes_repeated_strings_and_maps()
    {
        Assert.Equal(2, Decode("9A0101619A010162").GetProperty("strs").GetArrayLength());
        Assert.Equal(7, Decode("AA01050A016B1007").GetProperty("smap").GetProperty("k").GetInt32());
        Assert.Equal("x", Decode("B201050805120178").GetProperty("imap").GetProperty("5").GetString());
        Assert.Equal(1, Decode("BA010408011001").GetProperty("bmap").GetProperty("true").GetInt32());
    }

    [Fact]
    public void Merges_sub_messages_of_the_same_field()
    {
        // inner{id=5} then inner{name="n"}
        var inner = Decode("8A01020805" + "8A0103120" + "16E").GetProperty("inner");
        Assert.Equal(5, inner.GetProperty("id").GetInt32());
        Assert.Equal("n", inner.GetProperty("name").GetString());
    }

    [Fact]
    public void Skips_unknown_fields() =>
        Assert.Equal(1, Decode("B80701" + "C00701" + "0801").GetProperty("i32").GetInt32());

    [Fact]
    public void Reports_a_wire_type_mismatch() =>
        Assert.Equal(Strings.GrpcJsonWireType("i32", "2"), Error("0A0101"));

    [Fact]
    public void Reports_truncated_data() => Assert.NotNull(Error("7A05"));

    [Fact]
    public void Reports_too_deep_nesting()
    {
        var bytes = Array.Empty<byte>();
        for (var i = 0; i < 102; i++)
        {
            bytes = [0x0A, .. LengthPrefix(bytes.Length), .. bytes];
        }

        var result = ProtoJsonDecoder.Decode(Schema.FindMessage("t.Rec")!, bytes);
        Assert.Equal(Strings.GrpcJsonTooDeep, result.Error);
    }

    private static byte[] LengthPrefix(int length)
    {
        var bytes = new List<byte>();
        while (length >= 0x80)
        {
            bytes.Add((byte)(length | 0x80));
            length >>= 7;
        }

        bytes.Add((byte)length);
        return [.. bytes];
    }

    [Theory]
    [InlineData("""{"i32":-1,"s":"héllo","by":"AQID","c":"GREEN","inner":{"id":5,"name":"n"},"packed":[1,2,3],"smap":{"k":7},"a":"x"}""")]
    [InlineData("""{"i64":"-9","u64":"18446744073709551615","db":1.5,"fl":2.5,"imap":{"5":"x"},"bmap":{"true":1},"opt":0}""")]
    public void Round_trips_through_the_encoder(string json)
    {
        var bytes = ProtoJsonEncoder.Encode(M, json).Bytes!;
        var decoded = JsonDocument.Parse(ProtoJsonDecoder.Decode(M, bytes).Json!).RootElement;
        foreach (var member in JsonDocument.Parse(json).RootElement.EnumerateObject())
        {
            Assert.Equal(member.Value.GetRawText(), Compact(decoded.GetProperty(member.Name)));
        }

        Assert.Equal(bytes, ProtoJsonEncoder.Encode(M, decoded.GetRawText()).Bytes);
    }

    private static string Compact(JsonElement el) => System.Text.Json.Nodes.JsonNode.Parse(el.GetRawText())!.ToJsonString(
        new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
