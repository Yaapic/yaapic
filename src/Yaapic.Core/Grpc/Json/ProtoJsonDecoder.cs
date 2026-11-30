using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Core.Grpc.Wire;
using Yaapic.Localization;

namespace Yaapic.Core.Grpc.Json;

/// <summary>The outcome of <see cref="ProtoJsonDecoder.Decode"/>.</summary>
/// <param name="Json">The indented JSON, or null on error.</param>
/// <param name="Error">The error message, or null on success.</param>
public sealed record ProtoDecodeResult(string? Json, string? Error);

/// <summary>Decodes protobuf wire bytes of a known message type into indented JSON (ProtoJSON mapping).</summary>
public static class ProtoJsonDecoder
{
    private const int MaxDepth = 100;

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Decodes <paramref name="bytes"/> as a message of type <paramref name="type"/>.</summary>
    /// <param name="type">The message type.</param>
    /// <param name="bytes">The protobuf bytes.</param>
    /// <returns>The JSON, or an error message.</returns>
    public static ProtoDecodeResult Decode(ProtoMessage type, ReadOnlySpan<byte> bytes)
    {
        try
        {
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, WriterOptions))
            {
                WriteMessage(writer, type, bytes, 0);
            }

            return new ProtoDecodeResult(Encoding.UTF8.GetString(stream.ToArray()), null);
        }
        catch (ProtoWireException ex)
        {
            return new ProtoDecodeResult(null, ex.Message);
        }
        catch (WellKnownJsonException ex)
        {
            return new ProtoDecodeResult(null, ex.Message);
        }
        catch (DecodeException ex)
        {
            return new ProtoDecodeResult(null, ex.Message);
        }
    }

    private sealed class DecodeException(string message) : Exception(message);

    private sealed record Item(ulong Bits, byte[]? Data);

    private static bool IsPackable(ProtoFieldType type) =>
        type is not (ProtoFieldType.String or ProtoFieldType.Bytes or ProtoFieldType.Message or ProtoFieldType.Group);

    private static WireType WireTypeOf(ProtoFieldType type) => type switch
    {
        ProtoFieldType.Fixed32 or ProtoFieldType.SFixed32 or ProtoFieldType.Float => WireType.Fixed32,
        ProtoFieldType.Fixed64 or ProtoFieldType.SFixed64 or ProtoFieldType.Double => WireType.Fixed64,
        ProtoFieldType.String or ProtoFieldType.Bytes or ProtoFieldType.Message => WireType.LengthDelimited,
        _ => WireType.Varint,
    };

    private static Dictionary<int, List<Item>> Parse(ProtoMessage type, ReadOnlySpan<byte> bytes)
    {
        var result = new Dictionary<int, List<Item>>();
        var reader = new ProtoWireReader(bytes);
        while (reader.TryReadTag(out var number, out var wire))
        {
            var field = type.FieldByNumber(number);
            if (field is null || field.Type == ProtoFieldType.Group)
            {
                reader.Skip(wire, number);
                continue;
            }

            var packed = wire == WireType.LengthDelimited && field.Repeated && IsPackable(field.Type);
            if (wire != WireTypeOf(field.Type) && !packed)
            {
                throw new DecodeException(Strings.GrpcJsonWireType(field.Name, ((int)wire).ToString(CultureInfo.InvariantCulture)));
            }

            var item = wire switch
            {
                WireType.Varint => new Item(reader.ReadVarint(), null),
                WireType.Fixed32 => new Item(reader.ReadFixed32(), null),
                WireType.Fixed64 => new Item(reader.ReadFixed64(), null),
                _ => new Item(0, reader.ReadLengthDelimited().ToArray()),
            };
            if (!result.TryGetValue(number, out var list))
            {
                result[number] = list = [];
            }

            if (packed)
            {
                list.AddRange(Unpack(field.Type, item.Data!));
            }
            else
            {
                list.Add(item);
            }
        }

        return result;
    }

    private static List<Item> Unpack(ProtoFieldType type, byte[] data)
    {
        var items = new List<Item>();
        var reader = new ProtoWireReader(data);
        var wire = WireTypeOf(type);
        while (!reader.IsAtEnd)
        {
            items.Add(new Item(wire switch
            {
                WireType.Fixed32 => reader.ReadFixed32(),
                WireType.Fixed64 => reader.ReadFixed64(),
                _ => reader.ReadVarint(),
            }, null));
        }

        return items;
    }

    private static void WriteMessage(Utf8JsonWriter w, ProtoMessage type, ReadOnlySpan<byte> bytes, int depth)
    {
        if (depth > MaxDepth)
        {
            throw new DecodeException(Strings.GrpcJsonTooDeep);
        }

        if (WellKnownJson.Handles(type))
        {
            WellKnownJson.Decode(w, type, bytes, depth);
            return;
        }

        var present = Parse(type, bytes);
        if (WellKnownJson.IsWrapper(type))
        {
            present.TryGetValue(1, out var wrapped);
            WriteSingular(w, type.FieldByNumber(1)!, wrapped, depth);
            return;
        }

        w.WriteStartObject();
        foreach (var field in type.Fields.Where(f => f.Type != ProtoFieldType.Group).OrderBy(f => f.Number))
        {
            present.TryGetValue(field.Number, out var items);
            if (field.IsMap)
            {
                w.WritePropertyName(field.JsonName);
                WriteMap(w, field, items, depth);
            }
            else if (field.Repeated)
            {
                w.WriteStartArray(field.JsonName);
                foreach (var item in items ?? [])
                {
                    WriteItem(w, field, item, depth);
                }

                w.WriteEndArray();
            }
            else if (items is not null || (!field.HasPresence && field.Type != ProtoFieldType.Message))
            {
                w.WritePropertyName(field.JsonName);
                WriteSingular(w, field, items, depth);
            }
        }

        w.WriteEndObject();
    }

    private static void WriteMap(Utf8JsonWriter w, ProtoField map, List<Item>? items, int depth)
    {
        var entries = new Dictionary<string, List<Item>?>();
        foreach (var item in items ?? [])
        {
            var entry = Parse(map.MessageType!, item.Data!);
            entry.TryGetValue(1, out var key);
            entry.TryGetValue(2, out var value);
            entries[Text(map.MapKey, key?[^1])] = value;
        }

        w.WriteStartObject();
        foreach (var (key, value) in entries)
        {
            w.WritePropertyName(key);
            WriteSingular(w, map.MapValue, value, depth);
        }

        w.WriteEndObject();
    }

    // Integer, bool or string text: map keys and 64-bit integers (JSON strings).
    private static string Text(ProtoField field, Item? item)
    {
        var bits = item?.Bits ?? 0;
        return field.Type switch
        {
            ProtoFieldType.String => Encoding.UTF8.GetString(item?.Data ?? []),
            ProtoFieldType.Bool => bits != 0 ? "true" : "false",
            ProtoFieldType.Int32 => ((int)(long)bits).ToString(CultureInfo.InvariantCulture),
            ProtoFieldType.SInt32 => ProtoWireReader.DecodeZigZag32((uint)bits).ToString(CultureInfo.InvariantCulture),
            ProtoFieldType.SFixed32 => ((int)(uint)bits).ToString(CultureInfo.InvariantCulture),
            ProtoFieldType.UInt32 or ProtoFieldType.Fixed32 => ((uint)bits).ToString(CultureInfo.InvariantCulture),
            ProtoFieldType.SInt64 => ProtoWireReader.DecodeZigZag64(bits).ToString(CultureInfo.InvariantCulture),
            ProtoFieldType.Int64 or ProtoFieldType.SFixed64 => ((long)bits).ToString(CultureInfo.InvariantCulture),
            _ => bits.ToString(CultureInfo.InvariantCulture),
        };
    }

    // Last occurrence wins, except messages: concatenated wire bytes merge as protobuf does.
    private static void WriteSingular(Utf8JsonWriter w, ProtoField field, List<Item>? items, int depth)
    {
        if (field.Type == ProtoFieldType.Message)
        {
            var merged = (items ?? []).SelectMany(i => i.Data!).ToArray();
            WriteMessage(w, field.MessageType!, merged, depth + 1);
            return;
        }

        WriteItem(w, field, items is { Count: > 0 } ? items[^1] : new Item(0, null), depth);
    }

    private static void WriteItem(Utf8JsonWriter w, ProtoField field, Item item, int depth)
    {
        var bits = item.Bits;
        switch (field.Type)
        {
            case ProtoFieldType.Message:
                WriteMessage(w, field.MessageType!, item.Data!, depth + 1);
                break;
            case ProtoFieldType.String:
                w.WriteStringValue(Encoding.UTF8.GetString(item.Data ?? []));
                break;
            case ProtoFieldType.Bytes:
                w.WriteStringValue(Convert.ToBase64String(item.Data ?? []));
                break;
            case ProtoFieldType.Bool:
                w.WriteBooleanValue(bits != 0);
                break;
            case ProtoFieldType.Int32:
                w.WriteNumberValue((int)(long)bits);
                break;
            case ProtoFieldType.SInt32:
                w.WriteNumberValue(ProtoWireReader.DecodeZigZag32((uint)bits));
                break;
            case ProtoFieldType.SFixed32:
                w.WriteNumberValue((int)(uint)bits);
                break;
            case ProtoFieldType.UInt32 or ProtoFieldType.Fixed32:
                w.WriteNumberValue((uint)bits);
                break;
            case ProtoFieldType.Float:
                var single = BitConverter.UInt32BitsToSingle((uint)bits);
                if (float.IsFinite(single))
                {
                    w.WriteNumberValue(single);
                }
                else
                {
                    WriteNonFinite(w, single);
                }

                break;
            case ProtoFieldType.Double:
                var number = BitConverter.UInt64BitsToDouble(bits);
                if (double.IsFinite(number))
                {
                    w.WriteNumberValue(number);
                }
                else
                {
                    WriteNonFinite(w, number);
                }

                break;
            case ProtoFieldType.Enum:
                WriteEnum(w, field.EnumType!, (int)(long)bits);
                break;
            default:
                w.WriteStringValue(Text(field, item));
                break;
        }
    }

    private static void WriteNonFinite<T>(Utf8JsonWriter w, T value) where T : IFloatingPointIeee754<T> =>
        w.WriteStringValue(T.IsNaN(value) ? "NaN" : T.IsNegative(value) ? "-Infinity" : "Infinity");

    private static void WriteEnum(Utf8JsonWriter w, ProtoEnum type, int number)
    {
        foreach (var (name, value) in type.Values)
        {
            if (value == number)
            {
                w.WriteStringValue(name);
                return;
            }
        }

        w.WriteNumberValue(number);
    }
}
