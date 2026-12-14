using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Ai;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Ai;

/// <summary>The kinds of <see cref="AssistantEntryViewModel"/>.</summary>
public enum AssistantEntryKind
{
    /// <summary>A message of the user.</summary>
    User,

    /// <summary>An answer of the assistant.</summary>
    Assistant,

    /// <summary>A line of the application.</summary>
    System,
}

/// <summary>One line of the assistant conversation. The wrapped entry may change on any thread; the view model updates on the UI context.</summary>
public sealed class AssistantEntryViewModel : ObservableObject, IDisposable
{
    private readonly AiChatEntry _entry;
    private readonly TimeProvider _time;
    private readonly Action<Action> _post;
    private readonly Func<int> _maxOutputTokens;
    private readonly Func<AiProposal, Task> _review;
    private readonly Func<string, Task> _copy;
    private readonly RelayCommand _retry;
    private IReadOnlyList<AssistantSegmentViewModel> _segments = [];
    private ITimer? _timer;
    private DateTimeOffset? _deadline;
    private bool _disposed;

    /// <summary>Initializes a new instance.</summary>
    /// <param name="entry">The entry to wrap.</param>
    /// <param name="time">The clock ticking the retry countdown.</param>
    /// <param name="post">Runs an action on the UI context.</param>
    /// <param name="maxOutputTokens">Gives the output limit, for the "output limit reached" line.</param>
    /// <param name="review">Opens the review of a proposal.</param>
    /// <param name="copy">Copies text to the clipboard.</param>
    /// <param name="retry">Sends the same preview again.</param>
    public AssistantEntryViewModel(
        AiChatEntry entry, TimeProvider time, Action<Action> post, Func<int> maxOutputTokens,
        Func<AiProposal, Task> review, Func<string, Task> copy, Func<Task> retry)
    {
        (_entry, _time, _post, _maxOutputTokens, _review, _copy) = (entry, time, post, maxOutputTokens, review, copy);
        _retry = new RelayCommand(() => _ = retry(), () => IsRetryVisible && RemainingSeconds == 0);
        _entry.Changed += OnChanged;
        Refresh();
    }

    /// <summary>Gets the kind of line.</summary>
    public AssistantEntryKind Kind => _entry.Role switch
    {
        AiRole.User => AssistantEntryKind.User,
        AiRole.Assistant => AssistantEntryKind.Assistant,
        _ => AssistantEntryKind.System,
    };

    /// <summary>Gets the raw text.</summary>
    public string Text => _entry.Text;

    /// <summary>Gets a value indicating whether the answer is still arriving.</summary>
    public bool IsStreaming => _entry.State == AiEntryState.Streaming;

    /// <summary>Gets "Stopped", the error message, or the refusal and output limit notes; empty otherwise.</summary>
    public string StateText => _entry.State switch
    {
        AiEntryState.Stopped => Strings.AiPanelStopped,
        AiEntryState.Failed => _entry.Error?.Message ?? "",
        _ when _entry.StopReason == AiStopReason.Refused => Strings.AiPanelRefused,
        _ when _entry.StopReason == AiStopReason.MaxTokens => Strings.AiPanelOutputLimit(_maxOutputTokens()),
        _ => "",
    };

    /// <summary>Gets the parts of the message.</summary>
    public IReadOnlyList<AssistantSegmentViewModel> Segments => _segments;

    /// <summary>Gets a value indicating whether the retry button shows (a retryable failure).</summary>
    public bool IsRetryVisible => _entry is { State: AiEntryState.Failed, Error.IsRetryable: true };

    /// <summary>Gets the retry button text, with the seconds left while the provider asked to wait.</summary>
    public string RetryText => RemainingSeconds > 0 ? Strings.AiPanelRetryIn(RemainingSeconds) : Strings.AiPanelRetry;

    /// <summary>Gets the command sending the same preview again; disabled until the wait is over.</summary>
    public IRelayCommand RetryCommand => _retry;

    private int RemainingSeconds =>
        _deadline is { } d ? Math.Max(0, (int)Math.Ceiling((d - _time.GetUtcNow()).TotalSeconds)) : 0;

    /// <summary>Stops the countdown and detaches from the entry.</summary>
    public void Dispose()
    {
        _disposed = true;
        _entry.Changed -= OnChanged;
        _timer?.Dispose();
    }

    private void OnChanged(object? sender, EventArgs e) => _post(Refresh);

    private void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        _segments = _entry.State == AiEntryState.Streaming || _entry.Segments.Count == 0
            ? (_entry.Text.Length == 0 ? [] : [new AssistantSegmentViewModel(new AiTextSegment(_entry.Text), _review, _copy)])
            : [.. _entry.Segments.Select(s => new AssistantSegmentViewModel(s, _review, _copy))];
        if (IsRetryVisible && _deadline is null)
        {
            _deadline = _time.GetUtcNow() + (_entry.Error?.RetryAfter ?? TimeSpan.Zero);
            if (RemainingSeconds > 0)
            {
                _timer = _time.CreateTimer(_ => _post(Tick), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
            }
        }

        OnPropertyChanged(string.Empty);
        _retry.NotifyCanExecuteChanged();
    }

    private void Tick()
    {
        if (_disposed)
        {
            return;
        }

        OnPropertyChanged(nameof(RetryText));
        _retry.NotifyCanExecuteChanged();
        if (RemainingSeconds == 0)
        {
            _timer?.Dispose();
        }
    }
}
