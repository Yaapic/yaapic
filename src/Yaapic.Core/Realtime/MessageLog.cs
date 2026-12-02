using System.Text;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Realtime;

/// <summary>Who produced a session message.</summary>
public enum MessageDirection
{
    /// <summary>Sent by Yaapic.</summary>
    Sent,

    /// <summary>Received from the server.</summary>
    Received,

    /// <summary>A line written by Yaapic about the session.</summary>
    System,
}

/// <summary>The connection state shared by every protocol session.</summary>
public enum SessionState
{
    /// <summary>Not connected.</summary>
    Disconnected,

    /// <summary>Connecting.</summary>
    Connecting,

    /// <summary>Connected.</summary>
    Connected,

    /// <summary>Disconnecting.</summary>
    Disconnecting,
}

/// <summary>One entry of a <see cref="MessageLog"/>; exactly one of <paramref name="Text"/> and <paramref name="Binary"/> is set.</summary>
/// <param name="Sequence">The sequence number, increasing from 1.</param>
/// <param name="At">When the entry was added.</param>
/// <param name="Direction">The direction.</param>
/// <param name="Label">The event name, topic, SSE event type or gRPC message index.</param>
/// <param name="Text">The text payload.</param>
/// <param name="Binary">The binary payload.</param>
/// <param name="Size">The original size in bytes.</param>
/// <param name="Truncated">Whether the payload was cut to the log's limit.</param>
/// <param name="Details">Extra name/value pairs (SSE id, MQTT QoS and retain, gRPC status...).</param>
public sealed record SessionMessage(
    long Sequence, DateTimeOffset At, MessageDirection Direction, string Label, string? Text, byte[]? Binary, int Size, bool Truncated,
    IReadOnlyList<KeyValueEntry> Details);

/// <summary>The argument of <see cref="MessageLog.Changed"/>.</summary>
/// <param name="Added">The message that was added, or null when the log was cleared.</param>
/// <param name="Cleared">Whether the log was cleared.</param>
public sealed record MessageLogChangedEventArgs(SessionMessage? Added, bool Cleared);

/// <summary>A bounded, thread-safe, in-memory log of the messages of a protocol session (ADR 0024).</summary>
public sealed class MessageLog
{
    private readonly Lock _gate = new();
    private readonly Queue<SessionMessage> _items = new();
    private readonly TimeProvider _time;
    private readonly int _capacity;
    private readonly int _maxPayloadBytes;
    private long _sequence;
    private int _dropped;

    /// <summary>Initializes a new instance of the <see cref="MessageLog"/> class.</summary>
    /// <param name="time">The clock.</param>
    /// <param name="capacity">The maximum number of entries kept.</param>
    /// <param name="maxPayloadBytes">The maximum payload size kept per entry.</param>
    public MessageLog(TimeProvider time, int capacity = 5000, int maxPayloadBytes = 1_048_576)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentOutOfRangeException.ThrowIfNegative(maxPayloadBytes);
        _time = time;
        _capacity = capacity;
        _maxPayloadBytes = maxPayloadBytes;
    }

    /// <summary>Raised after a message was added or the log was cleared, outside the lock.</summary>
    public event EventHandler<MessageLogChangedEventArgs>? Changed;

    /// <summary>Gets the number of entries removed because of the capacity.</summary>
    public int Dropped
    {
        get
        {
            lock (_gate)
            {
                return _dropped;
            }
        }
    }

    /// <summary>Adds a text message, cut at a character boundary when over the limit.</summary>
    /// <param name="direction">The direction.</param>
    /// <param name="label">The label.</param>
    /// <param name="text">The text.</param>
    /// <param name="details">The extra pairs.</param>
    /// <returns>The added entry.</returns>
    public SessionMessage AddText(MessageDirection direction, string label, string text, IReadOnlyList<KeyValueEntry>? details = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        var bytes = Encoding.UTF8.GetBytes(text);
        var kept = text;
        var truncated = bytes.Length > _maxPayloadBytes;
        if (truncated)
        {
            var n = _maxPayloadBytes;
            while (n > 0 && (bytes[n] & 0xC0) == 0x80)
            {
                n--; // never split a multi-byte character
            }

            kept = Encoding.UTF8.GetString(bytes, 0, n);
        }

        return Add(direction, label, kept, null, bytes.Length, truncated, details);
    }

    /// <summary>Adds a binary message, cut when over the limit.</summary>
    /// <param name="direction">The direction.</param>
    /// <param name="label">The label.</param>
    /// <param name="data">The bytes.</param>
    /// <param name="details">The extra pairs.</param>
    /// <returns>The added entry.</returns>
    public SessionMessage AddBinary(MessageDirection direction, string label, ReadOnlyMemory<byte> data, IReadOnlyList<KeyValueEntry>? details = null)
    {
        var truncated = data.Length > _maxPayloadBytes;
        var kept = data[..Math.Min(data.Length, _maxPayloadBytes)].ToArray();
        return Add(direction, label, null, kept, data.Length, truncated, details);
    }

    /// <summary>Adds a system line.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The added entry.</returns>
    public SessionMessage AddSystem(string text) => AddText(MessageDirection.System, string.Empty, text);

    /// <summary>Gets a copy of the entries, oldest first.</summary>
    /// <returns>The entries.</returns>
    public IReadOnlyList<SessionMessage> Snapshot()
    {
        lock (_gate)
        {
            return [.. _items];
        }
    }

    /// <summary>Removes every entry and resets <see cref="Dropped"/>; the sequence counter is kept.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _items.Clear();
            _dropped = 0;
        }

        Changed?.Invoke(this, new MessageLogChangedEventArgs(null, true));
    }

    private SessionMessage Add(
        MessageDirection direction, string label, string? text, byte[]? binary, int size, bool truncated, IReadOnlyList<KeyValueEntry>? details)
    {
        SessionMessage message;
        lock (_gate)
        {
            message = new SessionMessage(++_sequence, _time.GetUtcNow(), direction, label, text, binary, size, truncated, details ?? []);
            _items.Enqueue(message);
            if (_items.Count > _capacity)
            {
                _items.Dequeue();
                _dropped++;
            }
        }

        Changed?.Invoke(this, new MessageLogChangedEventArgs(message, false));
        return message;
    }
}
