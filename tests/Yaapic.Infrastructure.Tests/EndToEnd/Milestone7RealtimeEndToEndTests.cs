using System.Text;
using Yaapic.Core.Realtime;
using Yaapic.Core.Runner;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.ViewModels.Collections;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Shell;
using static Yaapic.Infrastructure.Tests.EndToEnd.ScriptedShellFixture;

namespace Yaapic.Infrastructure.Tests.EndToEnd;

/// <summary>
/// WebSocket, SSE and Socket.IO requests end to end: shell view model, real connectors and sessions, real files, and a loopback
/// server speaking the three protocols. Everything waits on conditions with a timeout, never on a fixed delay.
/// </summary>
public sealed class Milestone7RealtimeEndToEndTests : IDisposable
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(10);

    private readonly RealtimeLoopbackServer _server = new();
    private readonly LoopbackServer _http = new();
    private readonly ScriptedShellFixture _fx = new();

    public void Dispose()
    {
        _server.Dispose();
        _http.Dispose();
        _fx.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(Budget);
        while (!Safe(condition))
        {
            try
            {
                await Task.Delay(20, timeout.Token);
            }
            catch (OperationCanceledException) when (!Ct.IsCancellationRequested)
            {
                Assert.Fail("Timed out waiting for: " + what);
            }
        }
    }

    // The log is mutated by the session threads; a torn read is retried by the next poll.
    private static bool Safe(Func<bool> condition)
    {
        try
        {
            return condition();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    private static MessageRowViewModel[] Rows(ProtocolSessionViewModel session)
    {
        for (var i = 0; ; i++)
        {
            try
            {
                return [.. session.Log.Rows.Where(r => r is not null)]; // a torn read can yield null slots
            }
            catch (Exception ex) when (i < 20 && ex is InvalidOperationException or ArgumentException)
            {
                // Concurrent change, read again.
            }
        }
    }

    private static bool HasRow(ProtocolSessionViewModel session, MessageDirection direction, string label, string? text = null) =>
        Rows(session).Any(r => r.Direction == direction && r.Label == label && (text is null || (r.Message.Text?.Contains(text, StringComparison.Ordinal) ?? false)));

    private static bool HasSystem(ProtocolSessionViewModel session, string text) =>
        Rows(session).Any(r => r.Direction == MessageDirection.System && (r.Message.Text?.Contains(text, StringComparison.Ordinal) ?? false));

    private Task WaitConnectedAsync(ProtocolSessionViewModel session) => WaitUntilAsync(() => session.IsActive && session.StateText == Strings.SessionConnected, "connected");

    private Task WaitDisconnectedAsync(ProtocolSessionViewModel session) => WaitUntilAsync(() => !session.IsActive, "disconnected");

    private async Task<(ShellViewModel Shell, RequestEditorViewModel Tab)> NewAsync(NewRequestChoice choice, string url, string name = "Live", Guid? environment = null)
    {
        _fx.WriteFolder("live", "Live");
        if (environment is not null)
        {
            _fx.WriteEnvironment("Dev", ("baseUrl", _server.BaseUrl));
        }

        var shell = await _fx.NewShellAsync();
        if (environment is not null)
        {
            shell.Environments.ActiveEnvironment = shell.Environments.Environments.Single(e => e.Name == "Dev");
        }

        var tab = await CreateAsync(shell, choice, name);
        tab.Url = url;
        return (shell, tab);
    }

    private async Task<RequestEditorViewModel> CreateAsync(ShellViewModel shell, NewRequestChoice choice, string name)
    {
        _fx.Dialogs.PromptAnswers.Enqueue(name);
        var folder = shell.Collections.Roots.First(r => r.IsFolder);
        await shell.Collections.NewRequestOfKindCommand.ExecuteAsync(new NewRequestArgs(folder, choice));
        return shell.Tabs.ActiveTab!;
    }

    private string RequestFile() => Directory.GetFiles(_fx.PathOf("requests"), "*.request.yaml", SearchOption.AllDirectories).Single();

    [Fact]
    public async Task WebSocketSendsTheHandshakeEchoesEveryFormatAndClosesWithTheTab()
    {
        var (shell, tab) = await NewAsync(NewRequestChoice.WebSocket, "{{baseUrl}}/ws/echo", environment: Guid.NewGuid());
        var session = Assert.IsType<WebSocketSessionViewModel>(tab.Session);
        tab.Headers.Rows[0].Key = "X-Trace";
        tab.Headers.Rows[0].Value = "e2e-1";
        tab.Auth.Kind = AuthKind.Bearer;
        tab.Auth.Token = "tok-77";
        session.Subprotocols = "chat,json";
        Assert.True(await shell.Tabs.SaveAsync(tab));

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitConnectedAsync(session);

        var (headers, offered) = Assert.Single(_server.Handshakes);
        Assert.Equal("e2e-1", headers["X-Trace"]);
        Assert.Equal("Bearer tok-77", headers["Authorization"]);
        Assert.Equal("chat,json", offered.Replace(" ", "", StringComparison.Ordinal));
        Assert.True(HasSystem(session, "json"), "The negotiated subprotocol is logged.");

        session.MessageFormat = MessageFormat.Text;
        session.Message = "hello";
        await session.SendCommand.ExecuteAsync(null);
        session.MessageFormat = MessageFormat.Json;
        session.Message = """{"a":1}""";
        await session.SendCommand.ExecuteAsync(null);
        session.MessageFormat = MessageFormat.Base64;
        session.Message = "AQID";
        await session.SendCommand.ExecuteAsync(null);

        await WaitUntilAsync(
            () => Rows(session).Count(r => r.Direction == MessageDirection.Received) == 3,
            "three echoes");
        var received = Rows(session).Where(r => r.Direction == MessageDirection.Received).ToArray();
        Assert.Equal("hello", received[0].Message.Text);
        Assert.Equal("""{"a":1}""", received[1].Message.Text);
        Assert.Equal(new byte[] { 1, 2, 3 }, received[2].Message.Binary);
        Assert.Equal(3, Rows(session).Count(r => r.Direction == MessageDirection.Sent));

        var file = await File.ReadAllTextAsync(RequestFile(), Ct);
        Assert.Contains("protocol: websocket", file, StringComparison.Ordinal);

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitDisconnectedAsync(session);
        await WaitUntilAsync(() => _server.WsClosed == 1, "server side closed after Disconnect");

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitConnectedAsync(session);
        Assert.True(await shell.Tabs.SaveAsync(tab));
        Assert.True(await shell.Tabs.CloseAsync(tab));
        await WaitUntilAsync(() => _server.WsClosed == 2, "server side closed after closing the tab");
    }

    [Fact]
    public async Task WebSocketRefusesDigestWithTheMessage()
    {
        var (_, tab) = await NewAsync(NewRequestChoice.WebSocket, _server.BaseUrl + "/ws/echo");
        var session = Assert.IsType<WebSocketSessionViewModel>(tab.Session);
        tab.Auth.Kind = AuthKind.Digest;

        await session.PrimaryCommand.ExecuteAsync(null);

        Assert.True(HasSystem(session, Strings.ProtocolDigestUnsupported(RequestProtocol.WebSocket.DisplayName())));
        Assert.False(session.IsActive);
        Assert.Empty(_server.Handshakes);
    }

    [Fact]
    public async Task SseShowsTypedEventsReconnectsWithTheLastEventIdAndReportsA404()
    {
        var (_, tab) = await NewAsync(NewRequestChoice.Sse, _server.BaseUrl + "/sse");
        var session = Assert.IsType<SseSessionViewModel>(tab.Session);

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => HasRow(session, MessageDirection.Received, "gamma", "three") && !session.IsActive, "three events and the end of the stream");

        var events = Rows(session).Where(r => r.Direction == MessageDirection.Received).ToArray();
        Assert.Equal(["alpha", "beta", "gamma"], events.Select(r => r.Label));
        Assert.Equal(["one", "two", "three"], events.Select(r => r.Message.Text));
        Assert.Equal(["1", "2", "3"], events.Select(r => r.Message.Details.Single(d => d.Key == "id").Value));
        Assert.True(HasSystem(session, Strings.RealtimeStreamEnded));

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => HasRow(session, MessageDirection.Received, "resume", "again") && !session.IsActive, "the resumed event");
        Assert.Equal([null, "3"], _server.SseLastEventIds);

        tab.Url = _server.BaseUrl + "/missing";
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => HasSystem(session, "404") && HasSystem(session, "no such stream"), "the status and the body excerpt");
        Assert.False(session.IsActive);
    }

    [Fact]
    public async Task SocketIoJoinsTheNamespaceEmitsWithAndWithoutAckAnswersPingsAndShowsARefusedAuth()
    {
        var (_, tab) = await NewAsync(NewRequestChoice.SocketIo, _server.BaseUrl);
        var session = Assert.IsType<SocketIoSessionViewModel>(tab.Session);
        session.Namespace = "/admin";
        session.Auth = $$"""{"token":"{{RealtimeLoopbackServer.AdminToken}}"}""";

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitConnectedAsync(session);

        session.Event = "chat";
        session.Args = """["hi",2]""";
        await session.EmitCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => HasRow(session, MessageDirection.Received, "echo:chat", "hi"), "the echoed event");

        session.Ack = true;
        await session.EmitCommand.ExecuteAsync(null);
        await WaitUntilAsync(
            () => HasRow(session, MessageDirection.Sent, "chat #1") && HasRow(session, MessageDirection.Received, "ack 1", "ok"),
            "the acknowledgement");
        Assert.Equal(2, _server.IoEvents.Count);

        // The server pings every 200 ms; three pongs prove the client answers over about a second.
        await WaitUntilAsync(() => _server.Pongs >= 3, "three pongs");
        Assert.True(session.IsConnected);

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitDisconnectedAsync(session);

        session.Auth = """{"token":"nope"}""";
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => HasSystem(session, "bad token"), "the connect error");
        Assert.False(session.IsActive);
    }

    [Fact]
    public async Task TheRunnerSkipsAWebSocketRequestAndTheExportLeavesItOut()
    {
        _fx.WriteFolder("live", "Live");
        _fx.WriteRequest("live", "Plain", _http.BaseUrl + "/status/200");
        var shell = await _fx.NewShellAsync();
        var tab = await CreateAsync(shell, NewRequestChoice.WebSocket, "Socket");
        tab.Url = _server.BaseUrl + "/ws/echo";
        Assert.True(await shell.Tabs.SaveAsync(tab));

        var runner = shell.Runner!;
        runner.Open(shell.Collections.Roots.First(r => r.IsFolder).Node);
        await runner.RunCommand.ExecuteAsync(null);

        Assert.Equal(["Plain", "Socket"], runner.Rows.Select(r => r.Name).Order());
        var plain = runner.Rows.Single(r => r.Name == "Plain");
        var socket = runner.Rows.Single(r => r.Name == "Socket");
        Assert.Equal(RunRequestOutcome.Passed, plain.Outcome);
        Assert.Equal(RunRequestOutcome.Skipped, socket.Outcome);
        Assert.Equal(Strings.RunProtocolNotRun(RequestProtocol.WebSocket.DisplayName()), socket.Result.Error);
        Assert.Empty(_server.Handshakes);

        _fx.Dialogs.SaveFileAnswer = true;
        var export = shell.CreateExport();
        await export.LoadAsync(null);
        export.SelectedFormat = export.Formats.Single(f => f.Id == "postman");
        export.SelectedCollection = export.Collections.Single(c => c.Name == "Live");
        await export.ExportCommand.ExecuteAsync(null);

        Assert.Null(export.Error);
        Assert.True(export.Saved);
        var text = Encoding.UTF8.GetString(_fx.Dialogs.SavedFiles[^1].Content);
        Assert.Contains("Plain", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Socket", text, StringComparison.Ordinal);
        Assert.Contains(export.Report.Rows, r => r.Message == Strings.ExportProtocolRequestsSkipped(1));
    }
}
