using System.Text.Json;
using Yaapic.Core.Grpc.Json;
using Yaapic.Core.Grpc.Proto;
using Yaapic.Core.Grpc.Schema;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Grpc.Json;

public class ProtoExampleGeneratorTests
{
    private const string Source = """
        syntax = "proto3"; package t;
        import "google/protobuf/timestamp.proto";
        import "google/protobuf/duration.proto";
        import "google/protobuf/wrappers.proto";
        import "google/protobuf/empty.proto";
        import "google/protobuf/struct.proto";
        import "google/protobuf/field_mask.proto";
        import "google/protobuf/any.proto";
        enum Color { RED = 0; GREEN = 1; }
        message Inner { int32 id = 1; }
        message Scalars {
          int32 i32 = 1; int64 i64 = 2; uint32 u32 = 3; uint64 u64 = 4; sint32 s32 = 5; sint64 s64 = 6;
          fixed32 f32 = 7; fixed64 f64 = 8; sfixed32 sf32 = 9; sfixed64 sf64 = 10;
          float fl = 11; double db = 12; bool b = 13; string s = 14; bytes by = 15; Color c = 16;
        }
        message Complex {
          Inner inner = 1; repeated string strs = 2; map<string, int32> smap = 3; map<int32, Inner> imap = 4;
          map<bool, string> bmap = 5; optional int32 opt = 6; oneof pick { string a = 7; int32 b = 8; }
        }
        message Node { string name = 1; Node next = 2; }
        message Deep { Deep1 a = 1; }
        message Deep1 { Deep2 b = 1; }
        message Deep2 { Deep3 c = 1; }
        message Deep3 { Deep4 d = 1; }
        message Deep4 { int32 x = 1; }
        message Wkt {
          google.protobuf.Timestamp ts = 1; google.protobuf.Duration du = 2; google.protobuf.Int64Value w = 3;
          google.protobuf.StringValue sw = 4; google.protobuf.Empty e = 5; google.protobuf.Struct st = 6;
          google.protobuf.Value v = 7; google.protobuf.ListValue lv = 8; google.protobuf.FieldMask fm = 9;
          google.protobuf.Any any = 10;
        }
        """;

    private static readonly ProtoSchema Schema = new ProtoSchemaLoader(new InMemoryProtoSourceReader().Add("a.proto", Source))
        .LoadAsync(["a.proto"], [], CancellationToken.None).GetAwaiter().GetResult().Schema!;

    private static string Compact(string name)
    {
        var json = ProtoExampleGenerator.Generate(Schema.FindMessage("t." + name)!);
        using var doc = JsonDocument.Parse(json);
        return string.Concat(doc.RootElement.GetRawText().Where(c => !char.IsWhiteSpace(c)));
    }

    [Fact]
    public void Scalars_and_enum()
    {
        Assert.Equal(
            """{"i32":0,"i64":"0","u32":0,"u64":"0","s32":0,"s64":"0","f32":0,"f64":"0","sf32":0,"sf64":"0","fl":0,"db":0,"b":false,"s":"","by":"","c":"RED"}""",
            Compact("Scalars"));
    }

    [Fact]
    public void Nested_repeated_map_oneof_and_optional()
    {
        Assert.Equal(
            """{"inner":{"id":0},"strs":[""],"smap":{"key":0},"imap":{"0":{"id":0}},"bmap":{"false":""},"opt":0,"a":""}""",
            Compact("Complex"));
    }

    [Fact]
    public void Recursive_message_is_empty_object()
    {
        Assert.Equal("""{"name":"","next":{}}""", Compact("Node"));
    }

    [Fact]
    public void Depth_is_limited_to_three()
    {
        Assert.Equal("""{"a":{"b":{"c":{}}}}""", Compact("Deep"));
    }

    [Fact]
    public void Well_known_types()
    {
        Assert.Equal(
            """{"ts":"1970-01-01T00:00:00Z","du":"0s","w":"0","sw":"","e":{},"st":{},"v":null,"lv":[],"fm":"","any":{"@type":"","value":""}}""",
            Compact("Wkt"));
    }

    [Theory]
    [InlineData("Scalars")]
    [InlineData("Complex")]
    [InlineData("Node")]
    [InlineData("Deep")]
    [InlineData("Wkt")]
    public void Generated_examples_encode(string name)
    {
        var type = Schema.FindMessage("t." + name)!;
        Assert.Null(ProtoJsonEncoder.Encode(type, ProtoExampleGenerator.Generate(type)).Error);
    }
}
