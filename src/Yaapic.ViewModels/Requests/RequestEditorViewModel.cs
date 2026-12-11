using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Auth.OAuth2;
using Yaapic.Core.Plugins;
using Yaapic.Core.Http;
using Yaapic.Core.Realtime;
using Yaapic.Core.Scripting;
using Yaapic.Core.Variables;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Ai;
using Yaapic.ViewModels.Editing;
using Yaapic.ViewModels.GraphQl;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Responses;
using Yaapic.ViewModels.Scripting;

namespace Yaapic.ViewModels.Requests;

/// <summary>Editable state of one request tab, convertible to and from <see cref="HttpRequestDefinition"/>.</summary>
public sealed partial class RequestEditorViewModel : ObservableObject, IAsyncDisposable
{
    private static string DefaultName => Strings.RequestNewName;

    private readonly RequestSender _sender;
    private readonly IVariableScopeProvider _scopes;
    private GraphQlSchemaViewModel? _graphQlSchema;
    private readonly IDialogService? _dialogs;
    private readonly ScriptSendServices? _scripting;
    private readonly CodeGenerationServices? _codeGeneration;
    private readonly IProtocolSessionFactory? _protocols;
    private readonly bool _http3Supported;
    private RequestProtocol _protocol;
    private HttpRequestDefinition? _passthrough;
    private HttpRequestDefinition? _baseline;
    private bool _syncingUrl;
    private AssistantEntryPoints? _assistant;

