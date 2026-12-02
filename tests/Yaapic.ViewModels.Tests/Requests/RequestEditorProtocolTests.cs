using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Auth;
using Yaapic.Core.Http;
using Yaapic.Core.Realtime;
using Yaapic.Core.Variables;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Tabs;

namespace Yaapic.ViewModels.Tests.Requests;

public sealed class RequestEditorProtocolTests
{
    private readonly FakeVariableScopeProvider _scopes = new();
    private readonly StubFactory _factory = new();

    private RequestEditorViewModel Editor(HttpRequestDefinition? definition = null, bool withFactory = true) =>
        RequestEditorViewModel.FromDefinition(
            definition ?? HttpRequestDefinition.Create("r"),
            new RequestSender(new FakeHttpTransport((_, _) => Task.FromResult(SendResult.Fail(SendFailureKind.ConnectionFailed, "x")))),
            _scopes,
            protocols: withFactory ? _factory : null);

    [Fact]
    public async Task Switching_creates_and_disposes_sessions()
    {
        var editor = Editor();

        editor.Protocol = RequestProtocol.WebSocket;
        var first = Assert.IsType<StubSession>(editor.Session);
        editor.Protocol = RequestProtocol.Sse;

        Assert.True(first.Disposed);
        Assert.NotSame(first, editor.Session);
        Assert.Equal(RequestProtocol.Sse, editor.Session!.Protocol);

        editor.Protocol = RequestProtocol.Http;
        Assert.Null(editor.Session);
        await editor.DisposeAsync();
    }

    [Fact]
    public void Switching_is_refused_while_active()
    {
        var editor = Editor();
        editor.Protocol = RequestProtocol.WebSocket;
        var session = (StubSession)editor.Session!;

        session.SetActive(true);
        editor.Protocol = RequestProtocol.Mqtt;

        Assert.False(editor.ProtocolPickerEnabled);
        Assert.Equal(RequestProtocol.WebSocket, editor.Protocol);
        Assert.False(session.Disposed);

        session.SetActive(false);
        Assert.True(editor.ProtocolPickerEnabled);
    }

    [Fact]
    public void Switching_keeps_the_shared_tabs_and_loads_defaults()
    {
        var editor = Editor();
        editor.Url = "https://x.test/a";
        editor.Headers.Load([new KeyValueEntry("h", "v")]);

        editor.Protocol = RequestProtocol.Grpc;

        Assert.Equal("https://x.test/a", editor.Url);
        Assert.Single(editor.Headers.ToEntries());
        Assert.NotNull(((StubSession)editor.Session!).Loaded);
    }

