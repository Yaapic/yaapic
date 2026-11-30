using System.Text;
using Yaapic.Core.Grpc.Wire;

namespace Yaapic.Core.Grpc.Schema;

/// <summary>Decodes serialized <c>FileDescriptorProto</c> bytes (as returned by server reflection) into a <see cref="ProtoFileDef"/>.</summary>
public static class DescriptorDecoder
{
    private const int MaxDepth = 64;

    /// <summary>Decodes one file descriptor.</summary>
    /// <param name="fileDescriptorProto">The serialized <c>FileDescriptorProto</c>.</param>
    /// <returns>The unresolved file.</returns>
    /// <exception cref="ProtoWireException">The bytes are malformed.</exception>
    public static ProtoFileDef Decode(ReadOnlySpan<byte> fileDescriptorProto)
    {
        string name = string.Empty, package = string.Empty, syntax = string.Empty;
        List<string> deps = [];
        List<ProtoMessageDef> messages = [];
        List<ProtoEnumDef> enums = [];
        List<ProtoServiceDef> services = [];
        var r = new ProtoWireReader(fileDescriptorProto);
        while (r.TryReadTag(out var number, out var wire))
        {
            if (wire != WireType.LengthDelimited)
            {
                r.Skip(wire, number);
                continue;
            }

            var value = r.ReadLengthDelimited();
            switch (number)
            {
                case 1: name = Text(value); break;
                case 2: package = Text(value); break;
                case 3: deps.Add(Text(value)); break;
                case 4: messages.Add(Message(value, 0)); break;
                case 5: enums.Add(Enum(value)); break;
                case 6: services.Add(Service(value)); break;
                case 12: syntax = Text(value); break;
            }
        }

        return new ProtoFileDef(name, package, syntax.Length == 0 ? "proto2" : syntax, deps, messages, enums, services);
    }

    private static string Text(ReadOnlySpan<byte> utf8) => Encoding.UTF8.GetString(utf8);

    private static ProtoMessageDef Message(ReadOnlySpan<byte> data, int depth)
    {
        if (depth > MaxDepth)
            throw new ProtoWireException("Messages are nested too deeply");
        var name = string.Empty;
        var isMapEntry = false;
        List<ProtoFieldDef> fields = [];
        List<ProtoMessageDef> nested = [];
        List<ProtoEnumDef> enums = [];
        List<string> oneofs = [];
        var r = new ProtoWireReader(data);
        while (r.TryReadTag(out var number, out var wire))
        {
            if (wire != WireType.LengthDelimited)
            {
                r.Skip(wire, number);
                continue;
            }

            var value = r.ReadLengthDelimited();
            switch (number)
            {
                case 1: name = Text(value); break;
                case 2: fields.Add(Field(value)); break;
                case 3: nested.Add(Message(value, depth + 1)); break;
                case 4: enums.Add(Enum(value)); break;
                case 7: isMapEntry = MapEntry(value); break;
                case 8: oneofs.Add(FirstString(value)); break;
            }
        }

        return new ProtoMessageDef(name, fields, nested, enums, oneofs, isMapEntry);
    }

    private static bool MapEntry(ReadOnlySpan<byte> options)
    {
        var result = false;
        var r = new ProtoWireReader(options);
        while (r.TryReadTag(out var number, out var wire))
        {
            if (number == 7 && wire == WireType.Varint)
                result = r.ReadVarint() != 0;
            else
                r.Skip(wire, number);
        }

        return result;
    }

    private static string FirstString(ReadOnlySpan<byte> data)
    {
        var result = string.Empty;
        var r = new ProtoWireReader(data);
        while (r.TryReadTag(out var number, out var wire))
        {
            if (number == 1 && wire == WireType.LengthDelimited)
                result = Text(r.ReadLengthDelimited());
            else
                r.Skip(wire, number);
        }

        return result;
    }

