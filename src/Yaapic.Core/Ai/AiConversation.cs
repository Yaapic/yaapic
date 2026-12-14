using Yaapic.Localization;

namespace Yaapic.Core.Ai;

/// <summary>The state of a chat entry.</summary>
public enum AiEntryState
{
    /// <summary>The answer is being received.</summary>
    Streaming,

    /// <summary>The entry is complete.</summary>
    Done,

    /// <summary>The user stopped the answer.</summary>
    Stopped,

    /// <summary>The provider failed.</summary>
    Failed,
}

/// <summary>One line of a conversation; raises <see cref="Changed"/> when it is updated.</summary>
public sealed class AiChatEntry
{
    private string _text = "";
    private AiEntryState _state = AiEntryState.Done;
    private IReadOnlyList<AiAnswerSegment> _segments = [];
    private AiProviderException? _error;
    private int? _inputTokens;
    private int? _outputTokens;
    private AiStopReason? _stopReason;

    /// <summary>Raised after any property changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the author, or <see langword="null"/> for a system line.</summary>
    public AiRole? Role { get; init; }

    /// <summary>Gets or sets the text.</summary>
    public string Text { get => _text; set => Set(ref _text, value); }

    /// <summary>Gets or sets the state.</summary>
    public AiEntryState State { get => _state; set => Set(ref _state, value); }

    /// <summary>Gets or sets the parsed answer, set when the entry is done or stopped.</summary>
    public IReadOnlyList<AiAnswerSegment> Segments { get => _segments; set => Set(ref _segments, value); }

    /// <summary>Gets or sets the provider failure.</summary>
    public AiProviderException? Error { get => _error; set => Set(ref _error, value); }

    /// <summary>Gets or sets the input tokens reported by the provider.</summary>
    public int? InputTokens { get => _inputTokens; set => Set(ref _inputTokens, value); }

    /// <summary>Gets or sets the output tokens reported by the provider.</summary>
    public int? OutputTokens { get => _outputTokens; set => Set(ref _outputTokens, value); }

    /// <summary>Gets or sets why the answer ended.</summary>
    public AiStopReason? StopReason { get => _stopReason; set => Set(ref _stopReason, value); }

    private void Set<T>(ref T field, T value)
    {
        field = value;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>The entries of one assistant conversation. It is not thread-safe: use it from one thread.</summary>
public sealed class AiConversation
{
    private const int MaxHistoryMessages = 20;

    private readonly List<AiChatEntry> _entries = [];
    private bool _droppedNoticeShown;

    /// <summary>Raised when an entry is added or the conversation is cleared.</summary>
    public event EventHandler? EntriesChanged;

    /// <summary>Gets the entries, oldest first.</summary>
    public IReadOnlyList<AiChatEntry> Entries => _entries;

    /// <summary>Gets the input tokens of every call so far.</summary>
    public int TotalInputTokens => _entries.Sum(e => e.InputTokens ?? 0);

    /// <summary>Gets the output tokens of every call so far.</summary>
    public int TotalOutputTokens => _entries.Sum(e => e.OutputTokens ?? 0);

    /// <summary>Adds an entry.</summary>
    /// <param name="entry">The entry.</param>
    public void Add(AiChatEntry entry)
    {
        _entries.Add(entry);
        EntriesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Removes every entry.</summary>
    public void Clear()
    {
        _entries.Clear();
        _droppedNoticeShown = false;
        EntriesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Gets the messages to send before the next user message.</summary>
    /// <remarks>
    /// Only answered turns count (the answer is done or stopped and not empty). The last 20 messages are kept; the first time
    /// older ones are dropped, a system line says so.
    /// </remarks>
    /// <returns>The messages, oldest first.</returns>
    public IReadOnlyList<AiMessage> HistoryForNextTurn()
    {
        List<AiMessage> messages = [];
        for (var i = 0; i + 1 < _entries.Count; i++)
        {
            if (_entries[i] is { Role: AiRole.User } user
                && _entries[i + 1] is { Role: AiRole.Assistant, State: AiEntryState.Done or AiEntryState.Stopped } answer
                && answer.Text.Length > 0)
            {
                messages.Add(new AiMessage(AiRole.User, user.Text));
                messages.Add(new AiMessage(AiRole.Assistant, answer.Text));
            }
        }

        if (messages.Count <= MaxHistoryMessages)
        {
            return messages;
        }

        if (!_droppedNoticeShown)
        {
            _droppedNoticeShown = true;
            Add(new AiChatEntry { Text = Strings.AiConversationOlderDropped });
        }

        return messages[^MaxHistoryMessages..];
    }
}
