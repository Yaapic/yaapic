using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Core.Grpc.Wire;
using Yaapic.Localization;

namespace Yaapic.Core.Grpc.Json;

/// <summary>A well-known type value that cannot be mapped; the message already carries the JSON path where relevant.</summary>
internal sealed class WellKnownJsonException(string message) : Exception(message);

/// <summary>The special JSON forms of the protobuf well-known types (ADR 0027), except the wrappers handled by the codecs.</summary>
internal static partial class WellKnownJson
{
    private const long MaxTimestampSeconds = 253402300799;
    private const long MinTimestampSeconds = -62135596800;
    private const long MaxDurationSeconds = 315576000000;
    private const string Prefix = "google.protobuf.";

    [GeneratedRegex(@"^(\d{4})-(\d{2})-(\d{2})[Tt](\d{2}):(\d{2}):(\d{2})(?:\.(\d{1,9}))?([Zz]|[+-]\d{2}:\d{2})$")]
    private static partial Regex TimestampPattern();

    [GeneratedRegex(@"^(-?)(\d+)(?:\.(\d{1,9}))?s$")]
    private static partial Regex DurationPattern();

    /// <summary>Whether the type is a wrapper (<c>DoubleValue</c>, <c>StringValue</c>, ...).</summary>
    public static bool IsWrapper(ProtoMessage type) =>
        type.FullName is Prefix + "DoubleValue" or Prefix + "FloatValue" or Prefix + "Int64Value" or Prefix + "UInt64Value"
            or Prefix + "Int32Value" or Prefix + "UInt32Value" or Prefix + "BoolValue" or Prefix + "StringValue" or Prefix + "BytesValue";

    /// <summary>Whether the type has a special JSON form handled by this class.</summary>
    public static bool Handles(ProtoMessage type) =>
        type.FullName is Prefix + "Timestamp" or Prefix + "Duration" or Prefix + "Empty" or Prefix + "Struct" or Prefix + "Value"
            or Prefix + "ListValue" or Prefix + "FieldMask" or Prefix + "Any";

    /// <summary>Whether a JSON null is a meaningful value of the type (<c>google.protobuf.Value</c>).</summary>
    public static bool AcceptsNull(ProtoMessage type) => type.FullName == Prefix + "Value";

    private static WellKnownJsonException Invalid(string path, string expected, JsonElement found) =>
        new(Strings.GrpcJsonExpected(path, expected, found.ValueKind is JsonValueKind.Object or JsonValueKind.Array
            ? found.ValueKind.ToString().ToLowerInvariant()
            : found.GetRawText()));

    // ---- JSON -> wire (message body, without the enclosing tag) ----

    /// <summary>Writes the body of <paramref name="type"/> from its special JSON form.</summary>
    public static void Encode(ProtoMessage type, JsonElement el, string path, ProtoWireWriter w)
    {
        switch (type.FullName[Prefix.Length..])
        {
            case "Timestamp":
                EncodeTimestamp(el, path, w);
                break;
            case "Duration":
                EncodeDuration(el, path, w);
                break;
            case "Empty":
                if (el.ValueKind != JsonValueKind.Object)
                {
                    throw Invalid(path, "object", el);
                }

                foreach (var member in el.EnumerateObject())
                {
                    throw new WellKnownJsonException(Strings.GrpcJsonUnknownField(path + "." + member.Name));
                }

                break;
            case "Struct":
                EncodeStruct(el, path, w);
                break;
            case "ListValue":
                EncodeList(el, path, w);
                break;
            case "Value":
                EncodeValue(el, w);
                break;
            case "FieldMask":
                EncodeMask(el, path, w);
                break;
            default:
                EncodeAny(el, path, w);
                break;
        }
    }

    private static void EncodeTimestamp(JsonElement el, string path, ProtoWireWriter w)
    {
        const string Expected = "an RFC 3339 timestamp";
        var m = el.ValueKind == JsonValueKind.String ? TimestampPattern().Match(el.GetString()!) : Match.Empty;
        if (!m.Success)
        {
            throw Invalid(path, Expected, el);
        }

        int N(int i) => int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
        DateTime local;
        try
        {
            local = new DateTime(N(1), N(2), N(3), N(4), N(5), N(6), DateTimeKind.Utc);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw Invalid(path, Expected, el);
        }

        var offset = m.Groups[8].Value;
        var offsetSeconds = offset is "Z" or "z"
            ? 0
            : (offset[0] == '-' ? -1 : 1) * (int.Parse(offset[1..3], CultureInfo.InvariantCulture) * 3600
                + int.Parse(offset[4..6], CultureInfo.InvariantCulture) * 60);
        var seconds = (local - DateTime.UnixEpoch).Ticks / TimeSpan.TicksPerSecond - offsetSeconds;
        if (seconds is < MinTimestampSeconds or > MaxTimestampSeconds)
        {
            throw Invalid(path, Expected, el);
        }

        WriteSecondsNanos(w, seconds, Nanos(m.Groups[7].Value));
    }

