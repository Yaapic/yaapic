using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Ai;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Ai;

/// <summary>The view model of the outbound preview dialog: what will be sent, with the parts the user may untick (ADR 0036).</summary>
public sealed partial class AiOutboundPreviewViewModel : ObservableObject
{
    private string _summaryText = "";

    /// <summary>Initializes a new instance.</summary>
    /// <param name="preview">What is about to be sent.</param>
    public AiOutboundPreviewViewModel(AiOutboundPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        Preview = preview;
        Parts = [.. preview.Parts.Select((p, i) => new AiPreviewPartViewModel(p, !preview.Excluded.Contains(i), Refresh))];
        Result = preview;
        Refresh();
    }

    /// <summary>Raised when the dialog should close, after <see cref="SendCommand"/> or <see cref="CancelCommand"/>.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Gets what was about to be sent, before any change.</summary>
    public AiOutboundPreview Preview { get; }

    /// <summary>Gets the preview with the unticked parts left out.</summary>
    public AiOutboundPreview Result { get; private set; }

    /// <summary>Gets what the dialog returns: <see cref="Result"/> after "Send", <see langword="null"/> after "Cancel".</summary>
    public AiOutboundPreview? Outcome { get; private set; }

    /// <summary>Gets "To {host}, model {model}".</summary>
    public string HeaderText => Strings.AiPreviewHeader(Preview.Host, Preview.Model);

    /// <summary>Gets the context parts with their tick boxes.</summary>
    public IReadOnlyList<AiPreviewPartViewModel> Parts { get; }

    /// <summary>Gets the system prompt.</summary>
    public string SystemText => Preview.System;

    /// <summary>Gets the user message text.</summary>
    public string UserText => Preview.UserText;

    /// <summary>Gets how many earlier messages are sent; empty when none.</summary>
    public string HistoryCountText => Preview.History.Count == 0 ? "" : Strings.AiPreviewHistory(Preview.History.Count);

    /// <summary>Gets "{n} characters, about {n} tokens, {n} values hidden", updated live.</summary>
    public string SummaryText { get => _summaryText; private set => SetProperty(ref _summaryText, value); }

    [RelayCommand]
    private void Send()
    {
        Outcome = Result;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel()
    {
        Outcome = null;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void Refresh()
    {
        var excluded = Parts.Select((p, i) => (p, i)).Where(t => !t.p.IsIncluded).Select(t => t.i).ToHashSet();
        Result = Preview with { Excluded = excluded };
        OnPropertyChanged(nameof(Result));
        SummaryText = Strings.AiPreviewSummary(Result.Characters, Result.EstimatedTokens, Result.Redactions);
    }
}
