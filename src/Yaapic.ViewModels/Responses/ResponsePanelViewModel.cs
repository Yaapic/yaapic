using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Http;
using Yaapic.Core.Responses;
using Yaapic.Core.Scripting;
using Yaapic.Core.Soap;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Ai;

namespace Yaapic.ViewModels.Responses;

/// <summary>Display-ready state of a response: status, time, size, body, headers, warnings and errors.</summary>
public sealed partial class ResponsePanelViewModel : ObservableObject
{
    private const double MinimumVisibleFraction = 0.005;
    private const int LargeSoapBody = 1024 * 1024;

    private readonly IDialogService? _dialogs;
    private readonly TimeProvider _time;
    private HttpResponseData? _response;
    private AssistantEntryPoints? _assistant;
    private Func<Task>? _explain;

    [ObservableProperty]
    private BodyViewMode _viewMode = BodyViewMode.Pretty;

    private ResponseState _state;
    private string _statusText = "";
    private StatusCategory _statusCategory;
    private string _durationText = "";
    private string _sizeText = "";
    private string _bodyText = "";
    private string _bodyLanguage = "text";
    private bool _isBinary;
    private string _binaryText = "";
    private IReadOnlyList<KeyValueEntry> _headers = [];
    private string? _errorMessage;
    private string? _unresolvedWarning;
    private IReadOnlyList<TimingRow> _timings = [];
    private string _protocolText = "";
    private string _connectionText = "";
    private string _totalText = "";
    private SoapFault? _soapFault;

    /// <summary>Initializes a new instance of the <see cref="ResponsePanelViewModel"/> class.</summary>
    /// <param name="dialogs">Used to copy and save the body; <see langword="null"/> makes both commands do nothing.</param>
    /// <param name="time">The clock stamping the response snapshots; defaults to the system clock.</param>
    public ResponsePanelViewModel(IDialogService? dialogs = null, TimeProvider? time = null)
    {
        _dialogs = dialogs;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Gets the comparison of the current response with the previous one or a pinned baseline.</summary>
    public ResponseDiffViewModel Diff { get; } = new();

    /// <summary>Raised when the user asks to see the response diff; the view switches to its Diff tab.</summary>
    public event EventHandler? ShowDiffRequested;

    /// <summary>Asks the view to show the Diff tab.</summary>
    public void RequestShowDiff() => ShowDiffRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Gets the tests and script errors of the last scripted send.</summary>
    public TestResultsViewModel Tests { get; } = new();

    /// <summary>Gets what the panel is showing.</summary>
    public ResponseState State
    {
        get => _state;
        private set
        {
            if (SetProperty(ref _state, value))
            {
                RefreshExplain();
            }
        }
    }

    /// <summary>Gets the response shown, or <see langword="null"/> when there is none.</summary>
    public HttpResponseData? Data => _response;

    /// <summary>Gets the failure shown, or <see langword="null"/> when the last send did not fail.</summary>
    public SendFailure? Failure => State == ResponseState.Failed ? new SendFailure(SendFailureKind.Unknown, ErrorMessage ?? Strings.RequestFailed) : null;

    /// <summary>Gets a value indicating whether "Explain with AI" is offered: the assistant is ready and there is a response or a failure.</summary>
    public bool IsExplainVisible => _assistant is { IsReady: true } && State is ResponseState.Completed or ResponseState.Failed;

    /// <summary>Connects the quick action to the assistant; called by the request editor.</summary>
    /// <param name="assistant">The assistant entry points, or <see langword="null"/> to disconnect.</param>
    /// <param name="explain">Runs the explain action for the owning request.</param>
    public void AttachAssistant(AssistantEntryPoints? assistant, Func<Task>? explain)
    {
        if (_assistant is not null)
        {
            _assistant.ReadinessChanged -= OnAssistantReadinessChanged;
        }

        (_assistant, _explain) = (assistant, explain);
        if (assistant is not null)
        {
            assistant.ReadinessChanged += OnAssistantReadinessChanged;
        }

        RefreshExplain();
    }

    private void OnAssistantReadinessChanged(object? sender, EventArgs e) => RefreshExplain();

    private void RefreshExplain()
    {
        OnPropertyChanged(nameof(IsExplainVisible));
        ExplainCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(IsExplainVisible))]
    private Task ExplainAsync() => _explain is { } explain ? explain() : Task.CompletedTask;

