using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.Sse;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Realtime;

public class SseSessionTests
{
    private static readonly ProtocolTarget Target = new(new("https://example.test/events"), [new("X-A", "1")], TimeSpan.FromSeconds(5), []);

    private readonly FakeSseConnector _connector = new();
    private readonly ManualTimeProvider _time = new(DateTimeOffset.UnixEpoch);
    private readonly MessageLog _log;
    private readonly SseSession _session;
    private readonly List<SessionState> _states = [];

    public SseSessionTests()
    {
        _log = new MessageLog(_time);
        _session = new SseSession(_connector, _log, _time);
        _session.StateChanged += (_, _) => _states.Add(_session.State);
    }

    private string[] Lines => [.. _log.Snapshot().Select(m => m.Text ?? "<bin>")];

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

    [Fact]
    public async Task Connect_logs_the_line_and_passes_headers_and_an_empty_last_event_id()
    {
        await _session.ConnectAsync(Target with { Unresolved = ["a", "b"] }, CancellationToken.None);

        Assert.Equal(SessionState.Connected, _session.State);
        Assert.Equal(Target.Headers, _connector.Requests[0].Headers);
        Assert.Equal(string.Empty, _connector.Requests[0].LastEventId);
        Assert.Equal(["Unresolved variables: a, b", "Connected to https://example.test/events in 0 ms"], Lines);
        Assert.Equal([SessionState.Connecting, SessionState.Connected], _states);
        await _session.DisposeAsync();
    }

    [Fact]
    public async Task Events_are_logged_with_label_data_and_details()
    {
        await _session.ConnectAsync(Target, CancellationToken.None);
        _connector.Feed("id: 7\nretry: 3000\nevent: tick\ndata: hello\n\ndata: plain\n\n");
        await WaitAsync(() => _log.Snapshot().Count == 3);

        var tick = _log.Snapshot()[1];
        Assert.Equal(MessageDirection.Received, tick.Direction);
        Assert.Equal("tick", tick.Label);
        Assert.Equal("hello", tick.Text);
        Assert.Equal([new("id", "7"), new("retry", "3000")], tick.Details);
        var plain = _log.Snapshot()[2];
        Assert.Equal("message", plain.Label);
        Assert.Equal([new("id", "7")], plain.Details);
        Assert.Equal("7", _session.LastEventId);
        await _session.DisposeAsync();
    }

    [Fact]
    public async Task Last_event_id_is_sent_on_the_next_connect()
    {
        await _session.ConnectAsync(Target, CancellationToken.None);
        _connector.Feed("id: 42\ndata: x\n\n");
        await WaitAsync(() => _session.LastEventId == "42");
        await _session.DisconnectAsync();

        await _session.ConnectAsync(Target, CancellationToken.None);

        Assert.Equal("42", _connector.Requests[1].LastEventId);
        await _session.DisposeAsync();
    }

    [Fact]
    public async Task Failure_logs_the_message_then_the_body_excerpt()
    {
        _connector.OpenError = new RealtimeConnectException("Server answered 500 Internal Server Error", 500, "boom");

        await _session.ConnectAsync(Target, CancellationToken.None);

        Assert.Equal(SessionState.Disconnected, _session.State);
        Assert.Equal(["Could not connect: Server answered 500 Internal Server Error", "boom"], Lines);
        Assert.Equal([SessionState.Connecting, SessionState.Disconnected], _states);
    }

    [Fact]
    public async Task End_of_stream_disconnects()
    {
        await _session.ConnectAsync(Target, CancellationToken.None);
        _connector.End();
        await WaitAsync(() => _session.State == SessionState.Disconnected);

        Assert.Equal("Stream ended by the server", Lines[^1]);
        Assert.Equal(1, _connector.Disposals);
    }

    [Fact]
    public async Task A_broken_stream_logs_connection_lost()
    {
        await _session.ConnectAsync(Target, CancellationToken.None);
        _connector.Fail(new IOException("reset"));
        await WaitAsync(() => _session.State == SessionState.Disconnected);

        Assert.Equal("Connection lost: reset", Lines[^1]);
    }

    [Fact]
    public async Task Disconnect_stops_the_loop_and_logs()
    {
        await _session.ConnectAsync(Target, CancellationToken.None);
        await _session.DisconnectAsync();

        Assert.Equal(SessionState.Disconnected, _session.State);
        Assert.Equal("Disconnected", Lines[^1]);
        Assert.Equal(1, _connector.Disposals);
        Assert.Equal(
            [SessionState.Connecting, SessionState.Connected, SessionState.Disconnecting, SessionState.Disconnected], _states);
    }

    [Fact]
    public async Task Dispose_stops_the_loop_without_a_line()
    {
        await _session.ConnectAsync(Target, CancellationToken.None);
        await _session.DisposeAsync();

        Assert.Equal(SessionState.Disconnected, _session.State);
        Assert.Equal(1, _connector.Disposals);
        Assert.Single(_log.Snapshot());
    }
}
