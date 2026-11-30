using System.Text.Json;

namespace Yaapic.Core.Realtime.SocketIo;

/// <summary>The content of the Engine.IO open packet.</summary>
/// <param name="Sid">The session id.</param>
/// <param name="PingIntervalMs">The server heartbeat interval in milliseconds.</param>
/// <param name="PingTimeoutMs">The heartbeat timeout in milliseconds.</param>
/// <param name="MaxPayload">The maximum payload size in bytes.</param>
public sealed record EngineIoOpen(string Sid, int PingIntervalMs, int PingTimeoutMs, int MaxPayload)
{
    /// <summary>Parses the JSON data of an open packet; <c>sid</c>, <c>pingInterval</c> and <c>pingTimeout</c> are required.</summary>
    /// <param name="json">The JSON text.</param>
    /// <param name="open">The parsed content when the JSON is valid.</param>
    /// <returns><see langword="true"/> when the JSON is a valid open packet.</returns>
    public static bool TryParse(string json, out EngineIoOpen open)
    {
        open = new EngineIoOpen(string.Empty, 0, 0, 0);
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("sid", out var sid) || sid.ValueKind != JsonValueKind.String
                || !root.TryGetProperty("pingInterval", out var interval) || !interval.TryGetInt32(out var i)
                || !root.TryGetProperty("pingTimeout", out var timeout) || !timeout.TryGetInt32(out var t))
            {
                return false;
            }

            // shortcut: the Engine.IO v4 default (1 MB) when maxPayload is missing; upgrade if a server needs another default.
            var max = root.TryGetProperty("maxPayload", out var m) && m.TryGetInt32(out var mp) ? mp : 1_000_000;
            open = new EngineIoOpen(sid.GetString()!, i, t, max);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
