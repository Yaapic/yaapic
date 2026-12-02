using Yaapic.Core.Grpc.Schema;

namespace Yaapic.Core.Tests.Grpc.Schema;

public class ProtoSchemaTests
{
    private static readonly IReadOnlyList<ProtoFieldDef> NoFields = [];
    private static readonly IReadOnlyList<ProtoMessageDef> NoMessages = [];
    private static readonly IReadOnlyList<ProtoEnumDef> NoEnums = [];

    private static ProtoMessageDef Msg(string name, ProtoFieldDef[]? fields = null, ProtoMessageDef[]? nested = null,
        ProtoEnumDef[]? enums = null, string[]? oneofs = null, bool mapEntry = false) =>
        new(name, fields ?? NoFields, nested ?? NoMessages, enums ?? NoEnums, oneofs ?? [], mapEntry);

    private static ProtoFieldDef Field(string name, int number, ProtoFieldType? type = null, string? typeName = null,
        bool repeated = false, int? oneof = null, string? json = null, bool? packed = null) =>
        new(name, number, repeated, type, typeName, oneof, json, packed, false);

    private static ProtoFileDef File(string package, string syntax, ProtoMessageDef[]? messages = null,
        ProtoEnumDef[]? enums = null, ProtoServiceDef[]? services = null) =>
        new("f.proto", package, syntax, [], messages ?? NoMessages, enums ?? NoEnums, services ?? []);

    private static ProtoSchema Ok(params ProtoFileDef[] files)
    {
        var (schema, errors) = ProtoSchema.Build(files);
        Assert.Empty(errors);
        return schema!;
    }

    [Fact]
    public void Full_names_with_and_without_package()
    {
        var withPkg = Ok(File("a.b", "proto3", [Msg("Outer", nested: [Msg("Inner")])]));
        Assert.NotNull(withPkg.FindMessage("a.b.Outer"));
        Assert.NotNull(withPkg.FindMessage("a.b.Outer.Inner"));

        var noPkg = Ok(File("", "proto3", [Msg("Outer", nested: [Msg("Inner")])]));
        Assert.NotNull(noPkg.FindMessage("Outer.Inner"));
        Assert.Null(noPkg.FindMessage("a.b.Outer"));
    }

    [Fact]
    public void Resolves_relative_nested_and_fully_qualified_names()
    {
        var schema = Ok(File("foo.bar", "proto3",
        [
            Msg("A", nested: [Msg("B", nested: [Msg("C")]), Msg("D", [Field("x", 1, typeName: "B.C")])],
                fields: [Field("top", 1, typeName: ".foo.bar.A.B"), Field("e", 2, typeName: "E")]),
            Msg("Other", [Field("c", 1, typeName: "A.B.C")]),
        ], [new ProtoEnumDef("E", [("ZERO", 0)])]));

        Assert.Equal("foo.bar.A.B.C", schema.FindMessage("foo.bar.A.D")!.FieldByNumber(1)!.MessageType!.FullName);
        Assert.Equal("foo.bar.A.B", schema.FindMessage("foo.bar.A")!.FieldByName("top")!.MessageType!.FullName);
        Assert.Equal("foo.bar.A.B.C", schema.FindMessage("foo.bar.Other")!.FieldByName("c")!.MessageType!.FullName);
        var e = schema.FindMessage("foo.bar.A")!.FieldByName("e")!;
        Assert.Equal(ProtoFieldType.Enum, e.Type);
        Assert.Equal("foo.bar.E", e.EnumType!.FullName);
        Assert.Same(schema.FindEnum("foo.bar.E"), e.EnumType);
    }

    [Fact]
    public void Innermost_scope_wins_and_first_component_shadows()
    {
        // Inner scope has its own X without Y: X.Y resolves against it and fails, like protoc.
        var shadow = ProtoSchema.Build([File("p", "proto3",
        [
            Msg("X", nested: [Msg("Y")]),
            Msg("M", nested: [Msg("X")], fields: [Field("f", 1, typeName: "X.Y")]),
        ])]);
        Assert.Null(shadow.Schema);
        Assert.Contains("Unknown type X.Y in p.M", shadow.Errors);

        var inner = Ok(File("p", "proto3",
        [
            Msg("X"),
            Msg("M", nested: [Msg("X")], fields: [Field("f", 1, typeName: "X")]),
        ]));
        Assert.Equal("p.M.X", inner.FindMessage("p.M")!.FieldByNumber(1)!.MessageType!.FullName);
    }

    [Fact]
    public void Recursive_and_mutually_recursive_messages()
    {
        var schema = Ok(File("", "proto3",
        [
            Msg("Node", [Field("next", 1, typeName: "Node"), Field("o", 2, typeName: "Other")]),
            Msg("Other", [Field("n", 1, typeName: "Node")]),
        ]));
        var node = schema.FindMessage("Node")!;
        Assert.Same(node, node.FieldByNumber(1)!.MessageType);
        Assert.Same(node, schema.FindMessage("Other")!.FieldByNumber(1)!.MessageType);
    }