    private static ProtoFieldDef Field(ReadOnlySpan<byte> data)
    {
        var name = string.Empty;
        string? typeName = null, jsonName = null;
        int fieldNumber = 0, label = 0, type = 0;
        int? oneof = null;
        bool? packed = null;
        var proto3Optional = false;
        var r = new ProtoWireReader(data);
        while (r.TryReadTag(out var number, out var wire))
        {
            switch (number, wire)
            {
                case (1, WireType.LengthDelimited): name = Text(r.ReadLengthDelimited()); break;
                case (3, WireType.Varint): fieldNumber = (int)r.ReadVarint(); break;
                case (4, WireType.Varint): label = (int)r.ReadVarint(); break;
                case (5, WireType.Varint): type = (int)r.ReadVarint(); break;
                case (6, WireType.LengthDelimited): typeName = Text(r.ReadLengthDelimited()); break;
                case (9, WireType.Varint): oneof = (int)r.ReadVarint(); break;
                case (10, WireType.LengthDelimited): jsonName = Text(r.ReadLengthDelimited()); break;
                case (8, WireType.LengthDelimited): packed = Packed(r.ReadLengthDelimited()); break;
                case (17, WireType.Varint): proto3Optional = r.ReadVarint() != 0; break;
                default: r.Skip(wire, number); break;
            }
        }

        if (type is < 1 or > 18)
            throw new ProtoWireException("Invalid field type");
        var fieldType = (ProtoFieldType)(type - 1);
        // Message and enum references stay unresolved, like the parser's output.
        ProtoFieldType? scalar = fieldType is ProtoFieldType.Message or ProtoFieldType.Enum ? null : fieldType;
        return new ProtoFieldDef(name, fieldNumber, label == 3, scalar, scalar is null or ProtoFieldType.Group ? typeName : null,
            oneof, jsonName, packed, proto3Optional);
    }

    private static bool? Packed(ReadOnlySpan<byte> options)
    {
        bool? result = null;
        var r = new ProtoWireReader(options);
        while (r.TryReadTag(out var number, out var wire))
        {
            if (number == 2 && wire == WireType.Varint)
                result = r.ReadVarint() != 0;
            else
                r.Skip(wire, number);
        }

        return result;
    }

    private static ProtoEnumDef Enum(ReadOnlySpan<byte> data)
    {
        var name = string.Empty;
        List<(string Name, int Number)> values = [];
        var r = new ProtoWireReader(data);
        while (r.TryReadTag(out var number, out var wire))
        {
            if (wire != WireType.LengthDelimited)
            {
                r.Skip(wire, number);
                continue;
            }

            var value = r.ReadLengthDelimited();
            if (number == 1)
                name = Text(value);
            else if (number == 2)
                values.Add(EnumValue(value));
        }

        return new ProtoEnumDef(name, values);
    }

    private static (string Name, int Number) EnumValue(ReadOnlySpan<byte> data)
    {
        var name = string.Empty;
        var value = 0;
        var r = new ProtoWireReader(data);
        while (r.TryReadTag(out var number, out var wire))
        {
            switch (number, wire)
            {
                case (1, WireType.LengthDelimited): name = Text(r.ReadLengthDelimited()); break;
                case (2, WireType.Varint): value = (int)r.ReadVarint(); break;
                default: r.Skip(wire, number); break;
            }
        }

        return (name, value);
    }

    private static ProtoServiceDef Service(ReadOnlySpan<byte> data)
    {
        var name = string.Empty;
        List<ProtoMethodDef> methods = [];
        var r = new ProtoWireReader(data);
        while (r.TryReadTag(out var number, out var wire))
        {
            if (wire != WireType.LengthDelimited)
            {
                r.Skip(wire, number);
                continue;
            }

            var value = r.ReadLengthDelimited();
            if (number == 1)
                name = Text(value);
            else if (number == 2)
                methods.Add(Method(value));
        }

        return new ProtoServiceDef(name, methods);
    }

    private static ProtoMethodDef Method(ReadOnlySpan<byte> data)
    {
        string name = string.Empty, input = string.Empty, output = string.Empty;
        bool client = false, server = false;
        var r = new ProtoWireReader(data);
        while (r.TryReadTag(out var number, out var wire))
        {
            switch (number, wire)
            {
                case (1, WireType.LengthDelimited): name = Text(r.ReadLengthDelimited()); break;
                case (2, WireType.LengthDelimited): input = Text(r.ReadLengthDelimited()); break;
                case (3, WireType.LengthDelimited): output = Text(r.ReadLengthDelimited()); break;
                case (5, WireType.Varint): client = r.ReadVarint() != 0; break;
                case (6, WireType.Varint): server = r.ReadVarint() != 0; break;
                default: r.Skip(wire, number); break;
            }
        }

        return new ProtoMethodDef(name, input, output, client, server);
    }
}
