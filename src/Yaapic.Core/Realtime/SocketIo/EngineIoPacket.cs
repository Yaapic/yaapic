namespace Yaapic.Core.Realtime.SocketIo;

/// <summary>The Engine.IO v4 packet types (their value is the digit written on the wire).</summary>
public enum EngineIoPacketType
{
    /// <summary>Handshake sent by the server.</summary>
    Open = 0,

    /// <summary>The transport is closing.</summary>
    Close = 1,

    /// <summary>Heartbeat sent by the server.</summary>
    Ping = 2,

    /// <summary>Heartbeat answer sent by the client.</summary>
    Pong = 3,

    /// <summary>A payload for the Socket.IO layer.</summary>
    Message = 4,

    /// <summary>Transport upgrade (unused over a direct WebSocket).</summary>
    Upgrade = 5,

    /// <summary>No operation.</summary>
    Noop = 6,
}

/// <summary>One Engine.IO text packet.</summary>
/// <param name="Type">The packet type.</param>
/// <param name="Data">The data that follows the type digit.</param>
public sealed record EngineIoPacket(EngineIoPacketType Type, string Data)
{
    /// <summary>Parses a packet: a digit from 0 to 6 followed by the data.</summary>
    /// <param name="text">The WebSocket text message.</param>
    /// <param name="packet">The packet when the text is valid.</param>
    /// <returns><see langword="true"/> when the text is a valid packet.</returns>
    public static bool TryParse(string text, out EngineIoPacket packet)
    {
        if (text.Length > 0 && text[0] is >= '0' and <= '6')
        {
            packet = new EngineIoPacket((EngineIoPacketType)(text[0] - '0'), text[1..]);
            return true;
        }

        packet = new EngineIoPacket(EngineIoPacketType.Noop, string.Empty);
        return false;
    }

    /// <summary>Writes the packet as a WebSocket text message.</summary>
    /// <returns>The type digit followed by the data.</returns>
    public string Format() => (char)('0' + (int)Type) + Data;
}
