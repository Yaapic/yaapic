using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.Mqtt;
using Yaapic.Core.Variables;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Protocols;

/// <summary>The session of an MQTT request: connection options, subscriptions and publish composer.</summary>
public sealed partial class MqttSessionViewModel : ProtocolSessionViewModel
{
    private readonly RequestEditorViewModel _editor;
    private readonly MessageLog _log;
    private readonly MqttSession _session;
    private bool _loading;

    [ObservableProperty]
    private string _clientId = "";

    [ObservableProperty]
    private string _username = "";

    [ObservableProperty]
    private string _password = "";

    [ObservableProperty]
    private string _version = Versions[0];

    [ObservableProperty]
    private int _keepAliveSeconds = MqttOptions.Default.KeepAliveSeconds;

    [ObservableProperty]
    private bool _cleanSession = true;

    [ObservableProperty]
    private string _topic = "";

    [ObservableProperty]
    private string _payload = "";

    [ObservableProperty]
    private MessageFormat _payloadFormat;

    [ObservableProperty]
    private int _qos;

    [ObservableProperty]
    private bool _retain;

    [ObservableProperty]
    private string _composerError = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PublishCommand))]
    private bool _isConnected;

    /// <summary>Initializes a new instance of the <see cref="MqttSessionViewModel"/> class.</summary>
    /// <param name="editor">The editor that owns the session.</param>
    /// <param name="connector">Opens the connection.</param>
    /// <param name="time">The clock stamping the messages.</param>
    /// <param name="dialogs">The dialog service the log uses.</param>
    public MqttSessionViewModel(RequestEditorViewModel editor, IMqttConnector connector, TimeProvider time, IDialogService dialogs)
        : this(editor, connector, time, dialogs, new MessageLog(time))
    {
    }

    private MqttSessionViewModel(RequestEditorViewModel editor, IMqttConnector connector, TimeProvider time, IDialogService dialogs, MessageLog log)
        : base(RequestProtocol.Mqtt, new MessageLogViewModel(log, dialogs))
    {
        ArgumentNullException.ThrowIfNull(editor);
        _editor = editor;
        _log = log;
        _session = new MqttSession(connector, log, time);
        _session.StateChanged += (_, _) => PostToUi(ApplyState);
        PrimaryCommand = new AsyncRelayCommand(ToggleAsync);
        ApplyState();
    }

    /// <summary>Gets the MQTT versions offered by the connection options.</summary>
    public static IReadOnlyList<string> Versions { get; } = ["3.1.1", "5.0"];

    /// <summary>Gets the subscriptions.</summary>
    public ObservableCollection<MqttSubscriptionRowViewModel> Subscriptions { get; } = [];

    /// <inheritdoc/>
    public override IAsyncRelayCommand PrimaryCommand { get; }

    /// <inheritdoc/>
    public override string PrimaryText => IsActive ? Strings.SessionDisconnect : Strings.SessionConnect;

    /// <inheritdoc/>
    public override HttpRequestDefinition ApplyTo(HttpRequestDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var options = new MqttOptions(
            ClientId,
            Username,
            Password,
            Version == Versions[1] ? MqttVersion.V500 : MqttVersion.V311,
            Math.Clamp(KeepAliveSeconds, 0, 65535),
            CleanSession,
            [.. Subscriptions.Select(s => s.ToSubscription())],
            Topic,
            Payload,
            PayloadFormat,
            Math.Clamp(Qos, 0, 2),
            Retain);
        return definition with { Mqtt = options };
    }

    /// <inheritdoc/>
    public override void Load(HttpRequestDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var options = definition.Mqtt ?? MqttOptions.Default;
        _loading = true;
        try
        {
            ClientId = options.ClientId;
            Username = options.Username;
            Password = options.Password;
            Version = options.Version == MqttVersion.V500 ? Versions[1] : Versions[0];
            KeepAliveSeconds = options.KeepAliveSeconds;
            CleanSession = options.CleanSession;
            Topic = options.Topic;
            Payload = options.Payload;
            PayloadFormat = options.PayloadFormat;
            Qos = options.Qos;
            Retain = options.Retain;
            foreach (var row in Subscriptions)
            {
                row.PropertyChanged -= OnRowChanged;
            }

            Subscriptions.Clear();
            foreach (var s in options.Subscriptions)
            {
                Attach(new MqttSubscriptionRowViewModel { Topic = s.Topic, Qos = s.Qos, Enabled = s.Enabled });
            }
        }
        finally
        {
            _loading = false;
        }
    }

    /// <inheritdoc/>
    public override ValueTask DisposeAsync() => _session.DisposeAsync();

    partial void OnClientIdChanged(string value) => RaiseChanged();

    partial void OnUsernameChanged(string value) => RaiseChanged();

    partial void OnPasswordChanged(string value) => RaiseChanged();

    partial void OnVersionChanged(string value) => RaiseChanged();

    partial void OnKeepAliveSecondsChanged(int value) => RaiseChanged();

    partial void OnCleanSessionChanged(bool value) => RaiseChanged();

    partial void OnTopicChanged(string value)
    {
        ComposerError = "";
        RaiseChanged();
    }

    partial void OnPayloadChanged(string value)
    {
        ComposerError = "";
        RaiseChanged();
    }

    partial void OnPayloadFormatChanged(MessageFormat value) => RaiseChanged();

    partial void OnQosChanged(int value) => RaiseChanged();

    partial void OnRetainChanged(bool value) => RaiseChanged();

    [RelayCommand]
    private void AddSubscription()
    {
        Attach(new MqttSubscriptionRowViewModel());
        RaiseChanged();
    }

    [RelayCommand]
    private async Task RemoveSubscriptionAsync(MqttSubscriptionRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        row.PropertyChanged -= OnRowChanged;
        Subscriptions.Remove(row);
        RaiseChanged();
        await ApplyAsync(row, removed: true);
    }

    // The view calls this when the user leaves the topic or QoS field of a row.
    [RelayCommand]
    private Task CommitSubscriptionAsync(MqttSubscriptionRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return ApplyAsync(row, removed: false);
    }

    [RelayCommand(CanExecute = nameof(IsConnected))]
    private async Task PublishAsync()
    {
        var variables = _editor.CurrentVariables();
        var topic = VariableResolver.Resolve(Topic, variables);
        var payload = VariableResolver.Resolve(Payload, variables);
        var unresolved = topic.Unresolved.Union(payload.Unresolved).ToArray();
        if (unresolved.Length > 0)
        {
            _log.AddSystem(Strings.RealtimeUnresolved(string.Join(", ", unresolved)));
        }

        ComposerError = await _session.PublishAsync(topic.Text, payload.Text, PayloadFormat, Math.Clamp(Qos, 0, 2), Retain, CancellationToken.None) ?? "";
    }

    private static MqttSubscription Resolve(MqttSubscription s, IVariableSource variables, List<string>? unresolved = null)
    {
        var topic = VariableResolver.Resolve(s.Topic, variables);
        unresolved?.AddRange(topic.Unresolved);
        return s with { Topic = topic.Text.Trim() };
    }

    private void Attach(MqttSubscriptionRowViewModel row)
    {
        row.PropertyChanged += OnRowChanged;
        Subscriptions.Add(row);
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        RaiseChanged();
        if (e.PropertyName == nameof(MqttSubscriptionRowViewModel.Enabled) && sender is MqttSubscriptionRowViewModel row)
        {
            _ = ApplyAsync(row, removed: false);
        }
    }

    private async Task ApplyAsync(MqttSubscriptionRowViewModel row, bool removed)
    {
        if (!IsConnected)
        {
            return;
        }

        var wanted = Resolve(row.ToSubscription(), _editor.CurrentVariables());
        var active = !removed && wanted.Enabled && wanted.Topic.Length > 0 ? wanted : null;
        var applied = row.Applied;
        if (applied == active)
        {
            return;
        }

        // A stale topic (edited, disabled or removed) is unsubscribed before the new one is subscribed.
        if (applied is not null && applied.Topic != active?.Topic)
        {
            await _session.SetSubscriptionAsync(applied with { Enabled = false }, CancellationToken.None);
        }

        row.Applied = active;
        if (active is not null)
        {
            await _session.SetSubscriptionAsync(active, CancellationToken.None);
        }
    }

    private void ApplyState()
    {
        var state = _session.State;
        StateText = TextOf(state);
        IsActive = state != SessionState.Disconnected;
        IsConnected = state == SessionState.Connected;
        if (state != SessionState.Connected)
        {
            foreach (var row in Subscriptions)
            {
                row.Applied = null;
            }
        }

        OnPropertyChanged(nameof(PrimaryText));
    }

    private async Task ToggleAsync()
    {
        if (IsActive)
        {
            await _session.DisconnectAsync();
            return;
        }

        var variables = _editor.CurrentVariables();
        var (request, error, unresolved) = MqttTarget.Resolve(ApplyTo(_editor.ToDefinition()), variables);
        if (request is null)
        {
            _log.AddSystem(Strings.RealtimeConnectFailed(error ?? ""));
            return;
        }

        var names = unresolved.ToList();
        var wanted = Subscriptions.Where(s => s.Enabled).Select(s => (Row: s, Sub: Resolve(s.ToSubscription(), variables, names)))
            .Where(p => p.Sub.Topic.Length > 0).ToList();
        await _session.ConnectAsync(request, [.. wanted.Select(p => p.Sub)], [.. names.Distinct()], CancellationToken.None);
        if (_session.State == SessionState.Connected)
        {
            foreach (var (row, sub) in wanted)
            {
                row.Applied = sub;
            }
        }
    }
}
