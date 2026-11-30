using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Domain.Http;

namespace Yaapic.ViewModels.Protocols;

/// <summary>The live session of a protocol request (WebSocket, SSE, Socket.IO, MQTT, gRPC) shown beside the request editor.</summary>
public abstract partial class ProtocolSessionViewModel : ObservableObject, IAsyncDisposable
{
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

    /// <summary>Raises <see cref="Changed"/>; call it when an option was edited.</summary>
    protected void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
