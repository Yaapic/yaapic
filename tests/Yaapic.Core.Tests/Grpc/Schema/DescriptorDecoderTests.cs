using System.Text;
using Yaapic.Core.Grpc.Proto;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Core.Grpc.Wire;

namespace Yaapic.Core.Tests.Grpc.Schema;

public class DescriptorDecoderTests
{
    private const string Source = """
        syntax = "proto3"; package t;
        enum Color { RED = 0; GREEN = 1; }
        message Inner { string s = 1; }
        message Outer {
          int32 id = 1;
          repeated int64 ids = 2;
          repeated string tags = 3;
          Inner inner = 4;
          Color color = 5;
          map<string, int32> counts = 6;
          oneof kind { string a = 7; bool b = 8; }
          message Deep { sint32 z = 1; }
          enum Mode { OFF = 0; ON = -1; }
          Deep deep = 9;
          Mode mode = 10;
          bytes data = 11 [json_name = "blob"];
          repeated int32 unp = 12 [packed = false];
          optional double maybe = 13;
        }
        service Svc {
          rpc Unary (Inner) returns (Outer);
          rpc Bidi (stream Inner) returns (stream Outer);
          rpc Up (stream Inner) returns (Outer);
        }
        """;

    private static void Str(ProtoWireWriter w, int field, string value)
    {
        w.WriteTag(field, WireType.LengthDelimited);
        w.WriteString(value);
    }

    private static void Num(ProtoWireWriter w, int field, long value)
    {
        w.WriteTag(field, WireType.Varint);
        w.WriteVarint((ulong)value);
    }

    private static void Sub(ProtoWireWriter w, int field, Action<ProtoWireWriter> body)
    {
        w.WriteTag(field, WireType.LengthDelimited);
        var inner = w.BeginLengthDelimited();
        body(inner);
        inner.EndLengthDelimited();
    }

    private static void Field(ProtoWireWriter w, string name, int number, int type, string? typeName = null,
        bool repeated = false, int? oneof = null, string? json = null, bool? packed = null, bool optional = false)
    {
        Sub(w, 2, f =>
        {
            Str(f, 1, name);
            Num(f, 3, number);
            Num(f, 4, repeated ? 3 : 1);
            Num(f, 5, type);
            if (typeName is not null)
                Str(f, 6, typeName);
            if (oneof is { } o)
                Num(f, 9, o);
            Str(f, 10, json ?? name);
            if (packed is { } p)
                Sub(f, 8, opt => Num(opt, 2, p ? 1 : 0));
            if (optional)
                Num(f, 17, 1);
        });
    }

    private static void Method(ProtoWireWriter w, string name, string input, string output, bool client, bool server) =>
        Sub(w, 2, m =>
        {
            Str(m, 1, name);
            Str(m, 2, input);
            Str(m, 3, output);
            if (client)
                Num(m, 5, 1);
            if (server)
                Num(m, 6, 1);
        });

    /// <summary>The descriptor protoc would produce for <see cref="Source"/> (type numbers follow descriptor.proto).</summary>
    private static byte[] Descriptor()
    {
        var w = new ProtoWireWriter();
        Str(w, 1, "t.proto");
        Str(w, 2, "t");
        Str(w, 3, "google/protobuf/any.proto");
        Sub(w, 4, m => { Str(m, 1, "Inner"); Field(m, "s", 1, 9); });
        Sub(w, 4, m =>
        {
            Str(m, 1, "Outer");
            Field(m, "id", 1, 5);
            Field(m, "ids", 2, 3, repeated: true);
            Field(m, "tags", 3, 9, repeated: true);
            Field(m, "inner", 4, 11, ".t.Inner");
            Field(m, "color", 5, 14, ".t.Color");
            Field(m, "counts", 6, 11, ".t.Outer.CountsEntry", repeated: true);
            Field(m, "a", 7, 9, oneof: 0);
            Field(m, "b", 8, 8, oneof: 0);
            Field(m, "deep", 9, 11, ".t.Outer.Deep");
            Field(m, "mode", 10, 14, ".t.Outer.Mode");
            Field(m, "data", 11, 12, json: "blob");
            Field(m, "unp", 12, 5, repeated: true, packed: false);
            Field(m, "maybe", 13, 1, oneof: 1, optional: true);
            Sub(m, 3, d => { Str(d, 1, "CountsEntry"); Field(d, "key", 1, 9); Field(d, "value", 2, 5); Sub(d, 7, o => Num(o, 7, 1)); });
            Sub(m, 3, d => { Str(d, 1, "Deep"); Field(d, "z", 1, 17); });
            Sub(m, 4, e =>
            {
                Str(e, 1, "Mode");
                Sub(e, 2, v => { Str(v, 1, "OFF"); Num(v, 2, 0); });
                Sub(e, 2, v => { Str(v, 1, "ON"); Num(v, 2, -1); });
            });
            Sub(m, 8, o => Str(o, 1, "kind"));
            Sub(m, 8, o => Str(o, 1, "_maybe"));
        });
        Sub(w, 5, e =>
        {
            Str(e, 1, "Color");
            Sub(e, 2, v => { Str(v, 1, "RED"); Num(v, 2, 0); });
            Sub(e, 2, v => { Str(v, 1, "GREEN"); Num(v, 2, 1); });
        });
        Sub(w, 6, s =>
        {
            Str(s, 1, "Svc");
            Method(s, "Unary", ".t.Inner", ".t.Outer", false, false);
            Method(s, "Bidi", ".t.Inner", ".t.Outer", true, true);
            Method(s, "Up", ".t.Inner", ".t.Outer", true, false);
        });
        Str(w, 12, "proto3");
        Num(w, 99, 5); // unknown field, skipped
        return w.ToArray();
    }

