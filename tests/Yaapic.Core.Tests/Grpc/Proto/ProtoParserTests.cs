using Yaapic.Core.Grpc.Proto;
using Yaapic.Core.Grpc.Schema;

namespace Yaapic.Core.Tests.Grpc.Proto;

public class ProtoParserTests
{
    private static ProtoParseResult Parse(string text) => ProtoParser.Parse(text, "a.proto");

    [Fact]
    public void Parses_the_greet_sample()
    {
        var file = Parse("""
            syntax = "proto3";
            package greet;
            option csharp_namespace = "Greet";
            service Greeter {
              rpc SayHello (HelloRequest) returns (HelloReply);
            }
            message HelloRequest { string name = 1; }
            message HelloReply { string message = 1; }
            """).File;

        Assert.Equal("proto3", file.Syntax);
        Assert.Equal("greet", file.Package);
        var method = Assert.Single(Assert.Single(file.Services).Methods);
        Assert.Equal(new ProtoMethodDef("SayHello", "HelloRequest", "HelloReply", false, false), method);
        Assert.Equal(2, file.Messages.Count);
        Assert.Equal(new ProtoFieldDef("name", 1, false, ProtoFieldType.String, null, null, null, null, false), file.Messages[0].Fields[0]);
    }

    [Fact]
    public void Parses_every_scalar_type()
    {
        var types = new[]
        {
            "double", "float", "int32", "int64", "uint32", "uint64", "sint32", "sint64",
            "fixed32", "fixed64", "sfixed32", "sfixed64", "bool", "string", "bytes",
        };
        var body = string.Join(" ", types.Select((t, i) => $"{t} f{i} = {i + 1};"));

        var fields = Parse($"syntax = \"proto3\"; message M {{ {body} }}").File.Messages[0].Fields;

        Assert.Equal(
            [
                ProtoFieldType.Double, ProtoFieldType.Float, ProtoFieldType.Int32, ProtoFieldType.Int64, ProtoFieldType.UInt32,
                ProtoFieldType.UInt64, ProtoFieldType.SInt32, ProtoFieldType.SInt64, ProtoFieldType.Fixed32, ProtoFieldType.Fixed64,
                ProtoFieldType.SFixed32, ProtoFieldType.SFixed64, ProtoFieldType.Bool, ProtoFieldType.String, ProtoFieldType.Bytes,
            ],
            fields.Select(f => f.Type!.Value));
    }

    [Fact]
    public void Parses_a_rich_proto3_message()
    {
        var file = Parse("""
            syntax = "proto3";
            package a.b;
            import "x.proto";
            import public "y" ".proto";
            import weak "z.proto";
            option (my.opt) = { list: [1, 2], nested { a: "}" } };
            message Outer {
              option deprecated = true;
              reserved 2, 15 to 20, 100 to max;
              reserved "old", "gone";
              repeated int32 ids = 1 [packed = true, json_name = "theIds", deprecated = true];
              optional string nick = 3;
              Inner inner = 4;
              .a.b.Other other = 5 [(custom).x = { y: 1 }];
              map<string, Inner> by_name = 6;
              oneof pick { int32 a = 7; string b = 8; }
              message Inner { int32 v = 1; }
              enum Kind { option allow_alias = true; ZERO = 0; NEG = -1 [deprecated = true]; HEX = 0x10; reserved 5; }
            }
            """).File;

        Assert.Equal(["x.proto", "y.proto", "z.proto"], file.Dependencies);
        var m = Assert.Single(file.Messages);
        Assert.Equal("ids", m.Fields[0].Name);
        Assert.True(m.Fields[0].Repeated);
        Assert.Equal("theIds", m.Fields[0].JsonName);
        Assert.True(m.Fields[0].Packed);

        var nick = m.Fields[1];
        Assert.True(nick.Proto3Optional);
        Assert.Equal(1, nick.OneofIndex);
        Assert.Equal(["pick", "_nick"], m.Oneofs);

        Assert.Equal("Inner", m.Fields[2].TypeName);
        Assert.Null(m.Fields[2].Type);
        Assert.Equal(".a.b.Other", m.Fields[3].TypeName);

        var map = m.Fields[4];
        Assert.True(map.Repeated);
        Assert.Equal("ByNameEntry", map.TypeName);
        var entry = Assert.Single(m.Nested, n => n.IsMapEntry);
        Assert.Equal("ByNameEntry", entry.Name);
        Assert.Equal(["key", "value"], entry.Fields.Select(f => f.Name));
        Assert.Equal([1, 2], entry.Fields.Select(f => f.Number));
        Assert.Equal(ProtoFieldType.String, entry.Fields[0].Type);
        Assert.Equal("Inner", entry.Fields[1].TypeName);

        Assert.Equal([0, 0], m.Fields.Skip(5).Take(2).Select(f => f.OneofIndex!.Value));
        Assert.Contains(m.Nested, n => n.Name == "Inner" && !n.IsMapEntry);
        Assert.Equal(
            [("ZERO", 0), ("NEG", -1), ("HEX", 16)],
            Assert.Single(m.Enums).Values);
    }

