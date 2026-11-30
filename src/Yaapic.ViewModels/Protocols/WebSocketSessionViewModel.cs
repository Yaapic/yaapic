using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.WebSockets;
using Yaapic.Core.Variables;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Protocols;

/// <summary>A format offered by the WebSocket composer.</summary>
/// <param name="Format">The format.</param>
/// <param name="Label">The localized label.</param>
public sealed record MessageFormatOption(MessageFormat Format, string Label);

/// <summary>The session of a WebSocket request: subprotocols, connection and message composer.</summary>
public sealed partial class WebSocketSessionViewModel : ProtocolSessionViewModel
{
    private readonly RequestEditorViewModel _editor;
    private readonly MessageLog _log;
    private readonly WebSocketSession _session;

    [ObservableProperty]
    private string _subprotocols = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private string _message = "";

    [ObservableProperty]
    private MessageFormat _messageFormat;

    [ObservableProperty]
    private string _composerError = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private bool _isConnected;

    /// <summary>Initializes a new instance of the <see cref="WebSocketSessionViewModel"/> class.</summary>
    /// <param name="editor">The editor that owns the session.</param>
    /// <param name="connector">Opens the connection.</param>
    /// <param name="time">The clock stamping the messages.</param>
    /// <param name="dialogs">The dialog service the log uses.</param>
    public WebSocketSessionViewModel(RequestEditorViewModel editor, IWebSocketConnector connector, TimeProvider time, IDialogService dialogs)
        : this(editor, connector, time, dialogs, new MessageLog(time))
    {
    }

    private WebSocketSessionViewModel(RequestEditorViewModel editor, IWebSocketConnector connector, TimeProvider time, IDialogService dialogs, MessageLog log)
        : base(RequestProtocol.WebSocket, new MessageLogViewModel(log, dialogs))
    {
        ArgumentNullException.ThrowIfNull(editor);
        _editor = editor;
        _log = log;
        _session = new WebSocketSession(connector, log, time);
        _session.StateChanged += (_, _) => PostToUi(ApplyState);
        PrimaryCommand = new AsyncRelayCommand(ToggleAsync);
        ApplyState();
    }

    /// <summary>Gets the formats offered by the composer.</summary>
    public static IReadOnlyList<MessageFormatOption> MessageFormats { get; } = [
        new(MessageFormat.Text, Strings.WsFormatText),
        new(MessageFormat.Json, Strings.WsFormatJson),
        new(MessageFormat.Base64, Strings.WsFormatBase64),
    ];

    /// <inheritdoc/>
    public override IAsyncRelayCommand PrimaryCommand { get; }

    /// <inheritdoc/>
    public override string PrimaryText => IsActive ? Strings.SessionDisconnect : Strings.SessionConnect;

    /// <inheritdoc/>
    public override HttpRequestDefinition ApplyTo(HttpRequestDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition with { WebSocket = new WebSocketOptions(Subprotocols, Message, MessageFormat) };
    }

    /// <inheritdoc/>
    public override void Load(HttpRequestDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var options = definition.WebSocket ?? WebSocketOptions.Default;
        Subprotocols = options.Subprotocols;
        Message = options.Message;
        MessageFormat = options.MessageFormat;
    }

    /// <inheritdoc/>
    public override ValueTask DisposeAsync() => _session.DisposeAsync();

    partial void OnSubprotocolsChanged(string value) => RaiseChanged();

    partial void OnMessageChanged(string value)
    {
        ComposerError = "";
        RaiseChanged();
    }

    partial void OnMessageFormatChanged(MessageFormat value)
    {
        ComposerError = "";
        RaiseChanged();
    }

    private void ApplyState()
    {
        var state = _session.State;
        StateText = TextOf(state);
        IsActive = state != SessionState.Disconnected;
        IsConnected = state == SessionState.Connected;
        OnPropertyChanged(nameof(PrimaryText));
    }

    private async Task ToggleAsync()
    {
        if (IsActive)
        {
            await _session.DisconnectAsync();
            return;
        }

        var target = await ResolveTargetOrLogAsync(_editor, _log);
        if (target is null)
        {
            return;
        }

        var offered = VariableResolver.Resolve(Subprotocols, _editor.CurrentVariables());
        if (offered.Unresolved.Count > 0)
        {
            target = target with { Unresolved = [.. target.Unresolved.Union(offered.Unresolved)] };
        }

        await _session.ConnectAsync(target, offered.Text, CancellationToken.None);
    }

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        var resolved = VariableResolver.Resolve(Message, _editor.CurrentVariables());
        if (resolved.Unresolved.Count > 0)
        {
            _log.AddSystem(Strings.RealtimeUnresolved(string.Join(", ", resolved.Unresolved)));
        }

        ComposerError = await _session.SendAsync(resolved.Text, MessageFormat, CancellationToken.None) ?? "";
    }

    private bool CanSend() => IsConnected && Message.Length > 0;
}