    /// <summary>Gets the status line, such as <c>200 OK</c>; the reason is omitted when empty.</summary>
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }

    /// <summary>Gets the class of the status code.</summary>
    public StatusCategory StatusCategory { get => _statusCategory; private set => SetProperty(ref _statusCategory, value); }

    /// <summary>Gets the elapsed time, such as <c>120 ms</c> or <c>1.23 s</c>.</summary>
    public string DurationText { get => _durationText; private set => SetProperty(ref _durationText, value); }

    /// <summary>Gets the body size, such as <c>1.5 KB</c>.</summary>
    public string SizeText { get => _sizeText; private set => SetProperty(ref _sizeText, value); }

    /// <summary>Gets the decoded body for the current <see cref="ViewMode"/>; empty for a binary body.</summary>
    public string BodyText { get => _bodyText; private set => SetProperty(ref _bodyText, value); }

    /// <summary>Gets the body language: <c>json</c>, <c>xml</c>, <c>html</c> or <c>text</c>.</summary>
    public string BodyLanguage { get => _bodyLanguage; private set => SetProperty(ref _bodyLanguage, value); }

    /// <summary>Gets a value indicating whether the body is binary.</summary>
    public bool IsBinary { get => _isBinary; private set => SetProperty(ref _isBinary, value); }

    /// <summary>Gets the placeholder shown for a binary body, such as <c>Binary content, 1.5 KB</c>.</summary>
    public string BinaryText { get => _binaryText; private set => SetProperty(ref _binaryText, value); }

    /// <summary>Gets the response headers in wire order.</summary>
    public IReadOnlyList<KeyValueEntry> Headers { get => _headers; private set => SetProperty(ref _headers, value); }

    /// <summary>Gets the failure message, or <see langword="null"/> when the request did not fail.</summary>
    public string? ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }

    /// <summary>Gets the timing phases as waterfall rows; empty when the response has no timings.</summary>
    public IReadOnlyList<TimingRow> Timings
    {
        get => _timings;
        private set
        {
            if (SetProperty(ref _timings, value))
            {
                OnPropertyChanged(nameof(HasTimings));
            }
        }
    }

    /// <summary>Gets a value indicating whether <see cref="Timings"/> has rows to show.</summary>
    public bool HasTimings => _timings.Count > 0;

    /// <summary>Gets the HTTP version, such as <c>HTTP/2</c>; empty when unknown.</summary>
    public string ProtocolText { get => _protocolText; private set => SetProperty(ref _protocolText, value); }

    /// <summary>Gets whether the connection was reused or new; empty when there are no timings.</summary>
    public string ConnectionText { get => _connectionText; private set => SetProperty(ref _connectionText, value); }

    /// <summary>Gets the total elapsed time the timing bars are relative to; empty when there are no timings.</summary>
    public string TotalText { get => _totalText; private set => SetProperty(ref _totalText, value); }

    /// <summary>Gets the SOAP fault banner, or <see langword="null"/> when the response is not a SOAP fault.</summary>
    public string? SoapFaultText => _soapFault?.Banner;

    /// <summary>Gets the SOAP fault detail, or <see langword="null"/> when there is none.</summary>
    public string? SoapFaultDetail => _soapFault?.Detail;

    /// <summary>Gets a value indicating whether the response is a SOAP fault.</summary>
    public bool HasSoapFault => _soapFault is not null;

    /// <summary>Gets the unresolved-variables warning, or <see langword="null"/> when every variable resolved.</summary>
    public string? UnresolvedWarning { get => _unresolvedWarning; private set => SetProperty(ref _unresolvedWarning, value); }

    /// <summary>Adds a line to the unresolved-variables warning.</summary>
    /// <param name="line">The line to add.</param>
    public void AddWarningLine(string line) =>
        UnresolvedWarning = UnresolvedWarning is null ? line : UnresolvedWarning + Environment.NewLine + line;

    /// <summary>Shows that a request is in flight and drops the previous result.</summary>
    public void ShowSending()
    {
        ResetDisplay();
        State = ResponseState.Sending;
    }

    /// <summary>Shows the outcome of a send.</summary>
    /// <param name="report">The report to display.</param>
    public void ShowReport(SendReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        ResetDisplay();
        UnresolvedWarning = report.UnresolvedVariables.Count == 0
            ? null
            : Strings.VariablesUnresolved(string.Join(", ", report.UnresolvedVariables));

        if (report.Result.Response is not { } response)
        {
            State = ResponseState.Failed;
            ErrorMessage = report.Result.Failure?.Message ?? Strings.RequestFailed;
            return;
        }

        _response = response;
        State = ResponseState.Completed;
        StatusText = response.ReasonPhrase.Length == 0
            ? response.StatusCode.ToString(CultureInfo.InvariantCulture)
            : $"{response.StatusCode} {response.ReasonPhrase}";
        StatusCategory = (response.StatusCode / 100) switch
        {
            2 => StatusCategory.Success,
            3 => StatusCategory.Redirect,
            4 => StatusCategory.ClientError,
            5 => StatusCategory.ServerError,
            _ => StatusCategory.Informational,
        };
        DurationText = FormatDuration(response.Duration);
        SizeText = FormatSize(response.SizeBytes);
        Headers = response.Headers;
        ProtocolText = response.Protocol;
        ApplyTimings(response);
        ApplyBody();
        ApplySoapFault(response);
        Diff.Record(response, _time.GetLocalNow());
    }

    /// <summary>Shows the outcome of a send with scripts.</summary>
    /// <param name="report">The scripted report to display.</param>
    public void ShowScripted(ScriptedSendReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.AbortedBy is { } aborted)
        {
            ResetDisplay();
            State = ResponseState.Failed;
            var message = aborted.Error?.Message;
            ErrorMessage = Strings.ResponsePreRequestFailed(
                aborted.Origin,
                string.IsNullOrEmpty(message) ? ScriptErrorItemViewModel.StatusTextFor(aborted.Status) : message);
        }
        else if (report.Skipped)
        {
            ResetDisplay();
            State = ResponseState.Failed;
            ErrorMessage = Strings.ResponseSkippedByScript;
        }
        else
        {
            ShowReport(report.Report!);
        }

        Tests.Show(report.Runs);
    }

    /// <summary>Resets the panel to <see cref="ResponseState.Empty"/> and forgets the diff snapshots, except the pinned baseline.</summary>
    public void Clear()
    {
        ResetDisplay();
        Diff.Clear();
    }

    private void ResetDisplay()
    {
        _response = null;
        State = ResponseState.Empty;
        StatusText = "";
        StatusCategory = StatusCategory.Informational;
        DurationText = "";
        SizeText = "";
        BodyText = "";
        BodyLanguage = "text";
        IsBinary = false;
        BinaryText = "";
        Headers = [];
        ErrorMessage = null;
        UnresolvedWarning = null;
        Timings = [];
        ProtocolText = "";
        ConnectionText = "";
        TotalText = "";
        Tests.Clear();
        SetSoapFault(null);
        RefreshCommands();
    }

    private void SetSoapFault(SoapFault? fault)
    {
        _soapFault = fault;
        OnPropertyChanged(nameof(SoapFaultText));
        OnPropertyChanged(nameof(SoapFaultDetail));
        OnPropertyChanged(nameof(HasSoapFault));
    }

    private void ApplySoapFault(HttpResponseData response)
    {
        if (response.Body.Length <= LargeSoapBody)
        {
            SetSoapFault(SoapFaultReader.TryRead(response, out var fault) ? fault : null);
            return;
        }

        _ = ApplySoapFaultAsync(response);
    }

    private async Task ApplySoapFaultAsync(HttpResponseData response)
    {
        var fault = await Task.Run(() => SoapFaultReader.TryRead(response, out var f) ? f : null);
        if (ReferenceEquals(_response, response))
        {
            SetSoapFault(fault);
        }
    }

    private void RefreshCommands()
    {
        CopyBodyCommand.NotifyCanExecuteChanged();
        SaveBodyCommand.NotifyCanExecuteChanged();
    }

    private bool CanCopyBody() => _response is not null && !IsBinary;

    private bool CanSaveBody() => _response is not null;

    [RelayCommand(CanExecute = nameof(CanCopyBody))]
    private async Task CopyBodyAsync()
    {
        if (_dialogs is not null)
        {
            await _dialogs.SetClipboardTextAsync(BodyText);
        }
    }

    [RelayCommand(CanExecute = nameof(CanSaveBody))]
    private async Task SaveBodyAsync()
    {
        if (_dialogs is not null && _response is { } response)
        {
            await _dialogs.SaveFileAsync(SuggestedName(response.ContentType), response.Body);
        }
    }

    private static string SuggestedName(string? contentType)
    {
        var mediaType = (contentType ?? "").Split(';')[0].Trim().ToLowerInvariant();
        var extension = mediaType switch
        {
            "application/json" => "json",
            "application/xml" or "text/xml" => "xml",
            "text/html" => "html",
            "text/javascript" or "application/javascript" => "js",
            _ when mediaType.StartsWith("text/", StringComparison.Ordinal) => "txt",
            _ => mediaType.EndsWith("+json", StringComparison.Ordinal) ? "json"
                : mediaType.EndsWith("+xml", StringComparison.Ordinal) ? "xml" : "bin",
        };
        return "response." + extension;
    }

    partial void OnViewModeChanged(BodyViewMode value) => ApplyBody();

    private void ApplyBody()
    {
        if (_response is null)
        {
            return;
        }

        var body = ResponseFormatter.Format(_response, ViewMode);
        BodyText = body.Text;
        BodyLanguage = body.Language;
        IsBinary = body.IsBinary;
        BinaryText = body.IsBinary ? Strings.ResponseBinaryContent(SizeText) : "";
        RefreshCommands();
    }

    private void ApplyTimings(HttpResponseData response)
    {
        if (response.Timings is not { } t)
        {
            return;
        }

        var total = response.Duration > TimeSpan.Zero ? response.Duration : t.Sum;
        var rows = new List<TimingRow>(5);
        var offset = 0.0;

        void Add(string label, TimeSpan? duration)
        {
            if (duration is not { } d)
            {
                rows.Add(new TimingRow(label, Strings.TimingNotAvailable, 0, Math.Clamp(offset, 0, 1), false));
                return;
            }

            var fraction = d <= TimeSpan.Zero || total <= TimeSpan.Zero
                ? 0
                : Math.Clamp(Math.Max(d / total, MinimumVisibleFraction), 0, 1);
            rows.Add(new TimingRow(label, FormatDuration(d), fraction, Math.Clamp(offset, 0, 1), true));
            offset += fraction;
        }

        if (!t.ConnectionReused)
        {
            Add(Strings.TimingDns, t.Dns);
            Add(Strings.TimingTcp, t.Connect);
            Add(Strings.TimingTls, t.Tls);
        }

        Add(Strings.TimingWaiting, t.Wait);
        Add(Strings.TimingDownload, t.Download);
        ConnectionText = t.ConnectionReused ? Strings.TimingConnectionReused : Strings.TimingNewConnection;
        TotalText = FormatDuration(response.Duration);
        Timings = rows;
    }

    internal static string FormatDuration(TimeSpan duration) => ResponseText.FormatDuration(duration);

    private static string FormatSize(long bytes) => ResponseText.FormatSize(bytes);
}
