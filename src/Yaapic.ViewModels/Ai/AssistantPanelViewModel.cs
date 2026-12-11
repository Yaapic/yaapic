using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Ai;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Ai;

/// <summary>
/// The assistant panel: conversation, input, context chips, send and stop, streaming, errors with a manual retry, and the token and
/// cost status (ADR 0035, ADR 0036). It mirrors the conversation on the context it was created on, because answers stream in from
/// background threads.
/// </summary>
public sealed partial class AssistantPanelViewModel : ObservableObject
{
    private readonly AiAssistantService _service;
    private readonly AiTaskContext _contexts;
    private readonly Func<AiEditorState> _editorState;
    private readonly IAssistantDialogs _dialogs;
    private readonly IProposalTarget _target;
    private readonly TimeProvider _time;
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;
    private readonly AiConversation _conversation = new();
    private readonly HashSet<AiContextPart> _removed = [];
    private CancellationTokenSource? _cts;
    private AiOutboundPreview? _lastPreview;
    private AiTaskPlan? _lastPlan;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private string _inputText = "";

    [ObservableProperty]
    private bool _includeActiveRequest = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand), nameof(StopCommand), nameof(DocumentRequestCommand))]
    private bool _isBusy;

    /// <summary>Initializes a new instance.</summary>
    /// <param name="service">The assistant service.</param>
    /// <param name="contexts">The context recipes.</param>
    /// <param name="editorState">Gives what the editor shows now.</param>
    /// <param name="dialogs">The dialogs.</param>
    /// <param name="target">Where reviewed proposals are applied.</param>
    /// <param name="time">The clock ticking the retry countdowns.</param>
    public AssistantPanelViewModel(
        AiAssistantService service, AiTaskContext contexts, Func<AiEditorState> editorState, IAssistantDialogs dialogs, IProposalTarget target,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(contexts);
        ArgumentNullException.ThrowIfNull(editorState);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(time);
        (_service, _contexts, _editorState, _dialogs, _target, _time) = (service, contexts, editorState, dialogs, target, time);
        _service.ReadinessChanged += (_, _) => Post(Refresh);
        _conversation.EntriesChanged += (_, _) => Post(SyncEntries);
    }

    /// <summary>Raised when the user asks to set the assistant up; the shell opens the settings.</summary>
    public event EventHandler? SettingsRequested;

    /// <summary>Gets the readiness of the assistant, updated live.</summary>
    public AiReadinessState Readiness => _service.Readiness;

    /// <summary>Gets a value indicating whether messages can be sent.</summary>
    public bool IsReady => Readiness == AiReadinessState.Ready;

    /// <summary>Gets why the assistant cannot be used, or an empty text when it is ready.</summary>
    public string NotReadyText => Readiness switch
    {
        AiReadinessState.Ready => "",
        AiReadinessState.Off => Strings.AiPanelOff,
        var state => new AiNotReadyException(state).Message,
    };

    /// <summary>Gets "provider - model".</summary>
    public string ProviderText
    {
        get
        {
            var s = _service.Settings;
            var name = AiProviderDefaults.Presets.FirstOrDefault(p => p.Kind == s.Provider && p.BaseUrl == s.EffectiveBaseUrl)?.Name
                ?? s.Provider.ToString();
            return Strings.AiPanelProvider(name, s.Model);
        }
    }

    /// <summary>Gets the lines of the conversation.</summary>
    public ObservableCollection<AssistantEntryViewModel> Entries { get; } = [];

    /// <summary>Gets the parts the next message attaches.</summary>
    public ObservableCollection<AssistantChipViewModel> ContextChips { get; } = [];

    /// <summary>Gets the token and cost line.</summary>
    public string StatusText
    {
        get
        {
            var last = _conversation.Entries.LastOrDefault(e => e.InputTokens is not null || e.OutputTokens is not null);
            if (last is null)
            {
                return Strings.AiPanelTokensUnknown;
            }

            var (inTotal, outTotal) = (_conversation.TotalInputTokens, _conversation.TotalOutputTokens);
            var text = Strings.AiPanelTokens(last.InputTokens ?? 0, last.OutputTokens ?? 0, inTotal, outTotal);
            var s = _service.Settings;
            return AiCost.Estimate(inTotal, outTotal, s.InputPricePerMillion, s.OutputPricePerMillion) is { } cost
                ? $"{text} - {Strings.AiPanelCost(cost.ToString("0.####", CultureInfo.CurrentCulture))}"
                : text;
        }
    }

    /// <summary>Recomputes what depends on the settings and on the editor (call it when the panel opens or the settings were saved).</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(Readiness));
        OnPropertyChanged(nameof(IsReady));
        OnPropertyChanged(nameof(NotReadyText));
        OnPropertyChanged(nameof(ProviderText));
        OnPropertyChanged(nameof(StatusText));
        DocumentRequestCommand.NotifyCanExecuteChanged();
        RebuildChips();
    }

    /// <summary>Runs a quick action: opens the panel, previews the message when required, then sends it.</summary>
    /// <param name="plan">The task and its context parts.</param>
    /// <param name="userText">The text of the message.</param>
    /// <returns>A task that completes when the answer ended or the user cancelled.</returns>
    public async Task RunAsync(AiTaskPlan plan, string userText)
    {
        ArgumentNullException.ThrowIfNull(plan);
        IsOpen = true;
        await PreviewAndSendAsync(plan, userText);
    }

    partial void OnIncludeActiveRequestChanged(bool value)
    {
        _removed.Clear();
        RebuildChips();
    }

    [RelayCommand(CanExecute = nameof(CanDocumentRequest))]
    private Task DocumentRequestAsync() => RunAsync(_contexts.DocumentRequest(_editorState()), "");

    private bool CanDocumentRequest() => IsReady && !IsBusy && _editorState().Request is not null;

    [RelayCommand]
    private void SetUp() => SettingsRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        var text = InputText;
        var plan = _contexts.Chat(_editorState(), IncludeActiveRequest);
        plan = plan with { Parts = [.. plan.Parts.Where(p => !_removed.Contains(p))] };
        if (await PreviewAndSendAsync(plan, text))
        {
            InputText = "";
        }
    }

    private bool CanSend() => !IsBusy && !string.IsNullOrWhiteSpace(InputText);

    [RelayCommand(CanExecute = nameof(IsBusy))]
    private void Stop() => _cts?.Cancel();

    [RelayCommand]
    private void NewConversation()
    {
        _cts?.Cancel();
        _conversation.Clear();
        SyncEntries();
        _removed.Clear();
        OnPropertyChanged(nameof(StatusText));
        RebuildChips();
    }

    private async Task<bool> PreviewAndSendAsync(AiTaskPlan plan, string userText)
    {
        if (IsBusy)
        {
            return false;
        }

        if (!IsReady)
        {
            AddSystemLine(NotReadyText);
            return false;
        }

        AiOutboundPreview? preview;
        try
        {
            preview = _service.Prepare(_conversation, plan.Task, userText, plan.Parts, plan.Language, Localizer.Pick("English", "French"));
            if (_service.MustPreview(_conversation))
            {
                preview = await _dialogs.ShowPreviewAsync(new AiOutboundPreviewViewModel(preview));
            }
        }
        catch (AiNotReadyException ex)
        {
            AddSystemLine(ex.Message);
            return false;
        }

        if (preview is null)
        {
            return false;
        }

        _removed.Clear();
        await SendPreviewAsync(preview, plan);
        RebuildChips();
        return true;
    }

    private async Task SendPreviewAsync(AiOutboundPreview preview, AiTaskPlan plan)
    {
        (_lastPreview, _lastPlan) = (preview, plan);
        using var cts = new CancellationTokenSource();
        _cts = cts;
        IsBusy = true;
        try
        {
            await _service.SendAsync(_conversation, preview, plan.Language, plan.Phase, cts.Token);
        }
        catch (AiNotReadyException ex)
        {
            AddSystemLine(ex.Message);
        }
        finally
        {
            IsBusy = false;
            _cts = null;
            OnPropertyChanged(nameof(StatusText));
        }
    }

    private Task RetryAsync() =>
        _lastPreview is { } preview && _lastPlan is { } plan && !IsBusy ? SendPreviewAsync(preview, plan) : Task.CompletedTask;

    private void AddSystemLine(string text) => _conversation.Add(new AiChatEntry { Text = text });

    private void RebuildChips()
    {
        ContextChips.Clear();
        foreach (var part in _contexts.Chat(_editorState(), IncludeActiveRequest).Parts.Where(p => !_removed.Contains(p)))
        {
            ContextChips.Add(new AssistantChipViewModel(part, RemoveChip));
        }
    }

    private void RemoveChip(AssistantChipViewModel chip)
    {
        _removed.Add(chip.Part);
        ContextChips.Remove(chip);
    }

    private void SyncEntries()
    {
        var list = _conversation.Entries;
        if (list.Count < Entries.Count)
        {
            foreach (var e in Entries)
            {
                e.Dispose();
            }

            Entries.Clear();
        }

        for (var i = Entries.Count; i < list.Count; i++)
        {
            Entries.Add(new AssistantEntryViewModel(
                list[i], _time, Post, () => _service.Settings.MaxOutputTokens,
                p => _dialogs.ShowReviewAsync(new ProposalReviewViewModel(p, _target)), _dialogs.SetClipboardTextAsync, RetryAsync));
        }

        OnPropertyChanged(nameof(StatusText));
    }

    private void Post(Action action)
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
}
