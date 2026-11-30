using System.Text;
using System.Text.Json;
using Yaapic.Core.Grpc.Schema;

namespace Yaapic.Core.Grpc.Json;

/// <summary>Generates an example JSON object (ProtoJSON mapping) of a message type, to fill the gRPC composer.</summary>
public static class ProtoExampleGenerator
{
    private const int MaxDepth = 3;
    private const string Prefix = "google.protobuf.";

    /// <summary>Generates an indented example of <paramref name="type"/>.</summary>
    /// <param name="type">The message type.</param>
    /// <returns>The JSON text; every field holds its default, nesting stops at depth 3 and on recursion.</returns>
    public static string Generate(ProtoMessage type)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            WriteMessage(w, type, 0, []);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteMessage(Utf8JsonWriter w, ProtoMessage type, int depth, HashSet<string> path)
    {
        if (WriteWellKnown(w, type))
        {
            return;
        }

        w.WriteStartObject();
        if (depth < MaxDepth && path.Add(type.FullName))
        {
            var seenOneofs = new HashSet<int>();
            foreach (var field in type.Fields.OrderBy(f => f.Number))
            {
                if (field.Type == ProtoFieldType.Group || (field.OneofIndex is { } o && !seenOneofs.Add(o)))
                {
                    continue;
                }

                w.WritePropertyName(field.JsonName);
                WriteField(w, field, depth, path);
            }

            path.Remove(type.FullName);
        }

        w.WriteEndObject();
    }

    private static void WriteField(Utf8JsonWriter w, ProtoField field, int depth, HashSet<string> path)
    {
        if (field.IsMap)
        {
            w.WriteStartObject();
            w.WritePropertyName(field.MapKey.Type switch
            {
                ProtoFieldType.String => "key",
                ProtoFieldType.Bool => "false",
                _ => "0",
            });
            WriteValue(w, field.MapValue, depth, path);
            w.WriteEndObject();
        }
        else if (field.Repeated)
        {
            w.WriteStartArray();
            WriteValue(w, field, depth, path);
            w.WriteEndArray();
        }
        else
        {
            WriteValue(w, field, depth, path);
        }
    }

    private static void WriteValue(Utf8JsonWriter w, ProtoField field, int depth, HashSet<string> path)
    {
        switch (field.Type)
        {
            case ProtoFieldType.Message:
                WriteMessage(w, field.MessageType!, depth + 1, path);
                break;
            case ProtoFieldType.String or ProtoFieldType.Bytes:
                w.WriteStringValue("");
                break;
            case ProtoFieldType.Bool:
                w.WriteBooleanValue(false);
                break;
            case ProtoFieldType.Enum:
                w.WriteStringValue(field.EnumType!.Values.Count > 0 ? field.EnumType.Values[0].Name : "");
                break;
            case ProtoFieldType.Int64 or ProtoFieldType.UInt64 or ProtoFieldType.Fixed64 or ProtoFieldType.SFixed64
                or ProtoFieldType.SInt64:
                w.WriteStringValue("0");
                break;
            default:
                w.WriteNumberValue(0);
                break;
        }
    }

    private static bool WriteWellKnown(Utf8JsonWriter w, ProtoMessage type)
    {
        if (!type.FullName.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        switch (type.FullName[Prefix.Length..])
        {
            case "Timestamp": w.WriteStringValue("1970-01-01T00:00:00Z"); break;
            case "Duration": w.WriteStringValue("0s"); break;
            case "FieldMask": w.WriteStringValue(""); break;
            case "Value": w.WriteNullValue(); break;
            case "ListValue": w.WriteStartArray(); w.WriteEndArray(); break;
            case "Empty" or "Struct": w.WriteStartObject(); w.WriteEndObject(); break;
            case "Any":
                w.WriteStartObject();
                w.WriteString("@type", "");
                w.WriteString("value", "");
                w.WriteEndObject();
                break;
            case "DoubleValue" or "FloatValue" or "Int64Value" or "UInt64Value" or "Int32Value" or "UInt32Value" or "BoolValue"
                or "StringValue" or "BytesValue":
                WriteValue(w, type.FieldByNumber(1)!, 0, []);
                break;
            default: return false;
        }

        return true;
    }
}
