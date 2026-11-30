using System.Runtime.CompilerServices;
using System.Text;

namespace Yaapic.Core.Realtime.Sse;

/// <summary>Reads an event stream into events following the WHATWG "Parsing an event stream" rules (ADR 0026).</summary>
/// <param name="maxDataBytes">The cap, in UTF-8 bytes, applied to one line and to the data of one event.</param>
public sealed class SseReader(int maxDataBytes = 1_048_576)
{
    private static readonly UTF8Encoding Utf8 = new(false);

    /// <summary>Gets or sets the last event id; empty at first, it may be set before reading to resume a stream.</summary>
    public string LastEventId { get; set; } = string.Empty;

    /// <summary>Reads the stream until it ends; an event that is not terminated by a blank line is dropped.</summary>
    /// <param name="stream">The stream to read.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The dispatched events.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async IAsyncEnumerable<SseEvent> ReadAsync(Stream stream, [EnumeratorCancellation] CancellationToken ct)
    {
        var buffer = new byte[4096];
        var line = new List<byte>();
        var lineTruncated = false;
        var skipLf = false;
        var first = true;
        var state = new EventState();

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false);
            if (read == 0)
            {
                yield break;
            }

            for (var i = 0; i < read; i++)
            {
                var b = buffer[i];
                if (skipLf)
                {
                    skipLf = false;
                    if (b == (byte)'\n')
                    {
                        continue;
                    }
                }

                if (b is (byte)'\r' or (byte)'\n')
                {
                    skipLf = b == (byte)'\r';
                    var bytes = line.ToArray();
                    if (first)
                    {
                        first = false;
                        if (bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
                        {
                            bytes = bytes[3..];
                        }
                    }

                    var evt = Process(Utf8.GetString(bytes), lineTruncated, state);
                    line.Clear();
                    lineTruncated = false;
                    if (evt is not null)
                    {
                        yield return evt;
                    }
                }
                else if (line.Count < maxDataBytes)
                {
                    line.Add(b);
                }
                else
                {
                    lineTruncated = true;
                }
            }
        }
    }

    private SseEvent? Process(string line, bool lineTruncated, EventState s)
    {
        if (line.Length == 0)
        {
            return Dispatch(s);
        }

        if (line[0] == ':')
        {
            return null;
        }

        var colon = line.IndexOf(':');
        var field = colon < 0 ? line : line[..colon];
        var value = colon < 0 ? string.Empty : line[(colon + 1)..];
        if (value.StartsWith(' '))
        {
            value = value[1..];
        }

        switch (field)
        {
            case "data":
                AppendData(s, value, lineTruncated);
                break;
            case "event":
                s.Type = value;
                break;
            case "id":
                if (!value.Contains('\0'))
                {
                    LastEventId = value;
                }

                break;
            case "retry":
                if (value.Length > 0 && value.All(char.IsAsciiDigit) && int.TryParse(value, out var retry))
                {
                    s.Retry = retry;
                }

                break;
        }

        return null;
    }

    private void AppendData(EventState s, string value, bool lineTruncated)
    {
        s.HasData = true;
        s.Truncated |= lineTruncated;
        if (s.Full)
        {
            s.Truncated = true;
            return;
        }

        var bytes = Utf8.GetBytes(value + "\n");
        var room = maxDataBytes - s.DataBytes;
        if (bytes.Length > room)
        {
            // Cut: keep what fits, ignore the rest of this event's data.
            s.Data.Append(Utf8.GetString(bytes, 0, Math.Max(room, 0)));
            s.DataBytes = maxDataBytes;
            s.Full = true;
            s.Truncated = true;
            return;
        }

        s.Data.Append(value).Append('\n');
        s.DataBytes += bytes.Length;
    }

    private SseEvent? Dispatch(EventState s)
    {
        SseEvent? result = null;
        if (s.HasData)
        {
            if (s.Data.Length > 0 && s.Data[^1] == '\n')
            {
                s.Data.Length--;
            }

            result = new SseEvent(s.Type.Length == 0 ? "message" : s.Type, s.Data.ToString(), LastEventId, s.Retry, s.Truncated);
            s.Retry = null;
        }

        s.Type = string.Empty;
        s.Data.Clear();
        s.DataBytes = 0;
        s.HasData = false;
        s.Full = false;
        s.Truncated = false;
        return result;
    }

    private sealed class EventState
    {
        public string Type = string.Empty;
        public readonly StringBuilder Data = new();
        public int DataBytes;
        public bool HasData;
        public bool Full;
        public bool Truncated;
        public int? Retry;
    }
}
