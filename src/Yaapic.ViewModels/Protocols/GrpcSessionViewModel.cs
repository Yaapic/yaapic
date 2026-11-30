using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Grpc.Calls;
using Yaapic.Core.Grpc.Json;
using Yaapic.Core.Grpc.Proto;
using Yaapic.Core.Grpc.Reflection;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Core.Realtime;
using Yaapic.Core.Responses;
using Yaapic.Core.Variables;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Protocols;

/// <summary>The session of a gRPC request: schema source, method picker and request message and the call: invoke, stream, cancel and the final result.</summary>
public sealed partial class GrpcSessionViewModel : ProtocolSessionViewModel
{
    private readonly RequestEditorViewModel _editor;
    private readonly ProtocolServices _services;
    private readonly IDialogService _dialogs;
    private readonly MessageLog _log;
    private readonly GrpcSession _session;
    private ProtoMethod? _called;
    private bool _loading;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadSchemaCommand))]
    private bool _isLoadingSchema;

    [ObservableProperty]
    private GrpcSchemaSource _source;

    [ObservableProperty]
    private string _schemaError = "";

    [ObservableProperty]
    private string _schemaStatus = "";

    [ObservableProperty]
    private ProtoSchema? _schema;

    [ObservableProperty]
    private string? _selectedService;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExampleCommand))]
    private GrpcMethodRowViewModel? _selectedMethod;

    [ObservableProperty]
    private string _methodName = "";

    [ObservableProperty]
    private string _message = "";

    [ObservableProperty]
    private string _composerError = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand), nameof(EndStreamCommand))]
    private bool _canSend;

    [ObservableProperty]
    private string _responseJson = "";

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private bool _statusIsOk;

    [ObservableProperty]
    private string _statusDetail = "";

    [ObservableProperty]
    private string _timeText = "";

    [ObservableProperty]
    private string _sizeText = "";

    /// <summary>Initializes a new instance of the <see cref="GrpcSessionViewModel"/> class.</summary>
    /// <param name="editor">The editor that owns the session.</param>
    /// <param name="services">The services used to load schemas.</param>
    /// <param name="dialogs">The dialog service.</param>
    public GrpcSessionViewModel(RequestEditorViewModel editor, ProtocolServices services, IDialogService dialogs)
        : this(editor, services, dialogs, new MessageLog(services.Time))
    {
    }

    private GrpcSessionViewModel(RequestEditorViewModel editor, ProtocolServices services, IDialogService dialogs, MessageLog log)
        : base(RequestProtocol.Grpc, new MessageLogViewModel(log, dialogs))
    {
        ArgumentNullException.ThrowIfNull(editor);
        _editor = editor;
        _services = services;
        _dialogs = dialogs;
        _log = log;
        _session = new GrpcSession(services.Grpc, log, services.Time);
        _session.StateChanged += (_, _) => PostToUi(ApplyState);
        _session.Completed += (_, result) => PostToUi(() => ShowResult(result));
        PrimaryCommand = new AsyncRelayCommand(ToggleAsync);
        ProtoFiles.CollectionChanged += OnPathsChanged;
        ImportPaths.CollectionChanged += OnPathsChanged;
    }

    /// <summary>Gets the schema sources offered by the picker.</summary>
    public static IReadOnlyList<GrpcSchemaSource> Sources { get; } = [GrpcSchemaSource.Reflection, GrpcSchemaSource.Files];

    /// <summary>Gets the <c>.proto</c> files used when the source is files.</summary>
    public ObservableCollection<string> ProtoFiles { get; } = [];

    /// <summary>Gets the import search paths.</summary>
    public ObservableCollection<string> ImportPaths { get; } = [];

    /// <summary>Gets the full names of the services of the loaded schema, sorted.</summary>
    public ObservableCollection<string> Services { get; } = [];

    /// <summary>Gets the methods of the selected service.</summary>
    public ObservableCollection<GrpcMethodRowViewModel> Methods { get; } = [];

    /// <summary>Gets the localized streaming kind of the selected method, or an empty text.</summary>
    public string MethodKindText => SelectedMethod?.KindText ?? "";

    /// <inheritdoc/>
    public override IAsyncRelayCommand PrimaryCommand { get; }

    /// <summary>Gets the response headers of the last call.</summary>
    public ObservableCollection<KeyValueEntry> ResponseHeaders { get; } = [];

    /// <summary>Gets the trailers of the last call.</summary>
    public ObservableCollection<KeyValueEntry> Trailers { get; } = [];

    /// <summary>Gets a value indicating whether the message log is shown: server streaming and bidirectional methods.</summary>
    public bool ShowsLog => (_called ?? SelectedMethod?.Method) is { ServerStreaming: true };

    /// <summary>Gets a value indicating whether the unary response is shown: unary and client streaming methods.</summary>
    public bool ShowsResponse => (_called ?? SelectedMethod?.Method) is { ServerStreaming: false };

    /// <inheritdoc/>
    public override string PrimaryText => IsActive ? Strings.GrpcCancel : Strings.GrpcInvoke;

    /// <inheritdoc/>
    public override ValueTask DisposeAsync() => _session.DisposeAsync();

    /// <inheritdoc/>
    public override HttpRequestDefinition ApplyTo(HttpRequestDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition with { Grpc = new GrpcOptions(Source, [.. ProtoFiles], [.. ImportPaths], MethodName, Message) };
    }

    /// <inheritdoc/>
    public override void Load(HttpRequestDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var options = definition.Grpc ?? GrpcOptions.Default;
        _loading = true;
        try
        {
            Source = options.Source;
            Replace(ProtoFiles, options.ProtoFiles);
            Replace(ImportPaths, options.ImportPaths);
            Schema = null;
            MethodName = options.Method;
            Message = options.Message;
        }
        finally
        {
            _loading = false;
        }
    }

    partial void OnSourceChanged(GrpcSchemaSource value)
    {
        Schema = null;
        SchemaError = "";
        RaiseChangedUnlessLoading();
    }

    partial void OnMethodNameChanged(string value) => RaiseChangedUnlessLoading();

    partial void OnMessageChanged(string value)
    {
        ComposerError = "";
        RaiseChangedUnlessLoading();
    }

    partial void OnSchemaChanged(ProtoSchema? value)
    {
        Services.Clear();
        SelectedService = null;
        if (value is null)
        {
            SchemaStatus = "";
            return;
        }

        foreach (var name in value.Services.Select(s => s.FullName).Order(StringComparer.Ordinal))
        {
            Services.Add(name);
        }

        SchemaStatus = Strings.GrpcSchemaStatus(value.Services.Count, value.Services.Sum(s => s.Methods.Count));
        // The saved method is selected once the schema knows it; otherwise it stays as text.
        var saved = value.Services.FirstOrDefault(s => s.Methods.Any(m => m.FullName == MethodName));
        if (saved is not null)
        {
            SelectedService = saved.FullName;
            SelectedMethod = Methods.FirstOrDefault(m => m.FullName == MethodName);
        }
    }

    partial void OnSelectedServiceChanged(string? value)
    {
        Methods.Clear();
        SelectedMethod = null;
        var service = Schema?.Services.FirstOrDefault(s => s.FullName == value);
        foreach (var method in (service?.Methods ?? []).OrderBy(m => m.Name, StringComparer.Ordinal))
        {
            Methods.Add(new GrpcMethodRowViewModel(method));
        }
    }

    partial void OnSelectedMethodChanged(GrpcMethodRowViewModel? value)
    {
        OnPropertyChanged(nameof(MethodKindText));
        OnPropertyChanged(nameof(ShowsLog));
        OnPropertyChanged(nameof(ShowsResponse));
        if (value is not null)
        {
            MethodName = value.FullName;
        }
    }

    [RelayCommand]
    private async Task AddProtoFileAsync()
    {
        if (await _dialogs.PickFileAsync(Strings.GrpcAddProto) is { Length: > 0 } path)
        {
            ProtoFiles.Add(Stored(path));
        }
    }

    [RelayCommand]
    private void RemoveProtoFile(string path) => ProtoFiles.Remove(path);

    [RelayCommand]
    private async Task AddImportPathAsync()
    {
        if (await _dialogs.PickFolderAsync(Strings.GrpcAddImportPath) is { Length: > 0 } path)
        {
            ImportPaths.Add(Stored(path));
        }
    }

    [RelayCommand]
    private void RemoveImportPath(string path) => ImportPaths.Remove(path);

    [RelayCommand(CanExecute = nameof(CanLoadSchema))]
    private async Task LoadSchemaAsync()
    {
        SchemaError = "";
        IsLoadingSchema = true;
        try
        {
            var (schema, error) = Source == GrpcSchemaSource.Reflection ? await LoadByReflectionAsync() : await LoadFromFilesAsync();
            Schema = schema;
            SchemaError = schema is null ? error ?? "" : "";
        }
        finally
        {
            IsLoadingSchema = false;
        }
    }

    private bool CanLoadSchema() => !IsLoadingSchema;

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        ComposerError = await _session.SendAsync(Resolved(Message), CancellationToken.None) ?? "";
    }

    [RelayCommand(CanExecute = nameof(CanSend))]
    private Task EndStreamAsync() => _session.EndStreamAsync();

    private async Task ToggleAsync()
    {
        if (IsActive)
        {
            await _session.CancelAsync();
            return;
        }

        ComposerError = "";
        ClearResult();
        if (Schema is null)
        {
            await LoadSchemaAsync();
            if (Schema is null)
            {
                return;
            }
        }

        var method = Schema.Services.SelectMany(s => s.Methods).FirstOrDefault(m => m.FullName == MethodName);
        if (method is null)
        {
            ComposerError = Strings.GrpcMethodNotFound(MethodName);
            return;
        }

        if (await ResolveTargetOrLogAsync(_editor, _log) is not { } target)
        {
            return;
        }

        var message = VariableResolver.Resolve(Message, _editor.CurrentVariables());
        target = target with { Unresolved = [.. target.Unresolved.Union(message.Unresolved)] };
        var seconds = _editor.ToDefinition().Settings.TimeoutSeconds;
        _called = method;
        OnPropertyChanged(nameof(ShowsLog));
        OnPropertyChanged(nameof(ShowsResponse));
        ComposerError = await _session.StartAsync(target, method, message.Text, seconds > 0 ? TimeSpan.FromSeconds(seconds) : null, CancellationToken.None) ?? "";
    }

    private string Resolved(string text)
    {
        var resolved = VariableResolver.Resolve(text, _editor.CurrentVariables());
        if (resolved.Unresolved.Count > 0)
        {
            _log.AddSystem(Strings.RealtimeUnresolved(string.Join(", ", resolved.Unresolved)));
        }

        return resolved.Text;
    }

    private void ApplyState()
    {
        IsActive = _session.IsCalling;
        CanSend = _session.CanSend;
        StateText = IsActive ? Strings.GrpcInvoke : "";
        if (!IsActive)
        {
            _called = null;
            OnPropertyChanged(nameof(ShowsLog));
            OnPropertyChanged(nameof(ShowsResponse));
        }

        OnPropertyChanged(nameof(PrimaryText));
    }

    private void ClearResult()
    {
        ResponseJson = "";
        StatusText = "";
        StatusIsOk = false;
        StatusDetail = "";
        TimeText = "";
        SizeText = "";
        ResponseHeaders.Clear();
        Trailers.Clear();
    }

    private void ShowResult(GrpcCallResult result)
    {
        ResponseJson = result.ResponseJson ?? "";
        StatusText = $"{result.Status.Name} ({result.Status.Code})";
        StatusIsOk = result.Status.Code == 0;
        StatusDetail = result.Status.Detail;
        TimeText = ResponseText.FormatDuration(result.Duration);
        SizeText = ResponseText.FormatSize(result.ResponseBytes);
        Replace(ResponseHeaders, result.Headers);
        Replace(Trailers, result.Trailers);
    }

    private static void Replace(ObservableCollection<KeyValueEntry> target, IReadOnlyList<KeyValueEntry> values)
    {
        target.Clear();
        foreach (var value in values)
        {
            target.Add(value);
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedMethod))]
    private async Task ExampleAsync()
    {
        if (SelectedMethod is not { } row)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(Message) && !await _dialogs.ConfirmAsync(Strings.GrpcExample, Strings.GrpcReplaceMessage))
        {
            return;
        }

        Message = ProtoExampleGenerator.Generate(row.Method.Input);
    }

    private bool HasSelectedMethod() => SelectedMethod is not null;

    private async Task<(ProtoSchema? Schema, string? Error)> LoadByReflectionAsync()
    {
        var resolved = await _editor.ResolveTargetAsync(CancellationToken.None);
        if (resolved.Target is not { } target)
        {
            return (null, resolved.Error);
        }

        var metadata = GrpcMetadata.From(target.Headers, out _);
        var result = await new GrpcReflectionClient(_services.Grpc).LoadAsync(target.Url, metadata, target.ConnectTimeout, CancellationToken.None);
        return (result.Schema, result.Error);
    }

    private async Task<(ProtoSchema? Schema, string? Error)> LoadFromFilesAsync()
    {
        if (ProtoFiles.Count == 0)
        {
            return (null, Strings.GrpcNoProtoFiles);
        }

        var result = await new ProtoSchemaLoader(_services.Protos).LoadAsync(
            [.. ProtoFiles.Select(Absolute)], [.. ImportPaths.Select(Absolute)], CancellationToken.None);
        return result.Errors.Count > 0 ? (null, string.Join('\n', result.Errors)) : (result.Schema, null);
    }

    // Paths inside the workspace are stored relative, with '/' separators, so the request stays portable.
    private string Stored(string path)
    {
        var root = _services.WorkspaceRoot;
        if (root.Length == 0)
        {
            return path;
        }

        var relative = Path.GetRelativePath(root, path);
        return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? path : relative.Replace('\\', '/');
    }

    private string Absolute(string path) => Path.IsPathRooted(path) ? path : Path.Combine(_services.WorkspaceRoot, path);

    private static void Replace(ObservableCollection<string> target, IReadOnlyList<string> values)
    {
        target.Clear();
        foreach (var value in values)
        {
            target.Add(value);
        }
    }

    private void OnPathsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Schema = null;
        RaiseChangedUnlessLoading();
    }

    private void RaiseChangedUnlessLoading()
    {
        if (!_loading)
        {
            RaiseChanged();
        }
    }
}
