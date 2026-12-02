using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Yaapic.Localization;

namespace Yaapic.Core.Realtime.SocketIo;

/// <summary>Encodes and decodes the Socket.IO v5 text packets carried by Engine.IO messages.</summary>
public static class SocketIoCodec
{
    /// <summary>Decodes <c>type[attachments-][nsp,][id][json]</c>.</summary>
    /// <param name="engineMessageData">The data of an Engine.IO message packet.</param>
    /// <param name="packet">The packet when the text is valid.</param>
    /// <param name="error">The reason when the text is invalid.</param>
    /// <returns><see langword="true"/> when the text is a valid packet.</returns>
    public static bool TryDecode(string engineMessageData, out SocketIoPacket packet, out string? error)
    {
        packet = new SocketIoPacket(SocketIoPacketType.Connect, "/", null, null, 0);
        error = Strings.SocketioInvalidPacket;
        var s = engineMessageData;
        if (s.Length == 0 || s[0] is < '0' or > '6')
        {
            return false;
        }

        var type = (SocketIoPacketType)(s[0] - '0');
        var i = 1;
        var attachments = 0;
        if (type is SocketIoPacketType.BinaryEvent or SocketIoPacketType.BinaryAck)
        {
            var dash = s.IndexOf('-', i);
            if (dash < 0 || !int.TryParse(s.AsSpan(i, dash - i), NumberStyles.None, CultureInfo.InvariantCulture, out attachments))
            {
                return false;
            }

            i = dash + 1;
        }

        var nsp = "/";
        if (i < s.Length && s[i] == '/')
        {
            var comma = s.IndexOf(',', i);
            nsp = comma < 0 ? s[i..] : s[i..comma];
            i = comma < 0 ? s.Length : comma + 1;
        }

        var start = i;
        while (i < s.Length && s[i] is >= '0' and <= '9')
        {
            i++;
        }

        int? id = null;
        if (i > start)
        {
            if (!int.TryParse(s.AsSpan(start, i - start), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            {
                return false;
            }

            id = parsed;
        }

        string? data = null;
        if (i < s.Length)
        {
            data = s[i..];
            try
            {
                using var _ = JsonDocument.Parse(data);
            }
            catch (JsonException)
            {
                return false;
            }
        }

        packet = new SocketIoPacket(type, nsp, id, data, attachments);
        error = null;
        return true;
    }

    /// <summary>Encodes a packet.</summary>
    /// <param name="p">The packet.</param>
    /// <returns>The text to put in an Engine.IO message packet.</returns>
    public static string Encode(SocketIoPacket p)
    {
        var sb = new StringBuilder();
        sb.Append((char)('0' + (int)p.Type));
        if (p.Type is SocketIoPacketType.BinaryEvent or SocketIoPacketType.BinaryAck)
        {
            sb.Append(p.Attachments.ToString(CultureInfo.InvariantCulture)).Append('-');
        }

        if (p.Namespace != "/")
        {
            sb.Append(p.Namespace).Append(',');
        }

        if (p.Id is { } id)
        {
            sb.Append(id.ToString(CultureInfo.InvariantCulture));
        }

        return sb.Append(p.DataJson).ToString();
    }

    /// <summary>Reads the event name, the first element of the data array.</summary>
    /// <param name="dataJson">The JSON array of an event packet.</param>
    /// <returns>The name, or <see langword="null"/> when the data is not an array that starts with a string.</returns>
    public static string? EventName(string dataJson)
    {
        using var doc = JsonDocument.Parse(dataJson);
        var root = doc.RootElement;
        return root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0 && root[0].ValueKind == JsonValueKind.String
            ? root[0].GetString()
            : null;
    }

    /// <summary>Reads the event arguments, every element after the name.</summary>
    /// <param name="dataJson">The JSON array of an event packet.</param>
    /// <returns>A compact JSON array, or <see langword="null"/> when the data is not a non-empty array.</returns>
    public static string? EventArgs(string dataJson)
    {
        using var doc = JsonDocument.Parse(dataJson);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
        {
            return null;
        }

        return Write(w =>
        {
            w.WriteStartArray();
            foreach (var e in root.EnumerateArray().Skip(1))
            {
                e.WriteTo(w);
            }

            w.WriteEndArray();
        });
    }

    /// <summary>Builds the data array of an event from its name and the text typed by the user.</summary>
    /// <param name="name">The event name.</param>
    /// <param name="argsText">Empty, a JSON array (its elements become the arguments) or any other JSON value (one argument).</param>
    /// <param name="json">The compact data array when the arguments are valid.</param>
    /// <param name="error">The reason when the arguments are not valid JSON.</param>
    /// <returns><see langword="true"/> when the data was built.</returns>
    public static bool TryBuildEventData(string name, string argsText, out string json, out string? error)
    {
        json = string.Empty;
        error = null;
        var text = argsText.Trim();
        JsonDocument? doc = null;
        try
        {
            if (text.Length > 0)
            {
                doc = JsonDocument.Parse(text);
            }
        }
        catch (JsonException ex)
        {
            error = Strings.SocketioInvalidArgs(ex.Message);
            return false;
        }

        using (doc)
        {
            json = Write(w =>
            {
                w.WriteStartArray();
                w.WriteStringValue(name);
                if (doc is { RootElement.ValueKind: JsonValueKind.Array })
                {
                    foreach (var e in doc.RootElement.EnumerateArray())
                    {
                        e.WriteTo(w);
                    }
                }
                else
                {
                    doc?.RootElement.WriteTo(w);
                }

                w.WriteEndArray();
            });
        }

        return true;
    }

    private static string Write(Action<Utf8JsonWriter> body)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            body(w);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}
