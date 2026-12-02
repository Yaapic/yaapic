using Yaapic.Core.Realtime;
using Yaapic.Domain.Http;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Protocols;

namespace Yaapic.ViewModels.Tests.Protocols;

public sealed class MessageLogViewModelTests
{
    private readonly FakeDialogService _dialogs = new();

    private MessageLogViewModel Create(MessageLog log) => new(log, _dialogs);

    private static MessageLog NewLog(int capacity = 5000, int max = 1_048_576) => new(TimeProvider.System, capacity, max);

    [Fact]
    public void Rows_follow_log_adds_and_clears()
    {
        var log = NewLog();
        log.AddSystem("before");
        var vm = Create(log);
        log.AddText(MessageDirection.Sent, "a", "hello");

        Assert.Equal(2, vm.Rows.Count);
        Assert.Equal(Strings.MessageCount(2, 2), vm.CountText);

        vm.ClearCommand.Execute(null);

        Assert.Empty(vm.Rows);
        Assert.Equal(Strings.MessageCount(0, 0), vm.CountText);
    }

    [Fact]
    public void Filters_by_direction()
    {
        var log = NewLog();
        var vm = Create(log);
        log.AddText(MessageDirection.Sent, "s", "1");
        log.AddText(MessageDirection.Received, "r", "2");
        log.AddSystem("3");

        vm.Filter = MessageFilter.Received;
        Assert.Equal(["r"], vm.Rows.Select(r => r.Label));
        Assert.Equal(Strings.MessageCount(1, 3), vm.CountText);

        log.AddText(MessageDirection.Sent, "s2", "4");
        log.AddText(MessageDirection.Received, "r2", "5");
        Assert.Equal(["r", "r2"], vm.Rows.Select(r => r.Label));

        vm.Filter = MessageFilter.System;
        Assert.Single(vm.Rows);
        vm.Filter = MessageFilter.Sent;
        Assert.Equal(2, vm.Rows.Count);
        vm.Filter = MessageFilter.All;
        Assert.Equal(5, vm.Rows.Count);
    }

    [Fact]
    public void Search_matches_label_or_text_ignoring_case()
    {
        var log = NewLog();
        var vm = Create(log);
        log.AddText(MessageDirection.Sent, "Topic/A", "one");
        log.AddText(MessageDirection.Received, "b", "Needle inside");
        log.AddText(MessageDirection.Received, "c", "nothing");

        vm.SearchText = "needle";
        Assert.Equal(["b"], vm.Rows.Select(r => r.Label));
        vm.SearchText = "topic";
        Assert.Equal(["Topic/A"], vm.Rows.Select(r => r.Label));
        log.AddText(MessageDirection.Sent, "d", "another TOPIC");
        Assert.Equal(["Topic/A", "d"], vm.Rows.Select(r => r.Label));
    }

    [Fact]
    public void Row_shows_a_one_line_preview_the_size_and_the_local_time()
    {
        var log = NewLog();
        var vm = Create(log);
        var message = log.AddText(MessageDirection.Sent, "a", "line1\r\nline2\nline3");
        log.AddText(MessageDirection.Sent, "long", new string('x', 500));
        log.AddBinary(MessageDirection.Received, "bin", new byte[] { 1, 2, 3 });

        Assert.Equal("line1 line2 line3", vm.Rows[0].Preview);
        Assert.Equal(200, vm.Rows[1].Preview.Length);
        Assert.Equal(Strings.MessageBinary(3), vm.Rows[2].Preview);
        Assert.Equal(message.At.ToLocalTime().ToString("HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture), vm.Rows[0].Time);
        Assert.Equal("3 B", vm.Rows[2].SizeText);
    }

    [Fact]
    public void Detail_of_a_json_message_is_indented()
    {
        var log = NewLog();
        var vm = Create(log);
        log.AddText(MessageDirection.Received, "j", "{\"a\":1}");

        vm.SelectedRow = vm.Rows[0];

        Assert.Contains("\n", vm.SelectedText);
        Assert.Contains("\"a\": 1", vm.SelectedText);
        Assert.Null(vm.SelectedHex);
        Assert.Equal("", vm.SelectedTruncatedText);
    }

    [Fact]
    public void Detail_of_a_binary_message_is_a_hex_dump()
    {
        var log = NewLog();
        var vm = Create(log);
        log.AddBinary(MessageDirection.Received, "b", new byte[] { 0x41, 0x42 });

        vm.SelectedRow = vm.Rows[0];

        Assert.Null(vm.SelectedText);
        Assert.Equal(PayloadCodec.HexDump(new byte[] { 0x41, 0x42 }), vm.SelectedHex);
    }

    [Fact]
    public void Detail_of_a_truncated_message_says_so_and_exposes_the_detail_pairs()
    {
        var log = NewLog(max: 4);
        var vm = Create(log);
        log.AddText(MessageDirection.Received, "t", "abcdefgh", [new KeyValueEntry("id", "7")]);

        vm.SelectedRow = vm.Rows[0];

        Assert.True(vm.Rows[0].IsTruncated);
        Assert.Equal(Strings.MessageTruncated("8 B"), vm.SelectedTruncatedText);
        Assert.Equal("id", Assert.Single(vm.SelectedDetails).Key);

        vm.SelectedRow = null;
        Assert.Null(vm.SelectedText);
        Assert.Empty(vm.SelectedDetails);
    }

    [Fact]
    public void Dropped_messages_leave_the_rows_and_are_counted()
    {
        var log = NewLog(capacity: 2);
        var vm = Create(log);
        Assert.Equal("", vm.DroppedText);

        log.AddText(MessageDirection.Sent, "1", "a");
        log.AddText(MessageDirection.Sent, "2", "b");
        log.AddText(MessageDirection.Sent, "3", "c");

        Assert.Equal(["2", "3"], vm.Rows.Select(r => r.Label));
        Assert.Equal(Strings.MessageDropped(1), vm.DroppedText);
        Assert.Equal(Strings.MessageCount(2, 2), vm.CountText);
    }

    [Fact]
    public async Task Copy_sends_the_text_or_the_base64_of_a_binary_payload()
    {
        var log = NewLog();
        var vm = Create(log);
        log.AddText(MessageDirection.Sent, "t", "plain");
        log.AddBinary(MessageDirection.Received, "b", new byte[] { 1, 2, 3 });

        await vm.CopySelectedCommand.ExecuteAsync(null);
        Assert.Empty(_dialogs.ClipboardTexts);

        vm.SelectedRow = vm.Rows[0];
        await vm.CopySelectedCommand.ExecuteAsync(null);
        vm.SelectedRow = vm.Rows[1];
        await vm.CopySelectedCommand.ExecuteAsync(null);

        Assert.Equal(["plain", Convert.ToBase64String(new byte[] { 1, 2, 3 })], _dialogs.ClipboardTexts);
    }

    [Fact]
    public void Adds_from_a_background_thread_are_posted_to_the_creating_context()
    {
        var previous = SynchronizationContext.Current;
        RecordingContext context = new();
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            var log = NewLog();
            var vm = Create(log);

            Thread worker = new(() => log.AddText(MessageDirection.Received, "x", "y"));
            worker.Start();
            worker.Join();

            Assert.Empty(vm.Rows);
            Assert.Single(context.Posted);
            context.Posted[0]();
            Assert.Single(vm.Rows);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private sealed class RecordingContext : SynchronizationContext
    {
        public List<Action> Posted { get; } = [];

        public override void Post(SendOrPostCallback d, object? state) => Posted.Add(() => d(state));
    }
}
