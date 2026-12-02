using System.Globalization;
using System.Text.Json;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Core.Grpc.Wire;
using Yaapic.Localization;

namespace Yaapic.Core.Grpc.Json;

/// <summary>The outcome of <see cref="ProtoJsonEncoder.Encode"/>.</summary>
/// <param name="Bytes">The protobuf bytes, or null on error.</param>
/// <param name="Error">The error message, with a JSON path where relevant, or null on success.</param>
public sealed record ProtoEncodeResult(byte[]? Bytes, string? Error);

/// <summary>Encodes a JSON message (ProtoJSON mapping) into protobuf wire bytes.</summary>
public static class ProtoJsonEncoder
{
    private static readonly JsonDocumentOptions Options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        MaxDepth = 100,
    };

    /// <summary>Encodes <paramref name="json"/> as a message of type <paramref name="type"/>.</summary>
    /// <param name="type">The message type.</param>
    /// <param name="json">The JSON text; blank means an empty message.</param>
    /// <returns>The bytes, or an error message.</returns>
    public static ProtoEncodeResult Encode(ProtoMessage type, string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new ProtoEncodeResult([], null);
        }

        try
        {
            using var doc = JsonDocument.Parse(json, Options);
            var writer = new ProtoWireWriter();
            WriteMessage(type, doc.RootElement, "$", writer);
            return new ProtoEncodeResult(writer.ToArray(), null);
        }
        catch (JsonException ex)
        {
            return new ProtoEncodeResult(null, Strings.GrpcJsonInvalidJson(ex.Message));
        }
        catch (WellKnownJsonException ex)
        {
            return new ProtoEncodeResult(null, ex.Message);
        }
        catch (EncodeException ex)
        {
            return new ProtoEncodeResult(null, ex.Message);
        }
    }

    private sealed class EncodeException(string message) : Exception(message);

    private static string Describe(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.Object => "object",
        JsonValueKind.Array => "array",
        _ => el.GetRawText(),
    };

    private static EncodeException Expected(string path, string expected, JsonElement found) =>
        new(Strings.GrpcJsonExpected(path, expected, Describe(found)));

    private static void WriteMessage(ProtoMessage type, JsonElement obj, string path, ProtoWireWriter w)
    {
        if (WellKnownJson.Handles(type))
        {
            WellKnownJson.Encode(type, obj, path, w);
            return;
        }

        if (WellKnownJson.IsWrapper(type))
        {
            var value = type.FieldByNumber(1)!;
            if (!IsDefault(value, obj, path))
            {
                WriteSingle(value, obj, path, w);
            }

            return;
        }

        if (obj.ValueKind != JsonValueKind.Object)
        {
            throw Expected(path, "object", obj);
        }

        var present = new SortedDictionary<int, (ProtoField Field, JsonElement Value, string Path)>();
        var oneofs = new Dictionary<int, ProtoField>();
        foreach (var member in obj.EnumerateObject())
        {
            var memberPath = path + "." + member.Name;
            var field = type.FieldByName(member.Name) ?? throw new EncodeException(Strings.GrpcJsonUnknownField(memberPath));
            if (member.Value.ValueKind == JsonValueKind.Null && !(field.MessageType is { } nullable && WellKnownJson.AcceptsNull(nullable)))
            {
                continue;
            }

            if (field.OneofIndex is { } index)
            {
                if (oneofs.TryGetValue(index, out var other) && other.Number != field.Number)
                {
                    throw new EncodeException(Strings.GrpcJsonSameOneof(other.Name, field.Name));
                }

                oneofs[index] = field;
            }

            present[field.Number] = (field, member.Value, memberPath);
        }

        foreach (var (field, value, fieldPath) in present.Values)
        {
            WriteField(field, value, fieldPath, w);
        }
    }

    private static void WriteField(ProtoField field, JsonElement el, string path, ProtoWireWriter w)
    {
        if (field.Type == ProtoFieldType.Group)
        {
            throw new EncodeException(Strings.GrpcJsonGroupUnsupported);
        }

        if (field.IsMap)
        {
            WriteMap(field, el, path, w);
        }
        else if (field.Repeated)
        {
            WriteRepeated(field, el, path, w);
        }
        else if (field.HasPresence || field.Type == ProtoFieldType.Message || !IsDefault(field, el, path))
        {
            WriteSingle(field, el, path, w);
        }
    }

    // A proto3 field without presence is omitted when its value is the default; every default encodes to zero bytes only
    // (negative zero does not, which matches the protobuf rule).
    private static bool IsDefault(ProtoField field, JsonElement el, string path)
    {
        var scratch = new ProtoWireWriter();
        WriteValue(scratch, field, el, path);
        return scratch.ToArray().All(b => b == 0);
    }

    private static void WriteMap(ProtoField map, JsonElement el, string path, ProtoWireWriter w)
    {
        if (el.ValueKind != JsonValueKind.Object)
        {
            throw Expected(path, "object", el);
        }

        var (key, value) = (map.MapKey, map.MapValue);
        foreach (var entry in el.EnumerateObject())
        {
            var entryPath = path + "." + entry.Name;
            w.WriteTag(map.Number, WireType.LengthDelimited);
            var nested = w.BeginLengthDelimited();
            WriteSingle(key, KeyElement(key, entry.Name, entryPath), entryPath, nested);
            WriteSingle(value, entry.Value, entryPath, nested);
            nested.EndLengthDelimited();
        }
    }

    private static JsonElement KeyElement(ProtoField key, string name, string path)
    {
        var text = key.Type == ProtoFieldType.Bool
            ? name is "true" or "false" ? name : throw Expected(path, "bool", Quoted(name))
            : "\"" + JsonEncodedText.Encode(name) + "\"";
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }

    private static JsonElement Quoted(string text)
    {
        using var doc = JsonDocument.Parse("\"" + JsonEncodedText.Encode(text) + "\"");
        return doc.RootElement.Clone();
    }

    private static void WriteRepeated(ProtoField field, JsonElement el, string path, ProtoWireWriter w)
    {
        if (el.ValueKind != JsonValueKind.Array)
        {
            throw Expected(path, "array", el);
        }

        var items = el.EnumerateArray().ToList();
        if (field.Packed && field.Type is not (ProtoFieldType.String or ProtoFieldType.Bytes or ProtoFieldType.Message))
        {
            if (items.Count == 0)
            {
                return;
            }

            w.WriteTag(field.Number, WireType.LengthDelimited);
            var packed = w.BeginLengthDelimited();
            for (var i = 0; i < items.Count; i++)
            {
                WriteValue(packed, field, items[i], $"{path}[{i}]");
            }

            packed.EndLengthDelimited();
            return;
        }

        for (var i = 0; i < items.Count; i++)
        {
            WriteSingle(field, items[i], $"{path}[{i}]", w);
        }
    }

    private static WireType WireTypeOf(ProtoFieldType type) => type switch
    {
        ProtoFieldType.Fixed32 or ProtoFieldType.SFixed32 or ProtoFieldType.Float => WireType.Fixed32,
        ProtoFieldType.Fixed64 or ProtoFieldType.SFixed64 or ProtoFieldType.Double => WireType.Fixed64,
        ProtoFieldType.String or ProtoFieldType.Bytes or ProtoFieldType.Message => WireType.LengthDelimited,
        _ => WireType.Varint,
    };

    private static void WriteSingle(ProtoField field, JsonElement el, string path, ProtoWireWriter w)
    {
        w.WriteTag(field.Number, WireTypeOf(field.Type));
        if (field.Type == ProtoFieldType.Message)
        {
            var nested = w.BeginLengthDelimited();
            WriteMessage(field.MessageType!, el, path, nested);
            nested.EndLengthDelimited();
            return;
        }

        WriteValue(w, field, el, path);
    }

    private static void WriteValue(ProtoWireWriter w, ProtoField field, JsonElement el, string path)
    {
        switch (field.Type)
        {
            case ProtoFieldType.Int32:
                w.WriteVarint((ulong)(long)Integer(el, path, field.Type, int.MinValue, int.MaxValue));
                break;
            case ProtoFieldType.SInt32:
                w.WriteVarint(ProtoWireWriter.EncodeZigZag32((int)Integer(el, path, field.Type, int.MinValue, int.MaxValue)));
                break;
            case ProtoFieldType.SFixed32:
                w.WriteFixed32((uint)(int)Integer(el, path, field.Type, int.MinValue, int.MaxValue));
                break;
            case ProtoFieldType.UInt32:
                w.WriteVarint((ulong)Integer(el, path, field.Type, 0, uint.MaxValue));
                break;
            case ProtoFieldType.Fixed32:
                w.WriteFixed32((uint)Integer(el, path, field.Type, 0, uint.MaxValue));
                break;
            case ProtoFieldType.Int64:
                w.WriteVarint((ulong)(long)Integer(el, path, field.Type, long.MinValue, long.MaxValue));
                break;
            case ProtoFieldType.SInt64:
                w.WriteVarint(ProtoWireWriter.EncodeZigZag64((long)Integer(el, path, field.Type, long.MinValue, long.MaxValue)));
                break;
            case ProtoFieldType.SFixed64:
                w.WriteFixed64((ulong)(long)Integer(el, path, field.Type, long.MinValue, long.MaxValue));
                break;
            case ProtoFieldType.UInt64:
                w.WriteVarint((ulong)Integer(el, path, field.Type, 0, ulong.MaxValue));
                break;
            case ProtoFieldType.Fixed64:
                w.WriteFixed64((ulong)Integer(el, path, field.Type, 0, ulong.MaxValue));
                break;
            case ProtoFieldType.Bool:
                w.WriteVarint(el.ValueKind switch
                {
                    JsonValueKind.True => 1UL,
                    JsonValueKind.False => 0UL,
                    _ => throw Expected(path, "bool", el),
                });
                break;
            case ProtoFieldType.Float:
                w.WriteFixed32(BitConverter.SingleToUInt32Bits(Float(el, path)));
                break;
            case ProtoFieldType.Double:
                w.WriteFixed64(BitConverter.DoubleToUInt64Bits(Double(el, path, "double")));
                break;
            case ProtoFieldType.String:
                w.WriteString(el.ValueKind == JsonValueKind.String ? el.GetString()! : throw Expected(path, "string", el));
                break;
            case ProtoFieldType.Bytes:
                w.WriteBytes(Base64(el, path));
                break;
            case ProtoFieldType.Enum:
                w.WriteVarint((ulong)(long)EnumNumber(field.EnumType!, el, path));
                break;
            default:
                throw new EncodeException(Strings.GrpcJsonGroupUnsupported);
        }
    }

    private static Int128 Integer(JsonElement el, string path, ProtoFieldType type, Int128 min, Int128 max)
    {
        var parsed = el.ValueKind switch
        {
            JsonValueKind.Number => Int128.TryParse(el.GetRawText(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)
                ? (Int128?)n
                : null,
            JsonValueKind.String => Int128.TryParse(el.GetString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var s)
                ? (Int128?)s
                : null,
            _ => null,
        };
        return parsed is { } v && v >= min && v <= max
            ? v
            : throw Expected(path, type.ToString().ToLowerInvariant(), el);
    }

    private static double Double(JsonElement el, string path, string expected) =>
        el.ValueKind switch
        {
            JsonValueKind.Number when el.TryGetDouble(out var d) => d,
            JsonValueKind.String when double.TryParse(el.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) => d,
            _ => throw Expected(path, expected, el),
        };

    private static float Float(JsonElement el, string path)
    {
        var d = Double(el, path, "float");
        return double.IsFinite(d) && Math.Abs(d) > float.MaxValue ? throw Expected(path, "float", el) : (float)d;
    }

    internal static byte[] Base64(JsonElement el, string path)
    {
        if (el.ValueKind == JsonValueKind.String)
        {
            var text = el.GetString()!.TrimEnd('=').Replace('-', '+').Replace('_', '/');
            if (text.Length % 4 != 1)
            {
                text = text.PadRight(text.Length + ((4 - text.Length % 4) % 4), '=');
                var buffer = new byte[text.Length];
                if (Convert.TryFromBase64String(text, buffer, out var written))
                {
                    return buffer[..written];
                }
            }
        }

        throw Expected(path, "base64 bytes", el);
    }

    private static int EnumNumber(ProtoEnum type, JsonElement el, string path)
    {
        if (el.ValueKind == JsonValueKind.String)
        {
            foreach (var (name, number) in type.Values)
            {
                if (name == el.GetString())
                {
                    return number;
                }
            }

            throw Expected(path, "enum " + type.FullName, el);
        }

        return (int)Integer(el, path, ProtoFieldType.Int32, int.MinValue, int.MaxValue);
    }
}
