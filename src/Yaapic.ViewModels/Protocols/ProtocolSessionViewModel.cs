using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Realtime;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Protocols;

/// <summary>The live session of a protocol request (WebSocket, SSE, Socket.IO, MQTT, gRPC) shown beside the request editor.</summary>
public abstract partial class ProtocolSessionViewModel : ObservableObject, IAsyncDisposable
{
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;

    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    private string _stateText = "";

    /// <summary>Initializes a new instance of the <see cref="ProtocolSessionViewModel"/> class.</summary>
    /// <param name="protocol">The protocol of the session.</param>
    /// <param name="log">The message log of the session.</param>
    protected ProtocolSessionViewModel(RequestProtocol protocol, MessageLogViewModel log)
    {
        ArgumentNullException.ThrowIfNull(log);
        Protocol = protocol;
        Log = log;
    }

    /// <summary>Raised when an option of the session was edited, so the editor can track unsaved changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the protocol of the session.</summary>
    public RequestProtocol Protocol { get; }

    /// <summary>Gets the message log of the session.</summary>
    public MessageLogViewModel Log { get; }

    /// <summary>Gets the command of the main button: connect or disconnect, invoke or cancel.</summary>
    public abstract IAsyncRelayCommand PrimaryCommand { get; }

    /// <summary>Gets the label of the main button.</summary>
    public abstract string PrimaryText { get; }

    /// <summary>Writes the options of the session into <paramref name="definition"/>.</summary>
    /// <param name="definition">The request being saved.</param>
    /// <returns>The request carrying the options.</returns>
    public abstract HttpRequestDefinition ApplyTo(HttpRequestDefinition definition);

    /// <summary>Reads the options of <paramref name="definition"/>, applying the defaults of the protocol for missing ones.</summary>
    /// <param name="definition">The request being loaded.</param>
    public abstract void Load(HttpRequestDefinition definition);

    /// <summary>Closes the connection or call, if any.</summary>
    /// <returns>A task that completes when the session is closed.</returns>
    public virtual ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>Gets the localized text of a connection state.</summary>
    /// <param name="state">The state.</param>
    /// <returns>The text.</returns>
    protected static string TextOf(SessionState state) => state switch
    {
        SessionState.Connecting => Strings.SessionConnecting,
        SessionState.Connected => Strings.SessionConnected,
        SessionState.Disconnecting => Strings.SessionDisconnecting,
        _ => Strings.SessionDisconnected,
    };

    /// <summary>Runs <paramref name="action"/> on the UI context captured at construction, or inline when there is none.</summary>
    /// <param name="action">What to run.</param>
    protected void PostToUi(Action action)
    {
        if (_context is null)
        {
            action();
        }
        else
        {
            _context.Post(_ => action(), null);
        }
    }

    /// <summary>Resolves the target of <paramref name="editor"/>; a failure is logged as "Could not connect" and yields <see langword="null"/>.</summary>
    /// <param name="editor">The editor that owns the session.</param>
    /// <param name="log">The log receiving the failure.</param>
    /// <returns>The target, or <see langword="null"/>.</returns>
    protected static async Task<ProtocolTarget?> ResolveTargetOrLogAsync(RequestEditorViewModel editor, MessageLog log)
    {
        var result = await editor.ResolveTargetAsync(CancellationToken.None);
        if (result.Target is null)
        {
            log.AddSystem(Strings.RealtimeConnectFailed(result.Error ?? ""));
        }

        return result.Target;
    }

    /// <summary>Raises <see cref="Changed"/>; call it when an option was edited.</summary>
    protected void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
