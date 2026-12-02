using Yaapic.Core.Grpc.Json;
using Yaapic.Core.Grpc.Proto;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Localization;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Grpc.Json;

public class ProtoJsonEncoderTests
{
    private const string Proto3 = """
        syntax = "proto3"; package t;
        enum Color { RED = 0; GREEN = 1; BLUE = 2; }
        message Inner { int32 id = 1; }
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
        """;

    private const string Proto2 = """
        syntax = "proto2"; package p2;
        message P { optional int32 a = 1; required string r = 2; repeated int32 pk = 3; }
        """;

    private static readonly ProtoSchema Schema = Load();

    private static ProtoSchema Load()
    {
        var reader = new InMemoryProtoSourceReader().Add("a.proto", Proto3).Add("b.proto", Proto2);
        var result = new ProtoSchemaLoader(reader).LoadAsync(["a.proto", "b.proto"], [], CancellationToken.None)
            .GetAwaiter().GetResult();
        return result.Schema!;
    }

    private static ProtoMessage M => Schema.FindMessage("t.M")!;

    private static string Hex(ProtoMessage type, string json)
    {
        var result = ProtoJsonEncoder.Encode(type, json);
        Assert.Null(result.Error);
        return Convert.ToHexString(result.Bytes!);
    }

    private static string Error(string json)
    {
        var result = ProtoJsonEncoder.Encode(M, json);
        Assert.Null(result.Bytes);
        return result.Error!;
    }

    [Theory]
    [InlineData("""{"i32":-1}""", "08FFFFFFFFFFFFFFFFFF01")]
    [InlineData("""{"i32":"7"}""", "0807")]
    [InlineData("""{"i64":"-1"}""", "10FFFFFFFFFFFFFFFFFF01")]
    [InlineData("""{"u32":4294967295}""", "18FFFFFFFF0F")]
    [InlineData("""{"u64":"18446744073709551615"}""", "20FFFFFFFFFFFFFFFFFF01")]
    [InlineData("""{"s32":-1}""", "2801")]
    [InlineData("""{"s64":"-2"}""", "3003")]
    [InlineData("""{"f32":1}""", "3D01000000")]
    [InlineData("""{"f64":"2"}""", "410200000000000000")]
    [InlineData("""{"sf32":-1}""", "4DFFFFFFFF")]
    [InlineData("""{"sf64":-1}""", "51FFFFFFFFFFFFFFFF")]
    [InlineData("""{"fl":1.5}""", "5D0000C03F")]
    [InlineData("""{"db":1.5}""", "61000000000000F83F")]
    [InlineData("""{"db":"Infinity"}""", "61000000000000F07F")]
    [InlineData("""{"b":true}""", "6801")]
    [InlineData("""{"s":"hi"}""", "72026869")]
    [InlineData("""{"by":"AQID"}""", "7A03010203")]
    [InlineData("""{"by":"AQI"}""", "7A020102")]
    [InlineData("""{"by":"-_8"}""", "7A02FBFF")]
    [InlineData("""{"c":"GREEN"}""", "800101")]
    [InlineData("""{"c":2}""", "800102")]
    [InlineData("""{"inner":{"id":5}}""", "8A01020805")]
    [InlineData("""{"inner":{}}""", "8A0100")]
    public void Encodes_scalars_and_messages(string json, string hex) => Assert.Equal(hex, Hex(M, json));

    [Theory]
    [InlineData("""{"i32":0,"s":"","c":"RED","b":false,"fl":0,"by":""}""", "")]
    [InlineData("""{"opt":0}""", "C00100")]
    [InlineData("""{"a":"x"}""", "CA010178")]
    [InlineData("""{"b2":0}""", "D00100")]
    [InlineData("""{"s":"a","i32":1}""", "0801720161")]
    [InlineData("""{"someValue":1}""", "D80101")]
    [InlineData("""{"some_value":1}""", "D80101")]
    [InlineData("""{"i32":null,"s":"x"}""", "720178")]
    [InlineData("{ // note\n \"i32\": 1, }", "0801")]
    [InlineData("", "")]
    [InlineData("  ", "")]
    public void Handles_defaults_presence_names_and_syntax_extensions(string json, string hex) =>
        Assert.Equal(hex, Hex(M, json));

    [Theory]
    [InlineData("""{"packed":[1,2,3]}""", "920103010203")]
    [InlineData("""{"packed":[]}""", "")]
    [InlineData("""{"unpacked":[1,2]}""", "A00101A00102")]
    [InlineData("""{"strs":["a","b"]}""", "9A0101619A010162")]
    [InlineData("""{"smap":{"k":7}}""", "AA01050A016B1007")]
    [InlineData("""{"imap":{"5":"x"}}""", "B201050805120178")]
    [InlineData("""{"bmap":{"true":1}}""", "BA010408011001")]
    public void Encodes_repeated_fields_and_maps(string json, string hex) => Assert.Equal(hex, Hex(M, json));

    [Theory]
    [InlineData("""{"a":0,"r":""}""", "08001200")]
    [InlineData("""{"pk":[1,2]}""", "18011802")]
    public void Writes_proto2_fields_and_does_not_pack(string json, string hex) =>
        Assert.Equal(hex, Hex(Schema.FindMessage("p2.P")!, json));

    [Fact]
    public void Reports_an_unknown_field() =>
        Assert.Equal(Strings.GrpcJsonUnknownField("$.nope"), Error("""{"nope":1}"""));

    [Fact]
    public void Reports_a_type_mismatch_with_its_path()
    {
        Assert.Equal(Strings.GrpcJsonExpected("$.i32", "int32", "\"x\""), Error("""{"i32":"x"}"""));
        Assert.Equal(Strings.GrpcJsonExpected("$.inner.id", "int32", "\"x\""), Error("""{"inner":{"id":"x"}}"""));
        Assert.Equal(Strings.GrpcJsonExpected("$.packed[1]", "int32", "\"x\""), Error("""{"packed":[1,"x"]}"""));
    }

    [Fact]
    public void Reports_an_int32_overflow() =>
        Assert.Equal(Strings.GrpcJsonExpected("$.i32", "int32", "3000000000"), Error("""{"i32":3000000000}"""));

    [Fact]
    public void Reports_bad_base64() =>
        Assert.Equal(Strings.GrpcJsonExpected("$.by", "base64 bytes", "\"@@\""), Error("""{"by":"@@"}"""));

    [Fact]
    public void Reports_an_unknown_enum_name() =>
        Assert.Equal(Strings.GrpcJsonExpected("$.c", "enum t.Color", "\"PURPLE\""), Error("""{"c":"PURPLE"}"""));

    [Fact]
    public void Reports_two_members_of_one_oneof() =>
        Assert.Equal(Strings.GrpcJsonSameOneof("a", "b2"), Error("""{"a":"x","b2":1}"""));

    [Fact]
    public void Reports_a_root_that_is_not_an_object() =>
        Assert.Equal(Strings.GrpcJsonExpected("$", "object", "array"), Error("[1]"));

    [Fact]
    public void Reports_invalid_json() => Assert.NotNull(ProtoJsonEncoder.Encode(M, "{").Error);
}