    [ObservableProperty]
    private string _name = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AllowsBody))]
    private HttpMethodKind _method;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private string _url = "";

    [ObservableProperty]
    private BodyKind _bodyKind;

    [ObservableProperty]
    private RawContentType _bodyContentType;

    [ObservableProperty]
    private string _bodyText = "";

    [ObservableProperty]
    private string _binaryFilePath = "";

    [ObservableProperty]
    private string _graphQlQuery = "";

    [ObservableProperty]
    private string _graphQlVariables = "";

    [ObservableProperty]
    private string _graphQlOperationName = "";

    [ObservableProperty]
    private bool _followRedirects = true;

    [ObservableProperty]
    private int _timeoutSeconds;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HttpVersionNote))]
    private HttpVersionPreference _httpVersion;

    [ObservableProperty]
    private bool _isNew;

    /// <summary>Gets or sets a value indicating whether this is the active tab; maintained by the tab list.</summary>
    [ObservableProperty]
    private bool _isActive;

    private RequestEditorViewModel(Guid id, RequestSender sender, IVariableScopeProvider scopes, IDialogService? dialogs, ScriptSendServices? scripting, IOAuth2TokenService? oauth2Tokens, CodeGenerationServices? codeGeneration, bool http3Supported, IProtocolSessionFactory? protocols, IPluginContributions? plugins)
    {
        _protocols = protocols;
        _http3Supported = http3Supported;
        _codeGeneration = codeGeneration;
        Auth = oauth2Tokens is null
            ? new AuthEditorViewModel(plugins)
            : new AuthEditorViewModel(oauth2Tokens, settings => RequestResolver.ResolveOAuth2(settings, scopes.GetScopes(id).CreateSource()), TimeProvider.System, plugins);
        _scripting = scripting;
        Id = id;
        _sender = sender;
        _scopes = scopes;
        _dialogs = dialogs;
        Variables = new VariableContext(id, scopes);
        Response = new ResponsePanelViewModel(dialogs);
        FormData = new FormDataEditorViewModel(dialogs);
        SendCommand.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IAsyncRelayCommand.IsRunning))
            {
                OnPropertyChanged(nameof(IsSending));
            }
        };
        QueryParams.Changed += (_, _) => ComposeUrlFromParams();
        Headers.Changed += (_, _) => Refresh();
        Auth.Changed += (_, _) => Refresh();
        Scripts.Changed += (_, _) => Refresh();
        Scripts.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ScriptsEditorViewModel.BadgeText))
            {
                OnPropertyChanged(nameof(ScriptsBadge));
            }
        };
        UrlEncodedFields.Changed += (_, _) => Refresh();
        FormData.Changed += (_, _) => Refresh();
    }

    /// <summary>Raised when the user asks to generate code for this request; the shell opens the dialog.</summary>
    public event EventHandler? CodeGenerationRequested;

    /// <summary>Raised after a send completed, successfully or not; not raised when the user canceled it.</summary>
    public event EventHandler<RequestSentEventArgs>? Sent;

    /// <summary>Gets the choices of the HTTP version picker; HTTP/3 is flagged unavailable on machines without support.</summary>
    public IReadOnlyList<HttpVersionChoice> HttpVersionChoices => [
        new(HttpVersionPreference.Default, Strings.HttpVersionAuto, true),
        new(HttpVersionPreference.Http1, Strings.HttpVersionHttp1, true),
        new(HttpVersionPreference.Http2, Strings.HttpVersionHttp2, true),
        new(HttpVersionPreference.Http3, Strings.HttpVersionHttp3, _http3Supported),
    ];

    /// <summary>Gets the warning shown when HTTP/3 is selected but unavailable; empty otherwise.</summary>
    public string HttpVersionNote => HttpVersion == HttpVersionPreference.Http3 && !_http3Supported ? Strings.HttpVersionHttp3Unavailable : "";

    /// <summary>Gets the protocols offered by the protocol picker.</summary>
    public static IReadOnlyList<RequestProtocol> Protocols { get; } = [
        RequestProtocol.Http,
        RequestProtocol.WebSocket,
        RequestProtocol.SocketIo,
        RequestProtocol.Sse,
        RequestProtocol.Mqtt,
        RequestProtocol.Grpc,
    ];

    /// <summary>Gets or sets the protocol of the request; changing it is refused while the session is active.</summary>
    public RequestProtocol Protocol
    {
        get => _protocol;
        set
        {
            if (value == _protocol || !ProtocolPickerEnabled)
            {
                return;
            }

            _protocol = value;
            _passthrough = null;
            ReplaceSession(value, BuildHttpDefinition());
            RaiseProtocolChanged();
        }
    }

    /// <summary>Gets the session of the current protocol; <see langword="null"/> for HTTP or when the protocol is not available.</summary>
    public ProtocolSessionViewModel? Session { get; private set; }

    /// <summary>Gets a value indicating whether the request is an HTTP request.</summary>
    public bool IsHttp => Protocol == RequestProtocol.Http;

    /// <summary>Gets a value indicating whether the request is a WebSocket request.</summary>
    public bool IsWebSocket => Protocol == RequestProtocol.WebSocket;

    /// <summary>Gets a value indicating whether the request is an SSE request.</summary>
    public bool IsSse => Protocol == RequestProtocol.Sse;

    /// <summary>Gets a value indicating whether the request is a Socket.IO request.</summary>
    public bool IsSocketIo => Protocol == RequestProtocol.SocketIo;

    /// <summary>Gets a value indicating whether the request is an MQTT request.</summary>
    public bool IsMqtt => Protocol == RequestProtocol.Mqtt;

    /// <summary>Gets a value indicating whether the request is a gRPC request.</summary>
    public bool IsGrpc => Protocol == RequestProtocol.Grpc;

    /// <summary>Gets a value indicating whether the Params tab is shown.</summary>
    public bool ShowsParams => Protocol is RequestProtocol.Http or RequestProtocol.WebSocket or RequestProtocol.Sse or RequestProtocol.SocketIo;

    /// <summary>Gets a value indicating whether the Headers tab is shown.</summary>
    public bool ShowsHeaders => !IsMqtt;

    /// <summary>Gets a value indicating whether the Body tab is shown.</summary>
    public bool ShowsBody => IsHttp;

    /// <summary>Gets a value indicating whether the Scripts tab is shown.</summary>
    public bool ShowsScripts => IsHttp;

    /// <summary>Gets a value indicating whether the Auth tab is shown.</summary>
    public bool ShowsAuth => !IsMqtt;

    /// <summary>Gets the short badge of the protocol shown in the tab header.</summary>
    public string ProtocolBadge => Protocol.Badge();

    /// <summary>Gets a value indicating whether the protocol can be changed, that is, no connection or call is active.</summary>
    public bool ProtocolPickerEnabled => !(Session?.IsActive ?? false);

    /// <summary>Gets a value indicating whether the protocol is not HTTP and has no session in this build.</summary>
    public bool ProtocolUnavailable => !IsHttp && Session is null;

    /// <summary>Gets the HTTP methods offered by the editor.</summary>
    public static IReadOnlyList<HttpMethodKind> Methods { get; } = [
        HttpMethodKind.Get,
        HttpMethodKind.Post,
        HttpMethodKind.Put,
        HttpMethodKind.Patch,
        HttpMethodKind.Delete,
        HttpMethodKind.Head,
        HttpMethodKind.Options,
    ];

    /// <summary>Gets the body kinds offered by the editor.</summary>
    public static IReadOnlyList<BodyKind> BodyKinds { get; } = [BodyKind.None, BodyKind.Raw, BodyKind.GraphQl, BodyKind.UrlEncoded, BodyKind.FormData, BodyKind.Binary];

    /// <summary>Gets the GraphQL schema explorer, created on first use; null until the body kind is GraphQL.</summary>
    public GraphQlSchemaViewModel? GraphQlSchema => IsGraphQlBody
        ? _graphQlSchema ??= new GraphQlSchemaViewModel(ToDefinition, () => _scopes.GetScopes(Id), _sender)
        : null;

    /// <summary>Gets a value indicating whether the body is a GraphQL body.</summary>
    public bool IsGraphQlBody => BodyKind == BodyKind.GraphQl;

    /// <summary>Gets the error of the GraphQL variables, or null when they are blank, a JSON object or <c>null</c>.</summary>
    public string? GraphQlVariablesError => GraphQlBody.Build("", GraphQlVariables, "").Error;

    /// <summary>Indents the GraphQL variables when they are valid JSON; leaves them untouched otherwise.</summary>
    [RelayCommand]
    private void PrettifyGraphQlVariables()
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(GraphQlVariables);
            using var stream = new MemoryStream();
            using (var writer = new System.Text.Json.Utf8JsonWriter(stream, new System.Text.Json.JsonWriterOptions { Indented = true }))
            {
                doc.RootElement.WriteTo(writer);
            }

            GraphQlVariables = System.Text.Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (System.Text.Json.JsonException)
        {
        }
    }

    /// <summary>Gets the raw content types offered by the editor.</summary>
    public static IReadOnlyList<RawContentType> ContentTypes { get; } = [RawContentType.Json, RawContentType.Text, RawContentType.Xml, RawContentType.Html, RawContentType.JavaScript];

    /// <summary>Gets the request identifier.</summary>
    public Guid Id { get; }

    /// <summary>Gets the query parameter editor.</summary>
    public KeyValueEditorViewModel QueryParams { get; } = new();

    /// <summary>Gets the header editor.</summary>
    public KeyValueEditorViewModel Headers { get; } = new();

    /// <summary>Gets the url-encoded body field editor.</summary>
    public KeyValueEditorViewModel UrlEncodedFields { get; } = new();

    /// <summary>Gets the multipart body field editor.</summary>
    public FormDataEditorViewModel FormData { get; }

    /// <summary>Gets the authentication editor.</summary>
    public AuthEditorViewModel Auth { get; }

    /// <summary>Gets the pre-request and post-response script editor.</summary>
    public ScriptsEditorViewModel Scripts { get; } = new();

    /// <summary>Gets the badge of the Scripts tab header: empty, or the number of filled scripts.</summary>
    public string ScriptsBadge => Scripts.BadgeText;

    /// <summary>Gets a value indicating whether the current method carries a body.</summary>
    public bool AllowsBody => Method.AllowsBody();

    /// <summary>Gets the response panel; it keeps the last response of this tab.</summary>
    public ResponsePanelViewModel Response { get; }

    /// <summary>Gets or sets the request / response layout shared by all tabs; the composition root replaces the default with the shell's.</summary>
    public PaneLayoutViewModel Layout { get; set; } = new();

    /// <summary>Gets or sets the AI assistant entry points; <see langword="null"/> until the shell connects them. The quick actions stay hidden without them.</summary>
    public AssistantEntryPoints? Assistant
    {
        get => _assistant;
        set
        {
            if (ReferenceEquals(_assistant, value))
            {
                return;
            }

            if (_assistant is not null)
            {
                _assistant.ReadinessChanged -= OnAssistantReadinessChanged;
            }

            _assistant = value;
            if (value is not null)
            {
                value.ReadinessChanged += OnAssistantReadinessChanged;
            }

            Response.AttachAssistant(value, value is null ? null : () => value.ExplainAsync(this));
            RefreshAssistant();
        }
    }

    /// <summary>Gets a value indicating whether "Generate tests with AI" is offered: the assistant is ready and this is an HTTP request.</summary>
    public bool IsGenerateTestsVisible => _assistant is { IsReady: true } && IsHttp;

    [RelayCommand(CanExecute = nameof(IsGenerateTestsVisible))]
    private Task GenerateTestsAsync() => _assistant is { } assistant ? assistant.GenerateTestsAsync(this) : Task.CompletedTask;

    private void OnAssistantReadinessChanged(object? sender, EventArgs e) => RefreshAssistant();

    private void RefreshAssistant()
    {
        OnPropertyChanged(nameof(IsGenerateTestsVisible));
        GenerateTestsCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Gets a value indicating whether a send is in flight.</summary>
    public bool IsSending => SendCommand.IsRunning;

    /// <summary>Gets the command that cancels the send in flight.</summary>
    public ICommand CancelCommand => SendCancelCommand;

    /// <summary>Gets a value indicating whether the request is new or differs from its last saved state.</summary>
    public bool IsDirty => IsNew || _baseline is null || !ToDefinition().IsEquivalentTo(_baseline);

    /// <summary>Gets the tab title: the name (or "New Request"), followed by a bullet when dirty.</summary>
    public string Title => DisplayName + (IsDirty ? " •" : "");

    /// <summary>Gets the upper-case method label shown in the tab header.</summary>
    public string MethodText => Protocol == RequestProtocol.Http ? Method.ToText() : Protocol.Badge();

    /// <summary>Gets the variable tokeniser and popup factory of this tab.</summary>
    public VariableContext Variables { get; }

    /// <summary>Gets the tab name without the dirty marker: the trimmed name, or "New Request" when it is empty.</summary>
    public string DisplayName => Name.Trim().Length == 0 ? DefaultName : Name.Trim();

    /// <summary>Creates an editor showing <paramref name="definition"/>, with it as the saved baseline.</summary>
    /// <param name="definition">The request to edit.</param>
    /// <param name="sender">The use case that sends the request.</param>
    /// <param name="scopes">Provides the variable scopes at send time.</param>
    /// <param name="isNew">Whether the request has never been saved.</param>
    /// <param name="dialogs">Used to pick files; <see langword="null"/> makes the pick commands do nothing.</param>
    /// <param name="scripting">Sends through the script pipeline; <see langword="null"/> sends plainly, without scripts.</param>
    /// <param name="oauth2Tokens">Backs the OAuth 2.0 token buttons; <see langword="null"/> leaves them disabled.</param>
    /// <param name="codeGeneration">Backs the code generation dialog; <see langword="null"/> disables the feature.</param>
    /// <param name="versionSupport">Tells whether HTTP/3 is available; <see langword="null"/> means it is not.</param>
    /// <param name="protocols">Creates the sessions of protocol requests; <see langword="null"/> makes them unavailable.</param>
    /// <param name="plugins">Offers the plugin authentication methods in the Auth tab; <see langword="null"/> offers none.</param>
    /// <returns>The editor.</returns>
    public static RequestEditorViewModel FromDefinition(
        HttpRequestDefinition definition,
        RequestSender sender,
        IVariableScopeProvider scopes,
        bool isNew = false,
        IDialogService? dialogs = null,
        ScriptSendServices? scripting = null,
        IOAuth2TokenService? oauth2Tokens = null,
        CodeGenerationServices? codeGeneration = null,
        IHttpVersionSupport? versionSupport = null,
        IProtocolSessionFactory? protocols = null,
        IPluginContributions? plugins = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(scopes);
        var editor = new RequestEditorViewModel(definition.Id, sender, scopes, dialogs, scripting, oauth2Tokens, codeGeneration, versionSupport?.IsHttp3Supported ?? false, protocols, plugins);
        editor.ApplyDraft(definition);
        editor._protocol = definition.Protocol;
        editor._passthrough = definition;
        editor.ReplaceSession(definition.Protocol, definition);
        editor._baseline = editor.ToDefinition();
        editor.IsNew = isNew;
        return editor;
    }

    /// <summary>Loads the editable fields of an HTTP definition into this draft; the baseline is kept, so the tab becomes dirty when they differ.</summary>
    /// <param name="definition">The definition to show.</param>
    public void ApplyDraft(HttpRequestDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Name = definition.Name;
        Method = definition.Method;
        BodyKind = definition.Body.Kind;
        BodyContentType = definition.Body.ContentType;
        BodyText = definition.Body.Kind == BodyKind.GraphQl ? "" : definition.Body.Text;
        GraphQlQuery = definition.Body.Kind == BodyKind.GraphQl ? definition.Body.Text : "";
        GraphQlVariables = definition.Body.GraphQlVariables;
        GraphQlOperationName = definition.Body.GraphQlOperationName;
        BinaryFilePath = definition.Body.FilePath;
        FollowRedirects = definition.Settings.FollowRedirects;
        TimeoutSeconds = definition.Settings.TimeoutSeconds;
        HttpVersion = definition.Settings.HttpVersion;
        Auth.Load(definition.Auth);
        Scripts.Load(definition.Scripts);
        LoadUrlAndParams(definition);
        Headers.Load(definition.Headers);
        UrlEncodedFields.Load(definition.Body.Kind == BodyKind.UrlEncoded
            ? definition.Body.Fields.Select(f => new KeyValueEntry(f.Key, f.Value, f.Enabled))
            : []);
        FormData.Load(definition.Body.Kind == BodyKind.FormData ? definition.Body.Fields : []);
        Refresh();
    }

    /// <summary>Creates an editor for a new, unsaved request.</summary>
    /// <param name="sender">The use case that sends the request.</param>
    /// <param name="scopes">Provides the variable scopes at send time.</param>
    /// <param name="dialogs">Used to pick files; <see langword="null"/> makes the pick commands do nothing.</param>
    /// <param name="scripting">Sends through the script pipeline; <see langword="null"/> sends plainly, without scripts.</param>
    /// <param name="oauth2Tokens">Backs the OAuth 2.0 token buttons; <see langword="null"/> leaves them disabled.</param>
    /// <param name="codeGeneration">Backs the code generation dialog; <see langword="null"/> disables the feature.</param>
    /// <param name="versionSupport">Tells whether HTTP/3 is available; <see langword="null"/> means it is not.</param>
    /// <param name="protocols">Creates the sessions of protocol requests; <see langword="null"/> makes them unavailable.</param>
    /// <param name="plugins">Offers the plugin authentication methods in the Auth tab; <see langword="null"/> offers none.</param>
    /// <returns>The editor.</returns>
    public static RequestEditorViewModel CreateNew(
        RequestSender sender,
        IVariableScopeProvider scopes,
        IDialogService? dialogs = null,
        ScriptSendServices? scripting = null,
        IOAuth2TokenService? oauth2Tokens = null,
        CodeGenerationServices? codeGeneration = null,
        IHttpVersionSupport? versionSupport = null,
        IProtocolSessionFactory? protocols = null,
        IPluginContributions? plugins = null) =>
        FromDefinition(HttpRequestDefinition.Create(DefaultName), sender, scopes, isNew: true, dialogs, scripting, oauth2Tokens, codeGeneration, versionSupport, protocols, plugins);

    /// <summary>Builds the domain request from the current state.</summary>
    /// <returns>The request; a blank name becomes "New Request".</returns>
    public HttpRequestDefinition ToDefinition()
    {
        var definition = BuildHttpDefinition() with { Protocol = Protocol };
        if (Session is { } session)
        {
            return session.ApplyTo(definition);
        }

        // No session (HTTP, or protocol unavailable): keep the options the request was loaded with.
        return definition with { WebSocket = _passthrough?.WebSocket, SocketIo = _passthrough?.SocketIo, Mqtt = _passthrough?.Mqtt, Grpc = _passthrough?.Grpc };
    }

    /// <summary>Resolves the target of the current WebSocket, SSE, Socket.IO or gRPC request: variables, parameters and authentication.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The target, or the reason it could not be built.</returns>
    /// <exception cref="InvalidOperationException">No protocol session factory is available.</exception>
    public Task<ProtocolTargetResult> ResolveTargetAsync(CancellationToken ct)
    {
        var protocols = _protocols ?? throw new InvalidOperationException("Protocol requests are not available.");
        return ProtocolTargetResolver.ResolveAsync(ToDefinition(), CurrentVariables(), protocols.Authenticator, ct);
    }

    /// <summary>Gets the variables of this request's scopes, to substitute in message texts.</summary>
    /// <returns>The variable source.</returns>
    public IVariableSource CurrentVariables() => _scopes.GetScopes(Id).CreateSource();

    /// <summary>Closes the protocol session, if any.</summary>
    /// <returns>A task that completes when the session is closed.</returns>
    public async ValueTask DisposeAsync()
    {
        Assistant = null;
        var session = Session;
        Session = null;
        if (session is not null)
        {
            await DisposeSessionAsync(session);
        }
    }

    private HttpRequestDefinition BuildHttpDefinition() => new(
        Id,
        Name.Trim().Length == 0 ? DefaultName : Name.Trim(),
        Method,
        QueryStringSync.Compose(UrlPartsOfCurrent() with { Params = [] }),
        QueryParams.ToEntries(),
        Headers.ToEntries(),
        BodyKind == BodyKind.GraphQl
            ? RequestBody.GraphQl(GraphQlQuery, GraphQlVariables, GraphQlOperationName)
            : new RequestBody(BodyKind, BodyContentType, BodyText, BodyFields(), BodyKind == BodyKind.Binary ? BinaryFilePath : ""),
        Auth.ToAuth(),
        new RequestSettings(FollowRedirects, TimeoutSeconds, HttpVersion),
        Scripts.ToSet());

    /// <summary>Records the current state as saved: the request is no longer new nor dirty.</summary>
    public void MarkSaved()
    {
        _baseline = ToDefinition();
        IsNew = false;
        Refresh();
    }

    /// <summary>Creates the code generation view model for the current, possibly unsaved, state of this editor.</summary>
    /// <returns>The view model.</returns>
    /// <exception cref="InvalidOperationException">Code generation is not available in this editor.</exception>
    public CodeGenerationViewModel CreateCodeGeneration()
    {
        var services = _codeGeneration ?? throw new InvalidOperationException("Code generation is not available.");
        return new CodeGenerationViewModel(
            services.Registry,
            () => RequestResolver.Resolve(ToDefinition(), _scopes.GetScopes(Id).CreateSource()),
            services.Preferences,
            services.Clipboard);
    }

    [RelayCommand(CanExecute = nameof(CanGenerateCode))]
    private void GenerateCode() => CodeGenerationRequested?.Invoke(this, EventArgs.Empty);

    private bool CanGenerateCode() => IsHttp && _codeGeneration is not null;

    [RelayCommand]
    private async Task PickBinaryFileAsync()
    {
        if (_dialogs is null)
        {
            return;
        }

        var path = await _dialogs.PickFileAsync(Strings.CommonSelectFile);
        if (path is not null)
        {
            BinaryFilePath = path;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSend), IncludeCancelCommand = true)]
    private async Task SendAsync(CancellationToken ct)
    {
        Response.ShowSending();
        var request = ToDefinition();
        if (_scripting is not null)
        {
            await SendScriptedAsync(_scripting, request, ct);
            return;
        }

        var report = await _sender.SendAsync(request, _scopes.GetScopes(Id), ct);
        Response.ShowReport(report);
        if (UsesLockedSecret(request))
        {
            Response.AddWarningLine(VaultLockedWarning);
        }

        if (report.Result.Failure?.Kind != SendFailureKind.Canceled)
        {
            Sent?.Invoke(this, new RequestSentEventArgs(request, report));
        }
    }

    private async Task SendScriptedAsync(ScriptSendServices services, HttpRequestDefinition request, CancellationToken ct)
    {
        var writable = _scopes.GetWritableScopes(Id);
        var input = new ScriptedSendInput(
            request,
            _scopes.GetScopes(Id),
            services.Chains.GetAncestors(Id).WithRequest(DisplayName, Scripts.ToSet()),
            writable.Contains(VariableScopeKind.Environment),
            writable.Contains(VariableScopeKind.Collection),
            services.Limits);
        var scripted = await services.Sender.SendAsync(input, ct);
        services.Console.AppendReport(scripted);
        foreach (var warning in scripted.Warnings)
        {
            services.Console.AppendSystem(ConsoleLevel.Warn, warning);
        }

        if (scripted.AbortedBy is { Status: ScriptRunStatus.Canceled })
        {
            // A canceled script is a canceled send, not a script failure.
            Response.ShowReport(new SendReport(SendResult.Fail(SendFailureKind.Canceled, Strings.RequestCanceled), []));
        }
        else
        {
            Response.ShowScripted(scripted);
        }

        if (scripted.Changes.Count > 0)
        {
            foreach (var error in await services.Variables.ApplyAsync(Id, scripted.Changes))
            {
                services.Console.AppendSystem(ConsoleLevel.Warn, Strings.RequestVariableChangesNotSaved(error));
            }
        }

        if (scripted.Report is { } report)
        {
            if (UsesLockedSecret(request))
            {
                Response.AddWarningLine(VaultLockedWarning);
            }

            if (report.Result.Failure?.Kind != SendFailureKind.Canceled)
            {
                Sent?.Invoke(this, new RequestSentEventArgs(scripted.SentDefinition ?? request, report));
            }
        }
    }

    // Every text the resolver substitutes: a secret used in the query, the auth or a form field is as silent as one in the URL.
    private bool UsesLockedSecret(HttpRequestDefinition request)
    {
        var enabled = request.QueryParams.Concat(request.Headers).Where(e => e.Enabled).SelectMany(e => new[] { e.Key, e.Value });
        var fields = request.Body.Fields.Where(f => f.Enabled).SelectMany(f => new[] { f.Key, f.Value });
        var auth = request.Auth;
        var pluginFields = (auth.Plugin?.Fields ?? []).Select(f => f.Value);
        return new[] { request.Url, request.Body.Text, auth.Username, auth.Password, auth.Token, auth.Key, auth.Value }
            .Concat(pluginFields)
            .Concat(enabled)
            .Concat(fields)
            .Any(text => Variables.Tokenize(text).Any(t => t.Hint is { IsSecret: true, Value.Length: 0 }));
    }

    /// <summary>The warning line added when a request uses a secret variable that is empty because the vault is locked.</summary>
    public static string VaultLockedWarning => Strings.RequestVaultLockedWarning;

    private bool CanSend() => IsHttp && Url.Trim().Length > 0;

    partial void OnNameChanged(string value) => Refresh();

    partial void OnMethodChanged(HttpMethodKind value) => Refresh();

    partial void OnUrlChanged(string value)
    {
        if (!_syncingUrl)
        {
            ParseUrlIntoParams(value);
        }

        Refresh();
    }

    partial void OnIsActiveChanged(bool value) => Variables.IsActive = value;

    partial void OnBodyKindChanged(BodyKind value)
    {
        OnPropertyChanged(nameof(IsGraphQlBody));
        OnPropertyChanged(nameof(GraphQlSchema));
        Refresh();
    }

    partial void OnBodyContentTypeChanged(RawContentType value) => Refresh();

    partial void OnBodyTextChanged(string value) => Refresh();

    partial void OnGraphQlQueryChanged(string value) => Refresh();

    partial void OnGraphQlVariablesChanged(string value)
    {
        OnPropertyChanged(nameof(GraphQlVariablesError));
        Refresh();
    }

    partial void OnGraphQlOperationNameChanged(string value) => Refresh();

    partial void OnBinaryFilePathChanged(string value) => Refresh();

    partial void OnFollowRedirectsChanged(bool value) => Refresh();

    partial void OnHttpVersionChanged(HttpVersionPreference value) => Refresh();

    partial void OnTimeoutSecondsChanged(int value)
    {
        if (value < 0)
        {
            TimeoutSeconds = 0;
            return;
        }

        Refresh();
    }

    partial void OnIsNewChanged(bool value) => Refresh();

    private void ReplaceSession(RequestProtocol protocol, HttpRequestDefinition current)
    {
        if (Session is { } old)
        {
            old.Changed -= OnSessionChanged;
            old.PropertyChanged -= OnSessionPropertyChanged;
            _ = DisposeSessionAsync(old);
        }

        Session = protocol == RequestProtocol.Http ? null : _protocols?.Create(protocol, this);
        if (Session is { } session)
        {
            session.Load(current with { Protocol = protocol });
            session.Changed += OnSessionChanged;
            session.PropertyChanged += OnSessionPropertyChanged;
        }
    }

    private static async Task DisposeSessionAsync(ProtocolSessionViewModel session)
    {
        try
        {
            await session.DisposeAsync();
        }
        catch (Exception)
        {
            // Closing a tab must not fail because a connection did not close cleanly.
        }
    }

    private void OnSessionChanged(object? sender, EventArgs e) => Refresh();

    private void OnSessionPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProtocolSessionViewModel.IsActive))
        {
            OnPropertyChanged(nameof(ProtocolPickerEnabled));
        }
    }

    private void RaiseProtocolChanged()
    {
        OnPropertyChanged(nameof(Protocol));
        OnPropertyChanged(nameof(Session));
        OnPropertyChanged(nameof(IsHttp));
        OnPropertyChanged(nameof(IsWebSocket));
        OnPropertyChanged(nameof(IsSse));
        OnPropertyChanged(nameof(IsSocketIo));
        OnPropertyChanged(nameof(IsMqtt));
        OnPropertyChanged(nameof(IsGrpc));
        RefreshAssistant();
        OnPropertyChanged(nameof(ShowsParams));
        OnPropertyChanged(nameof(ShowsHeaders));
        OnPropertyChanged(nameof(ShowsBody));
        OnPropertyChanged(nameof(ShowsScripts));
        OnPropertyChanged(nameof(ShowsAuth));
        OnPropertyChanged(nameof(ProtocolBadge));
        OnPropertyChanged(nameof(MethodText));
        OnPropertyChanged(nameof(ProtocolPickerEnabled));
        OnPropertyChanged(nameof(ProtocolUnavailable));
        SendCommand.NotifyCanExecuteChanged();
        GenerateCodeCommand.NotifyCanExecuteChanged();
        Refresh();
    }

    private UrlParts UrlPartsOfCurrent() => QueryStringSync.Parse(Url);

    // Legacy stored URLs may hold an inline query: its entries go first in the table.
    private void LoadUrlAndParams(HttpRequestDefinition definition)
    {
        var parts = QueryStringSync.Parse(definition.Url);
        QueryParams.Load([.. parts.Params, .. definition.QueryParams]);
        _syncingUrl = true;
        try
        {
            Url = ComposeFullUrl(parts.Prefix, parts.Fragment);
        }
        finally
        {
            _syncingUrl = false;
        }
    }

    private string ComposeFullUrl(string prefix, string fragment) =>
        QueryStringSync.Compose(prefix, [.. QueryParams.ToEntries().Where(e => e.Enabled)], fragment);

    private void ComposeUrlFromParams()
    {
        var parts = UrlPartsOfCurrent();
        _syncingUrl = true;
        try
        {
            Url = ComposeFullUrl(parts.Prefix, parts.Fragment);
        }
        finally
        {
            _syncingUrl = false;
        }

        Refresh();
    }

    // The i-th enabled row with a key takes the i-th parsed entry; extra rows go, extra entries are appended.
    private void ParseUrlIntoParams(string url)
    {
        var parsed = QueryStringSync.Parse(url).Params;
        List<KeyValueEntry> merged = [];
        var next = 0;
        foreach (var row in QueryParams.ToEntries())
        {
            if (!row.Enabled || row.Key.Length == 0)
            {
                merged.Add(row);
            }
            else if (next < parsed.Count)
            {
                merged.Add(parsed[next++]);
            }
        }

        merged.AddRange(parsed.Skip(next));
        QueryParams.Load(merged);
    }

    private IReadOnlyList<FormField> BodyFields() => BodyKind switch
    {
        BodyKind.UrlEncoded => [.. UrlEncodedFields.ToEntries().Select(e => new FormField(e.Key, e.Value, e.Enabled))],
        BodyKind.FormData => FormData.ToFields(),
        _ => [],
    };

    private void Refresh()
    {
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(MethodText));
    }
}
