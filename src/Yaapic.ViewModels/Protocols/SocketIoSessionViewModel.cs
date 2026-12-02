using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.SocketIo;
using Yaapic.Core.Realtime.WebSockets;
using Yaapic.Core.Variables;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Protocols;

/// <summary>The session of a Socket.IO request: path, namespace, auth payload, connection and event composer.</summary>
public sealed partial class SocketIoSessionViewModel : ProtocolSessionViewModel
{
    private readonly RequestEditorViewModel _editor;
    private readonly MessageLog _log;
    private readonly SocketIoSession _session;

    [ObservableProperty]
    private string _path = SocketIoOptions.Default.Path;

    [ObservableProperty]
    private string _namespace = SocketIoOptions.Default.Namespace;

    [ObservableProperty]
    private string _auth = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EmitCommand))]
    private string _event = "";

    [ObservableProperty]
    private string _args = "";

    [ObservableProperty]
    private bool _ack;

    [ObservableProperty]
    private string _composerError = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EmitCommand))]
    private bool _isConnected;

    /// <summary>Initializes a new instance of the <see cref="SocketIoSessionViewModel"/> class.</summary>
    /// <param name="editor">The editor that owns the session.</param>
    /// <param name="connector">Opens the connection.</param>
    /// <param name="time">The clock stamping the messages.</param>
    /// <param name="dialogs">The dialog service the log uses.</param>
    public SocketIoSessionViewModel(RequestEditorViewModel editor, IWebSocketConnector connector, TimeProvider time, IDialogService dialogs)
        : this(editor, connector, time, dialogs, new MessageLog(time))
    {
    }

    private SocketIoSessionViewModel(RequestEditorViewModel editor, IWebSocketConnector connector, TimeProvider time, IDialogService dialogs, MessageLog log)
        : base(RequestProtocol.SocketIo, new MessageLogViewModel(log, dialogs))
    {
        ArgumentNullException.ThrowIfNull(editor);
        _editor = editor;
        _log = log;
        _session = new SocketIoSession(connector, log, time);
        _session.StateChanged += (_, _) => PostToUi(ApplyState);
        PrimaryCommand = new AsyncRelayCommand(ToggleAsync);
        ApplyState();
    }

    /// <inheritdoc/>
    public override IAsyncRelayCommand PrimaryCommand { get; }

    /// <inheritdoc/>
    public override string PrimaryText => IsActive ? Strings.SessionDisconnect : Strings.SessionConnect;

    /// <inheritdoc/>
    public override HttpRequestDefinition ApplyTo(HttpRequestDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition with { SocketIo = new SocketIoOptions(Path, Namespace, Auth, Event, Args, Ack) };
    }

    /// <inheritdoc/>
    public override void Load(HttpRequestDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var options = definition.SocketIo ?? SocketIoOptions.Default;
        Path = options.Path;
        Namespace = options.Namespace;
        Auth = options.Auth;
        Event = options.Event;
        Args = options.Args;
        Ack = options.Ack;
    }

    /// <inheritdoc/>
    public override ValueTask DisposeAsync() => _session.DisposeAsync();

    partial void OnPathChanged(string value) => RaiseChanged();

    partial void OnNamespaceChanged(string value) => RaiseChanged();

    partial void OnAuthChanged(string value) => RaiseChanged();

    partial void OnEventChanged(string value)
    {
        ComposerError = "";
        RaiseChanged();
    }

    partial void OnArgsChanged(string value)
    {
        ComposerError = "";
        RaiseChanged();
    }

    partial void OnAckChanged(bool value) => RaiseChanged();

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

        var variables = _editor.CurrentVariables();
        var path = VariableResolver.Resolve(Path, variables);
        var ns = VariableResolver.Resolve(Namespace, variables);
        var auth = VariableResolver.Resolve(Auth, variables);
        target = target with { Unresolved = [.. target.Unresolved.Union(path.Unresolved).Union(ns.Unresolved).Union(auth.Unresolved)] };
        await _session.ConnectAsync(target, new SocketIoOptions(path.Text, ns.Text, auth.Text, Event, Args, Ack), CancellationToken.None);
    }

    [RelayCommand(CanExecute = nameof(CanEmit))]
    private async Task EmitAsync()
    {
        var variables = _editor.CurrentVariables();
        var name = VariableResolver.Resolve(Event, variables);
        var args = VariableResolver.Resolve(Args, variables);
        var unresolved = name.Unresolved.Union(args.Unresolved).ToArray();
        if (unresolved.Length > 0)
        {
            _log.AddSystem(Strings.RealtimeUnresolved(string.Join(", ", unresolved)));
        }

        ComposerError = await _session.EmitAsync(name.Text, args.Text, Ack, CancellationToken.None) ?? "";
    }

    private bool CanEmit() => IsConnected && !string.IsNullOrWhiteSpace(Event);
}