    [Fact]
    public void WebSocket_request_round_trips_through_the_session()
    {
        var options = new WebSocketOptions("proto", "hello", MessageFormat.Text);
        var definition = HttpRequestDefinition.Create("ws", RequestProtocol.WebSocket) with { Url = "wss://x.test", WebSocket = options };

        var editor = Editor(definition);

        Assert.Equal(RequestProtocol.WebSocket, editor.Protocol);
        Assert.Same(options, ((StubSession)editor.Session!).LoadedOptions);
        var saved = editor.ToDefinition();
        Assert.Equal(RequestProtocol.WebSocket, saved.Protocol);
        Assert.Equal(options, saved.WebSocket);
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public void Dirty_on_protocol_change_and_on_session_change()
    {
        var editor = Editor();
        editor.MarkSaved();
        Assert.False(editor.IsDirty);

        editor.Protocol = RequestProtocol.WebSocket;
        Assert.True(editor.IsDirty);

        editor.Protocol = RequestProtocol.Http;
        Assert.False(editor.IsDirty);

        editor.Protocol = RequestProtocol.WebSocket;
        editor.MarkSaved();
        var changes = new List<string?>();
        editor.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        ((StubSession)editor.Session!).Edit(new WebSocketOptions("other", "", MessageFormat.Text));

        Assert.Contains(nameof(RequestEditorViewModel.IsDirty), changes);
        Assert.True(editor.IsDirty);
    }

    [Theory]
    [InlineData(RequestProtocol.Http, true, true, true, true, true)]
    [InlineData(RequestProtocol.WebSocket, true, true, false, false, true)]
    [InlineData(RequestProtocol.Sse, true, true, false, false, true)]
    [InlineData(RequestProtocol.SocketIo, true, true, false, false, true)]
    [InlineData(RequestProtocol.Mqtt, false, false, false, false, false)]
    [InlineData(RequestProtocol.Grpc, false, true, false, false, true)]
    public void Tab_visibility_follows_the_protocol(RequestProtocol protocol, bool shownParams, bool headers, bool body, bool scripts, bool auth)
    {
        var editor = Editor();
        editor.Protocol = protocol;

        Assert.Equal(shownParams, editor.ShowsParams);
        Assert.Equal(headers, editor.ShowsHeaders);
        Assert.Equal(body, editor.ShowsBody);
        Assert.Equal(scripts, editor.ShowsScripts);
        Assert.Equal(auth, editor.ShowsAuth);
        Assert.Equal(protocol.Badge(), editor.ProtocolBadge);
        Assert.Equal(protocol == RequestProtocol.Grpc, editor.IsGrpc);
    }

    [Fact]
    public void Send_and_code_generation_are_disabled_for_other_protocols()
    {
        var editor = Editor();
        editor.Url = "https://x.test";
        Assert.True(editor.SendCommand.CanExecute(null));

        editor.Protocol = RequestProtocol.WebSocket;

        Assert.False(editor.SendCommand.CanExecute(null));
        Assert.False(editor.GenerateCodeCommand.CanExecute(null));

        editor.Protocol = RequestProtocol.Http;
        Assert.True(editor.SendCommand.CanExecute(null));
    }

    [Fact]
    public async Task ResolveTargetAsync_uses_the_scopes_of_the_request()
    {
        _scopes.Scopes = new VariableScopes(new EnvironmentDefinition(Guid.NewGuid(), "dev", [new KeyValueEntry("host", "echo.test")]), [], []);
        var editor = Editor();
        editor.Protocol = RequestProtocol.WebSocket;
        editor.Url = "wss://{{host}}/s";

        var result = await editor.ResolveTargetAsync(CancellationToken.None);

        Assert.Equal("wss://echo.test/s", result.Target!.Url.ToString());
        Assert.True(editor.CurrentVariables().TryGet("host", out var value));
        Assert.Equal("echo.test", value);
    }

    [Fact]
    public void Protocol_is_unavailable_without_a_session()
    {
        var editor = Editor(withFactory: false);
        Assert.False(editor.ProtocolUnavailable);

        editor.Protocol = RequestProtocol.Grpc;

        Assert.True(editor.ProtocolUnavailable);
        Assert.Null(editor.Session);
        Assert.False(string.IsNullOrEmpty(Strings.ProtocolUnavailable));
    }

    [Fact]
    public void Options_survive_a_save_when_no_session_exists()
    {
        var options = new WebSocketOptions("proto", "", MessageFormat.Text);
        var definition = HttpRequestDefinition.Create("ws", RequestProtocol.WebSocket) with { WebSocket = options };

        var editor = Editor(definition, withFactory: false);

        Assert.Equal(options, editor.ToDefinition().WebSocket);
        Assert.False(editor.IsDirty);
    }

    [Fact]
    public async Task Closing_a_tab_disposes_its_session_without_prompt()
    {
        var tabs = new TabsViewModel(new InMemoryRequestStore(), new FakeDialogService(), (d, _) => Editor(d));
        tabs.Open(HttpRequestDefinition.Create("ws", RequestProtocol.WebSocket));
        var tab = tabs.ActiveTab!;
        var session = (StubSession)tab.Session!;
        session.SetActive(true);

        Assert.True(await tabs.CloseAsync(tab));

        Assert.True(session.Disposed);
        Assert.Empty(tabs.Tabs);
    }

    private sealed class StubFactory : IProtocolSessionFactory
    {
        public IRequestAuthenticator Authenticator { get; } = new FakeRequestAuthenticator();

        public ProtocolSessionViewModel? Create(RequestProtocol protocol, RequestEditorViewModel editor) => new StubSession(protocol);
    }

    private sealed class StubSession(RequestProtocol protocol)
        : ProtocolSessionViewModel(protocol, new MessageLogViewModel(new MessageLog(TimeProvider.System, 10, 1000), new FakeDialogService()))
    {
        public bool Disposed { get; private set; }

        public HttpRequestDefinition? Loaded { get; private set; }

        public WebSocketOptions? LoadedOptions { get; private set; }

        public override IAsyncRelayCommand PrimaryCommand { get; } = new AsyncRelayCommand(() => Task.CompletedTask);

        public override string PrimaryText => "Connect";

        public void SetActive(bool active) => IsActive = active;

        public void Edit(WebSocketOptions options)
        {
            LoadedOptions = options;
            RaiseChanged();
        }

        public override HttpRequestDefinition ApplyTo(HttpRequestDefinition definition) =>
            Protocol == RequestProtocol.WebSocket ? definition with { WebSocket = LoadedOptions } : definition;

        public override void Load(HttpRequestDefinition definition)
        {
            Loaded = definition;
            LoadedOptions = definition.WebSocket;
        }

        public override ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
