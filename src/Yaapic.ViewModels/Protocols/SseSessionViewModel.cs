using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.Sse;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Protocols;

/// <summary>The session of an SSE request: it has no options, only a connection and its event log.</summary>
public sealed partial class SseSessionViewModel : ProtocolSessionViewModel
{
    private readonly RequestEditorViewModel _editor;
    private readonly MessageLog _log;
    private readonly SseSession _session;

    [ObservableProperty]
    private string _lastEventIdText = "";

    /// <summary>Initializes a new instance of the <see cref="SseSessionViewModel"/> class.</summary>
    /// <param name="editor">The editor that owns the session.</param>
    /// <param name="connector">Opens the stream.</param>
    /// <param name="time">The clock stamping the messages.</param>
    /// <param name="dialogs">The dialog service the log uses.</param>
    public SseSessionViewModel(RequestEditorViewModel editor, ISseConnector connector, TimeProvider time, IDialogService dialogs)
        : this(editor, connector, time, dialogs, new MessageLog(time))
    {
    }

    private SseSessionViewModel(RequestEditorViewModel editor, ISseConnector connector, TimeProvider time, IDialogService dialogs, MessageLog log)
        : base(RequestProtocol.Sse, new MessageLogViewModel(log, dialogs))
    {
        ArgumentNullException.ThrowIfNull(editor);
        _editor = editor;
        _log = log;
        _session = new SseSession(connector, log, time);
        _session.StateChanged += (_, _) => PostToUi(ApplyState);
        // The id moves with each event, and every event lands in the log.
        log.Changed += (_, _) => PostToUi(ApplyState);
        PrimaryCommand = new AsyncRelayCommand(ToggleAsync);
        ApplyState();
    }

    /// <inheritdoc/>
    public override IAsyncRelayCommand PrimaryCommand { get; }

    /// <inheritdoc/>
    public override string PrimaryText => IsActive ? Strings.SessionDisconnect : Strings.SessionConnect;

    /// <inheritdoc/>
    public override HttpRequestDefinition ApplyTo(HttpRequestDefinition definition) => definition;

    /// <inheritdoc/>
    public override void Load(HttpRequestDefinition definition)
    {
        // SSE has no options.
    }

    /// <inheritdoc/>
    public override ValueTask DisposeAsync() => _session.DisposeAsync();

    private void ApplyState()
    {
        var state = _session.State;
        StateText = TextOf(state);
        IsActive = state != SessionState.Disconnected;
        LastEventIdText = _session.LastEventId is { Length: > 0 } id ? Strings.SseLastEventId(id) : "";
        OnPropertyChanged(nameof(PrimaryText));
    }

    private async Task ToggleAsync()
    {
        if (IsActive)
        {
            await _session.DisconnectAsync();
        }
        else if (await ResolveTargetOrLogAsync(_editor, _log) is { } target)
        {
            await _session.ConnectAsync(target, CancellationToken.None);
        }
    }
}