    private static int Nanos(string fraction) =>
        fraction.Length == 0 ? 0 : int.Parse(fraction.PadRight(9, '0'), CultureInfo.InvariantCulture);

    private static void WriteSecondsNanos(ProtoWireWriter w, long seconds, int nanos)
    {
        if (seconds != 0)
        {
            w.WriteTag(1, WireType.Varint);
            w.WriteVarint((ulong)seconds);
        }

        if (nanos != 0)
        {
            w.WriteTag(2, WireType.Varint);
            w.WriteVarint((ulong)(long)nanos);
        }
    }

    private static void EncodeDuration(JsonElement el, string path, ProtoWireWriter w)
    {
        const string Expected = "a duration such as \"1.5s\"";
        var m = el.ValueKind == JsonValueKind.String ? DurationPattern().Match(el.GetString()!) : Match.Empty;
        if (!m.Success || !long.TryParse(m.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            || seconds > MaxDurationSeconds)
        {
            throw Invalid(path, Expected, el);
        }

        var sign = m.Groups[1].Value == "-" ? -1 : 1;
        WriteSecondsNanos(w, seconds * sign, Nanos(m.Groups[3].Value) * sign);
    }

    private static void EncodeStruct(JsonElement el, string path, ProtoWireWriter w)
    {
        if (el.ValueKind != JsonValueKind.Object)
        {
            throw Invalid(path, "object", el);
        }

        foreach (var property in el.EnumerateObject())
        {
            w.WriteTag(1, WireType.LengthDelimited);
            var entry = w.BeginLengthDelimited();
            entry.WriteTag(1, WireType.LengthDelimited);
            entry.WriteString(property.Name);
            entry.WriteTag(2, WireType.LengthDelimited);
            var value = entry.BeginLengthDelimited();
            EncodeValue(property.Value, value);
            value.EndLengthDelimited();
            entry.EndLengthDelimited();
        }
    }

    private static void EncodeList(JsonElement el, string path, ProtoWireWriter w)
    {
        if (el.ValueKind != JsonValueKind.Array)
        {
            throw Invalid(path, "array", el);
        }

        foreach (var item in el.EnumerateArray())
        {
            w.WriteTag(1, WireType.LengthDelimited);
            var value = w.BeginLengthDelimited();
            EncodeValue(item, value);
            value.EndLengthDelimited();
        }
    }

    private static void EncodeValue(JsonElement el, ProtoWireWriter w)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Number:
                w.WriteTag(2, WireType.Fixed64);
                w.WriteFixed64(BitConverter.DoubleToUInt64Bits(el.GetDouble()));
                break;
            case JsonValueKind.String:
                w.WriteTag(3, WireType.LengthDelimited);
                w.WriteString(el.GetString()!);
                break;
            case JsonValueKind.True or JsonValueKind.False:
                w.WriteTag(4, WireType.Varint);
                w.WriteVarint(el.ValueKind == JsonValueKind.True ? 1UL : 0UL);
                break;
            case JsonValueKind.Object:
                w.WriteTag(5, WireType.LengthDelimited);
                var s = w.BeginLengthDelimited();
                EncodeStruct(el, "", s);
                s.EndLengthDelimited();
                break;
            case JsonValueKind.Array:
                w.WriteTag(6, WireType.LengthDelimited);
                var l = w.BeginLengthDelimited();
                EncodeList(el, "", l);
                l.EndLengthDelimited();
                break;
            default:
                w.WriteTag(1, WireType.Varint);
                w.WriteVarint(0);
                break;
        }
    }

    private static void EncodeMask(JsonElement el, string path, ProtoWireWriter w)
    {
        if (el.ValueKind != JsonValueKind.String)
        {
            throw Invalid(path, "a comma-separated field mask", el);
        }

        foreach (var part in el.GetString()!.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Contains('_'))
            {
                throw Invalid(path, "lowerCamelCase field mask paths", el);
            }

            w.WriteTag(1, WireType.LengthDelimited);
            w.WriteString(string.Concat(part.Select(c => char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : c.ToString())));
        }
    }

    private static void EncodeAny(JsonElement el, string path, ProtoWireWriter w)
    {
        if (el.ValueKind != JsonValueKind.Object)
        {
            throw Invalid(path, "object", el);
        }

        string? typeUrl = null;
        byte[] value = [];
        foreach (var member in el.EnumerateObject())
        {
            var memberPath = path + "." + member.Name;
            switch (member.Name)
            {
                case "@type":
                    typeUrl = member.Value.ValueKind == JsonValueKind.String ? member.Value.GetString() : throw Invalid(memberPath, "a type URL", member.Value);
                    break;
                case "value":
                    value = ProtoJsonEncoder.Base64(member.Value, memberPath);
                    break;
                default:
                    throw new WellKnownJsonException(Strings.GrpcJsonUnknownField(memberPath));
            }
        }

        if (typeUrl is null)
        {
            throw new WellKnownJsonException(Strings.GrpcJsonExpected(path + ".@type", "a type URL", "nothing"));
        }

        w.WriteTag(1, WireType.LengthDelimited);
        w.WriteString(typeUrl);
        if (value.Length > 0)
        {
            w.WriteTag(2, WireType.LengthDelimited);
            w.WriteBytes(value);
        }
    }

    // ---- wire -> JSON ----

    /// <summary>Writes the special JSON form of the message <paramref name="bytes"/> of <paramref name="type"/>.</summary>
    public static void Decode(Utf8JsonWriter w, ProtoMessage type, ReadOnlySpan<byte> bytes, int depth)
    {
        switch (type.FullName[Prefix.Length..])
        {
            case "Timestamp":
                DecodeTimestamp(w, bytes);
                break;
            case "Duration":
                DecodeDuration(w, bytes);
                break;
            case "Empty":
                w.WriteStartObject();
                w.WriteEndObject();
                break;
            case "Struct":
                DecodeStruct(w, bytes, depth);
                break;
            case "ListValue":
                DecodeList(w, bytes, depth);
                break;
            case "Value":
                DecodeValue(w, bytes, depth);
                break;
            case "FieldMask":
                DecodeMask(w, bytes);
                break;
            default:
                DecodeAny(w, bytes);
                break;
        }
    }

    private static (long Seconds, int Nanos) ReadSecondsNanos(ReadOnlySpan<byte> bytes)
    {
        long seconds = 0;
        var nanos = 0;
        var reader = new ProtoWireReader(bytes);
        while (reader.TryReadTag(out var number, out var wire))
        {
            if (wire == WireType.Varint && number == 1)
            {
                seconds = (long)reader.ReadVarint();
            }
            else if (wire == WireType.Varint && number == 2)
            {
                nanos = (int)(long)reader.ReadVarint();
            }
            else
            {
                reader.Skip(wire, number);
            }
        }

        return (seconds, nanos);
    }

    private static string Fraction(int nanos) => nanos switch
    {
        0 => "",
        _ when nanos % 1_000_000 == 0 => "." + (nanos / 1_000_000).ToString("D3", CultureInfo.InvariantCulture),
        _ when nanos % 1000 == 0 => "." + (nanos / 1000).ToString("D6", CultureInfo.InvariantCulture),
        _ => "." + nanos.ToString("D9", CultureInfo.InvariantCulture),
    };

    private static void DecodeTimestamp(Utf8JsonWriter w, ReadOnlySpan<byte> bytes)
    {
        var (seconds, nanos) = ReadSecondsNanos(bytes);
        if (seconds is < MinTimestampSeconds or > MaxTimestampSeconds || nanos is < 0 or > 999_999_999)
        {
            throw new WellKnownJsonException(Strings.GrpcJsonOutOfRange(Prefix + "Timestamp"));
        }

        var time = DateTime.UnixEpoch.AddTicks(seconds * TimeSpan.TicksPerSecond);
        w.WriteStringValue(time.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + Fraction(nanos) + "Z");
    }

    private static void DecodeDuration(Utf8JsonWriter w, ReadOnlySpan<byte> bytes)
    {
        var (seconds, nanos) = ReadSecondsNanos(bytes);
        if (Math.Abs(seconds) > MaxDurationSeconds || Math.Abs(nanos) > 999_999_999 || (seconds != 0 && nanos != 0 && (seconds < 0) != (nanos < 0)))
        {
            throw new WellKnownJsonException(Strings.GrpcJsonOutOfRange(Prefix + "Duration"));
        }

        var negative = seconds < 0 || nanos < 0;
        w.WriteStringValue((negative ? "-" : "") + Math.Abs(seconds).ToString(CultureInfo.InvariantCulture) + Fraction(Math.Abs(nanos)) + "s");
    }

    private static void CheckDepth(int depth)
    {
        if (depth > 100)
        {
            throw new WellKnownJsonException(Strings.GrpcJsonTooDeep);
        }
    }

    private static void DecodeStruct(Utf8JsonWriter w, ReadOnlySpan<byte> bytes, int depth)
    {
        CheckDepth(depth);
        w.WriteStartObject();
        var reader = new ProtoWireReader(bytes);
        while (reader.TryReadTag(out var number, out var wire))
        {
            if (number != 1 || wire != WireType.LengthDelimited)
            {
                reader.Skip(wire, number);
                continue;
            }

            var key = "";
            ReadOnlySpan<byte> value = default;
            var entry = new ProtoWireReader(reader.ReadLengthDelimited());
            while (entry.TryReadTag(out var n, out var t))
            {
                if (n == 1 && t == WireType.LengthDelimited)
                {
                    key = Encoding.UTF8.GetString(entry.ReadLengthDelimited());
                }
                else if (n == 2 && t == WireType.LengthDelimited)
                {
                    value = entry.ReadLengthDelimited();
                }
                else
                {
                    entry.Skip(t, n);
                }
            }

            w.WritePropertyName(key);
            DecodeValue(w, value, depth + 1);
        }

        w.WriteEndObject();
    }

    private static void DecodeList(Utf8JsonWriter w, ReadOnlySpan<byte> bytes, int depth)
    {
        CheckDepth(depth);
        w.WriteStartArray();
        var reader = new ProtoWireReader(bytes);
        while (reader.TryReadTag(out var number, out var wire))
        {
            if (number == 1 && wire == WireType.LengthDelimited)
            {
                DecodeValue(w, reader.ReadLengthDelimited(), depth + 1);
            }
            else
            {
                reader.Skip(wire, number);
            }
        }

        w.WriteEndArray();
    }

    private static void DecodeValue(Utf8JsonWriter w, ReadOnlySpan<byte> bytes, int depth)
    {
        // The last field present wins (oneof); an empty Value is null.
        var reader = new ProtoWireReader(bytes);
        var kind = 1;
        ulong bits = 0;
        ReadOnlySpan<byte> data = default;
        while (reader.TryReadTag(out var number, out var wire))
        {
            if (number is 1 or 4 && wire == WireType.Varint)
            {
                (kind, bits) = (number, reader.ReadVarint());
            }
            else if (number == 2 && wire == WireType.Fixed64)
            {
                (kind, bits) = (2, reader.ReadFixed64());
            }
            else if (number is 3 or 5 or 6 && wire == WireType.LengthDelimited)
            {
                kind = number;
                data = reader.ReadLengthDelimited();
            }
            else
            {
                reader.Skip(wire, number);
            }
        }

        switch (kind)
        {
            case 2:
                var d = BitConverter.UInt64BitsToDouble(bits);
                if (!double.IsFinite(d))
                {
                    throw new WellKnownJsonException(Strings.GrpcJsonOutOfRange(Prefix + "Value"));
                }

                w.WriteNumberValue(d);
                break;
            case 3:
                w.WriteStringValue(Encoding.UTF8.GetString(data));
                break;
            case 4:
                w.WriteBooleanValue(bits != 0);
                break;
            case 5:
                DecodeStruct(w, data, depth + 1);
                break;
            case 6:
                DecodeList(w, data, depth + 1);
                break;
            default:
                w.WriteNullValue();
                break;
        }
    }

    private static void DecodeMask(Utf8JsonWriter w, ReadOnlySpan<byte> bytes)
    {
        var paths = new List<string>();
        var reader = new ProtoWireReader(bytes);
        while (reader.TryReadTag(out var number, out var wire))
        {
            if (number == 1 && wire == WireType.LengthDelimited)
            {
                paths.Add(ToCamel(Encoding.UTF8.GetString(reader.ReadLengthDelimited())));
            }
            else
            {
                reader.Skip(wire, number);
            }
        }

        w.WriteStringValue(string.Join(',', paths));
    }

    private static string ToCamel(string snake)
    {
        var sb = new StringBuilder();
        var upper = false;
        foreach (var c in snake)
        {
            if (c == '_')
            {
                upper = true;
            }
            else
            {
                sb.Append(upper ? char.ToUpperInvariant(c) : c);
                upper = false;
            }
        }

        return sb.ToString();
    }

    private static void DecodeAny(Utf8JsonWriter w, ReadOnlySpan<byte> bytes)
    {
        var typeUrl = "";
        ReadOnlySpan<byte> value = default;
        var reader = new ProtoWireReader(bytes);
        while (reader.TryReadTag(out var number, out var wire))
        {
            if (number == 1 && wire == WireType.LengthDelimited)
            {
                typeUrl = Encoding.UTF8.GetString(reader.ReadLengthDelimited());
            }
            else if (number == 2 && wire == WireType.LengthDelimited)
            {
                value = reader.ReadLengthDelimited();
            }
            else
            {
                reader.Skip(wire, number);
            }
        }

        w.WriteStartObject();
        w.WriteString("@type", typeUrl);
        w.WriteString("value", Convert.ToBase64String(value));
        w.WriteEndObject();
    }
}
