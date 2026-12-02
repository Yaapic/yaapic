using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Realtime;
using Yaapic.Core.Responses;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;

namespace Yaapic.ViewModels.Protocols;

/// <summary>The message log shown by every protocol session: filterable, searchable, with the detail of the selected message. UI-thread only.</summary>
public sealed partial class MessageLogViewModel : ObservableObject
{
    private readonly MessageLog _log;
    private readonly IDialogService _dialogs;
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;
    private readonly List<SessionMessage> _all = [];
    private int _seenDropped;

    [ObservableProperty]
    private MessageFilter _filter = MessageFilter.All;

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private MessageRowViewModel? _selectedRow;

    [ObservableProperty]
    private string? _selectedText;

    [ObservableProperty]
    private string? _selectedHex;

    [ObservableProperty]
    private IReadOnlyList<KeyValueEntry> _selectedDetails = [];

    [ObservableProperty]
    private string _selectedTruncatedText = "";

    [ObservableProperty]
    private bool _followNewest = true;

    [ObservableProperty]
    private string _countText = "";

    [ObservableProperty]
    private string _droppedText = "";

    /// <summary>Initializes a new instance of the <see cref="MessageLogViewModel"/> class.</summary>
    /// <param name="log">The log to mirror.</param>
    /// <param name="dialogs">The dialog service giving clipboard access.</param>
    public MessageLogViewModel(MessageLog log, IDialogService dialogs)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(dialogs);
        _log = log;
        _dialogs = dialogs;
        _all.AddRange(log.Snapshot());
        _seenDropped = log.Dropped;
        Rebuild();
        log.Changed += OnLogChanged;
    }

    /// <summary>Gets the rows matching the filter and the search, oldest first.</summary>
    public ObservableCollection<MessageRowViewModel> Rows { get; } = [];

    private readonly object _applyGate = new();

    partial void OnFilterChanged(MessageFilter value) => Rebuild();

    partial void OnSearchTextChanged(string value) => Rebuild();

    partial void OnSelectedRowChanged(MessageRowViewModel? value)
    {
        var m = value?.Message;
        SelectedText = m?.Text is { } text ? PayloadCodec.Pretty(text) : null;
        SelectedHex = m?.Binary is { } bytes ? PayloadCodec.HexDump(bytes) : null;
        SelectedDetails = m?.Details ?? [];
        SelectedTruncatedText = m is { Truncated: true } ? Strings.MessageTruncated(ResponseText.FormatSize(m.Size)) : "";
    }

    [RelayCommand]
    private void Clear() => _log.Clear();

    [RelayCommand]
    private async Task CopySelectedAsync()
    {
        var m = SelectedRow?.Message;
        var text = m?.Text ?? (m?.Binary is { } bytes ? Convert.ToBase64String(bytes) : null);
        if (text is not null)
        {
            await _dialogs.SetClipboardTextAsync(text);
        }
    }

    private void OnLogChanged(object? sender, MessageLogChangedEventArgs e)
    {
        if (_context is null)
        {
            // No UI context (headless, tests): sessions raise from several threads, so serialise the updates.
            lock (_applyGate)
            {
                Apply(e);
            }
        }
        else
        {
            _context.Post(_ => Apply(e), null);
        }
    }

    private void Apply(MessageLogChangedEventArgs e)
    {
        if (e.Cleared)
        {
            _all.Clear();
            _seenDropped = 0;
            Rebuild();
            return;
        }

        if (e.Added is not { } added)
        {
            return;
        }

        _all.Add(added);
        var dropped = _log.Dropped;
        for (; _seenDropped < dropped && _all.Count > 0; _seenDropped++)
        {
            var oldest = _all[0];
            _all.RemoveAt(0);
            if (Rows.Count > 0 && ReferenceEquals(Rows[0].Message, oldest))
            {
                Rows.RemoveAt(0);
            }
        }

        if (Matches(added))
        {
            Rows.Add(new MessageRowViewModel(added));
        }

        UpdateTexts();
    }

    private bool Matches(SessionMessage m)
    {
        var directionOk = Filter switch
        {
            MessageFilter.Sent => m.Direction == MessageDirection.Sent,
            MessageFilter.Received => m.Direction == MessageDirection.Received,
            MessageFilter.System => m.Direction == MessageDirection.System,
            _ => true,
        };
        return directionOk && (SearchText.Length == 0
            || m.Label.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || (m.Text?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false));
    }

    private void Rebuild()
    {
        var selected = SelectedRow?.Message;
        Rows.Clear();
        foreach (var m in _all.Where(Matches))
        {
            Rows.Add(new MessageRowViewModel(m));
        }

        SelectedRow = selected is null ? null : Rows.FirstOrDefault(r => ReferenceEquals(r.Message, selected));
        UpdateTexts();
    }

    private void UpdateTexts()
    {
        CountText = Strings.MessageCount(Rows.Count, _all.Count);
        DroppedText = _log.Dropped > 0 ? Strings.MessageDropped(_log.Dropped) : "";
    }
}
