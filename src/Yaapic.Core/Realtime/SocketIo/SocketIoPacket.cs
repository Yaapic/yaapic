namespace Yaapic.Core.Realtime.SocketIo;

/// <summary>The Socket.IO v5 packet types (their value is the digit written on the wire).</summary>
public enum SocketIoPacketType
{
    /// <summary>Connection to a namespace.</summary>
    Connect = 0,

    /// <summary>Disconnection from a namespace.</summary>
    Disconnect = 1,

    /// <summary>An event.</summary>
    Event = 2,

    /// <summary>The acknowledgement of an event.</summary>
    Ack = 3,

    /// <summary>The server refused the connection to a namespace.</summary>
    ConnectError = 4,

    /// <summary>An event with binary attachments.</summary>
    BinaryEvent = 5,

    /// <summary>An acknowledgement with binary attachments.</summary>
    BinaryAck = 6,
}

/// <summary>One Socket.IO packet.</summary>
/// <param name="Type">The packet type.</param>
/// <param name="Namespace">The namespace (<c>/</c> by default).</param>
/// <param name="Id">The acknowledgement id, if any.</param>
/// <param name="DataJson">The JSON payload as text, if any.</param>
/// <param name="Attachments">The number of binary attachments (binary types only).</param>
public sealed record SocketIoPacket(SocketIoPacketType Type, string Namespace, int? Id, string? DataJson, int Attachments);
