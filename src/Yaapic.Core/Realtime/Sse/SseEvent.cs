namespace Yaapic.Core.Realtime.Sse;

/// <summary>One dispatched server-sent event.</summary>
/// <param name="Type">The event type (<c>message</c> when the stream gave none).</param>
/// <param name="Data">The data lines joined with a line feed, without the trailing one.</param>
/// <param name="LastEventId">The last event id in effect when the event was dispatched.</param>
/// <param name="Retry">The reconnection time in milliseconds the server announced since the previous event, if any.</param>
/// <param name="Truncated">Whether the data was cut because it exceeded the size cap.</param>
public sealed record SseEvent(string Type, string Data, string LastEventId, int? Retry, bool Truncated);