    [Fact]
    public void Parses_proto2_with_required_defaults_extend_and_group()
    {
        var result = Parse("""
            package p;
            message M {
              required int32 id = 1;
              optional string s = 2 [default = "x"];
              optional int32 n = 3 [default = -5];
              optional group G = 4 { optional int32 x = 5; }
              extensions 100 to 199;
            }
            extend M { optional int32 ext = 100; }
            """);

        Assert.Equal("proto2", result.File.Syntax);
        var m = Assert.Single(result.File.Messages);
        Assert.Equal(["id", "s", "n"], m.Fields.Select(f => f.Name));
        Assert.All(m.Fields, f => Assert.False(f.Proto3Optional));
        Assert.Equal(
            ["a.proto:9: extend is not supported and was skipped", "a.proto:6: group is not supported and was skipped"],
            result.Warnings.OrderByDescending(w => w));
    }

    [Theory]
    [InlineData("rpc M (A) returns (B);", false, false)]
    [InlineData("rpc M (stream A) returns (B);", true, false)]
    [InlineData("rpc M (A) returns (stream B);", false, true)]
    [InlineData("rpc M (stream A) returns (stream B) { option deprecated = true; }", true, true)]
    public void Parses_streaming_combinations(string rpc, bool client, bool server)
    {
        var service = Assert.Single(Parse($"service S {{ option x = 1; {rpc} }}").File.Services);

        Assert.Equal(new ProtoMethodDef("M", "A", "B", client, server), Assert.Single(service.Methods));
    }

    [Fact]
    public void Missing_syntax_is_proto2_and_empty_statements_are_ignored()
    {
        var file = Parse(";;message M {};").File;

        Assert.Equal("proto2", file.Syntax);
        Assert.Single(file.Messages);
    }

    [Fact]
    public void Reports_a_missing_semicolon_at_the_next_token()
    {
        var ex = Assert.Throws<ProtoParseException>(() => Parse("message M {\n  int32 a = 1\n  int32 b = 2;\n}"));

        Assert.Equal((3, 3), (ex.Line, ex.Column));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("536870912")]
    [InlineData("-1")]
    public void Rejects_invalid_field_numbers(string number)
    {
        var ex = Assert.Throws<ProtoParseException>(() => Parse($"message M {{ int32 a = {number}; }}"));

        Assert.Equal(1, ex.Line);
    }

    [Fact]
    public void Accepts_the_largest_field_number() =>
        Assert.Equal(536_870_911, Parse("message M { int32 a = 536870911; }").File.Messages[0].Fields[0].Number);

    [Fact]
    public void Rejects_editions_at_their_position()
    {
        var ex = Assert.Throws<ProtoParseException>(() => Parse("\nedition = \"2023\";"));

        Assert.Equal((2, 1), (ex.Line, ex.Column));
    }

    [Fact]
    public void Rejects_unsupported_syntax_and_unterminated_blocks()
    {
        Assert.Throws<ProtoParseException>(() => Parse("syntax = \"proto4\";"));
        Assert.Throws<ProtoParseException>(() => Parse("message M { int32 a = 1;"));
        Assert.Throws<ProtoParseException>(() => Parse("option x = { a: 1 "));
    }
}