    [Fact]
    public void Map_fields()
    {
        var entry = Msg("CountsEntry", [Field("key", 1, ProtoFieldType.String), Field("value", 2, ProtoFieldType.Int32)],
            mapEntry: true);
        var schema = Ok(File("", "proto3", [Msg("M", [Field("counts", 1, typeName: "CountsEntry", repeated: true),
            Field("plain", 2, ProtoFieldType.String, repeated: true)], [entry])]));
        var f = schema.FindMessage("M")!.FieldByName("counts")!;
        Assert.True(f.IsMap);
        Assert.Equal(ProtoFieldType.String, f.MapKey.Type);
        Assert.Equal(ProtoFieldType.Int32, f.MapValue.Type);
        Assert.False(schema.FindMessage("M")!.FieldByName("plain")!.IsMap);
        Assert.Throws<InvalidOperationException>(() => schema.FindMessage("M")!.FieldByName("plain")!.MapKey);
    }

    [Fact]
    public void Json_names()
    {
        var schema = Ok(File("", "proto3", [Msg("M",
        [
            Field("foo_bar_baz", 1, ProtoFieldType.Int32),
            Field("plain", 2, ProtoFieldType.Int32),
            Field("given_name", 3, ProtoFieldType.Int32, json: "custom"),
        ])]));
        var m = schema.FindMessage("M")!;
        Assert.Equal("fooBarBaz", m.FieldByNumber(1)!.JsonName);
        Assert.Equal("plain", m.FieldByNumber(2)!.JsonName);
        Assert.Equal("custom", m.FieldByNumber(3)!.JsonName);
        Assert.Same(m.FieldByNumber(1), m.FieldByName("fooBarBaz"));
        Assert.Same(m.FieldByNumber(1), m.FieldByName("foo_bar_baz"));
        Assert.Null(m.FieldByName("missing"));
    }

    [Fact]
    public void Packed_defaults_for_proto2_and_proto3()
    {
        ProtoMessageDef Def() => Msg("M",
        [
            Field("nums", 1, ProtoFieldType.Int32, repeated: true),
            Field("strs", 2, ProtoFieldType.String, repeated: true),
            Field("single", 3, ProtoFieldType.Int32),
            Field("off", 4, ProtoFieldType.Int32, repeated: true, packed: false),
            Field("on", 5, ProtoFieldType.Int32, repeated: true, packed: true),
        ]);

        var p3 = Ok(File("", "proto3", [Def()])).FindMessage("M")!;
        Assert.True(p3.FieldByNumber(1)!.Packed);
        Assert.False(p3.FieldByNumber(2)!.Packed);
        Assert.False(p3.FieldByNumber(3)!.Packed);
        Assert.False(p3.FieldByNumber(4)!.Packed);
        Assert.True(p3.FieldByNumber(5)!.Packed);

        var p2 = Ok(File("", "proto2", [Def()])).FindMessage("M")!;
        Assert.False(p2.FieldByNumber(1)!.Packed);
        Assert.True(p2.FieldByNumber(5)!.Packed);
    }

    [Fact]
    public void Oneof_names()
    {
        var schema = Ok(File("", "proto3", [Msg("M",
            [Field("a", 1, ProtoFieldType.Int32, oneof: 1), Field("b", 2, ProtoFieldType.Int32)],
            oneofs: ["first", "second"])]));
        var m = schema.FindMessage("M")!;
        Assert.Equal(1, m.FieldByNumber(1)!.OneofIndex);
        Assert.Equal("second", m.FieldByNumber(1)!.OneofName);
        Assert.Null(m.FieldByNumber(2)!.OneofName);
    }

    [Fact]
    public void Methods_kinds_and_find()
    {
        var svc = new ProtoServiceDef("Svc",
        [
            new ProtoMethodDef("U", "Req", ".pkg.Res", false, false),
            new ProtoMethodDef("S", "Req", "Res", false, true),
            new ProtoMethodDef("C", "Req", "Res", true, false),
            new ProtoMethodDef("B", "Req", "Res", true, true),
        ]);
        var schema = Ok(File("pkg", "proto3", [Msg("Req"), Msg("Res")], services: [svc]));

        Assert.Single(schema.Services);
        Assert.Equal("pkg.Svc", schema.Services[0].FullName);
        Assert.Equal(MethodKind.Unary, schema.FindMethod("pkg.Svc/U")!.Kind);
        Assert.Equal(MethodKind.ServerStreaming, schema.FindMethod("pkg.Svc/S")!.Kind);
        Assert.Equal(MethodKind.ClientStreaming, schema.FindMethod("pkg.Svc/C")!.Kind);
        Assert.Equal(MethodKind.Bidi, schema.FindMethod("pkg.Svc/B")!.Kind);
        Assert.Equal("pkg.Res", schema.FindMethod("pkg.Svc/U")!.Output.FullName);
        Assert.Null(schema.FindMethod("pkg.Svc/Nope"));
    }

    [Fact]
    public void Unknown_types_are_errors()
    {
        var (schema, errors) = ProtoSchema.Build([File("p", "proto3",
            [Msg("M", [Field("f", 1, typeName: "Missing")])],
            services: [new ProtoServiceDef("S", [new ProtoMethodDef("Rpc", "M", "Nope", false, false)])])]);
        Assert.Null(schema);
        Assert.Contains("Unknown type Missing in p.M", errors);
        Assert.Contains("Unknown type Nope in p.S/Rpc", errors);
    }

    [Fact]
    public void Duplicate_names_are_errors()
    {
        var (schema, errors) = ProtoSchema.Build(
        [
            File("p", "proto3", [Msg("M")]),
            File("p", "proto3", [Msg("M")], [new ProtoEnumDef("M", [])]),
        ]);
        Assert.Null(schema);
        Assert.Equal(2, errors.Count(e => e == "Duplicate type p.M"));
    }
}