    /// <summary>Flattens a schema so two schemas can be compared field by field.</summary>
    private static string Dump(ProtoSchema schema, params string[] messages)
    {
        var sb = new StringBuilder();
        foreach (var name in messages)
        {
            var msg = schema.FindMessage(name)!;
            sb.Append(msg.FullName).Append(msg.IsMapEntry ? " map" : "").AppendLine();
            foreach (var f in msg.Fields)
            {
                sb.Append($"  {f.Name} {f.JsonName} {f.Number} {f.Type} rep={f.Repeated} packed={f.Packed} " +
                          $"msg={f.MessageType?.FullName} enum={f.EnumType?.FullName} oneof={f.OneofIndex}/{f.OneofName}").AppendLine();
            }
        }

        foreach (var e in new[] { "t.Color", "t.Outer.Mode" })
            sb.Append(e).Append(' ').AppendJoin(',', schema.FindEnum(e)!.Values.Select(v => $"{v.Name}={v.Number}")).AppendLine();
        foreach (var s in schema.Services)
        {
            foreach (var m in s.Methods)
                sb.Append($"{m.FullName} {m.Input.FullName} {m.Output.FullName} {m.Kind}").AppendLine();
        }

        return sb.ToString();
    }

    [Fact]
    public void Decodes_every_member()
    {
        var file = DescriptorDecoder.Decode(Descriptor());
        Assert.Equal("t.proto", file.Name);
        Assert.Equal("t", file.Package);
        Assert.Equal("proto3", file.Syntax);
        Assert.Equal(["google/protobuf/any.proto"], file.Dependencies);
        Assert.Equal(["Inner", "Outer"], file.Messages.Select(m => m.Name));
        Assert.Equal("Color", Assert.Single(file.Enums).Name);
        var outer = file.Messages[1];
        Assert.Equal(["kind", "_maybe"], outer.Oneofs);
        Assert.Equal(["CountsEntry", "Deep"], outer.Nested.Select(n => n.Name));
        Assert.True(outer.Nested[0].IsMapEntry);
        Assert.Equal(("ON", -1), Assert.Single(outer.Enums).Values[1]);
        var blob = outer.Fields.Single(f => f.Number == 11);
        Assert.Equal("blob", blob.JsonName);
        Assert.Equal(ProtoFieldType.Bytes, blob.Type);
        Assert.False(outer.Fields.Single(f => f.Number == 12).Packed);
        Assert.Equal(0, outer.Fields.Single(f => f.Number == 8).OneofIndex);
        Assert.True(outer.Fields.Single(f => f.Number == 13).Proto3Optional);
        var method = file.Services[0].Methods[1];
        Assert.True(method.ClientStreaming && method.ServerStreaming);
    }

    [Fact]
    public void Defaults_to_proto2_when_the_syntax_is_empty()
    {
        var w = new ProtoWireWriter();
        Str(w, 1, "a.proto");
        Assert.Equal("proto2", DescriptorDecoder.Decode(w.ToArray()).Syntax);
    }

    [Fact]
    public async Task Builds_the_same_schema_as_the_proto_loader()
    {
        var (decoded, errors) = ProtoSchema.Build([DescriptorDecoder.Decode(Descriptor())]);
        Assert.Empty(errors);
        var loader = new ProtoSchemaLoader(new TestDoubles.InMemoryProtoSourceReader().Add("t.proto", Source));
        var loaded = (await loader.LoadAsync(["t.proto"], [], CancellationToken.None)).Schema!;
        string[] names = ["t.Inner", "t.Outer", "t.Outer.CountsEntry", "t.Outer.Deep"];
        Assert.Equal(Dump(loaded, names), Dump(decoded!, names));
    }

    [Fact]
    public void Throws_on_truncated_bytes()
    {
        var bytes = Descriptor();
        Assert.Throws<ProtoWireException>(() => DescriptorDecoder.Decode(bytes[..20]));
        Assert.Throws<ProtoWireException>(() => DescriptorDecoder.Decode(bytes[..(bytes.Length - 1)]));
    }
}
