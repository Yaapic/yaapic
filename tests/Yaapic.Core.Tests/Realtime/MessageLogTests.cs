using Yaapic.Core.Realtime;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Realtime;

public class MessageLogTests
{
    private static MessageLog Log(int capacity = 5000, int max = 1_048_576) =>
        new(new ManualTimeProvider(DateTimeOffset.UnixEpoch), capacity, max);

    [Fact]
    public void Sequence_numbers_increase_and_system_lines_are_text()
    {
        var log = Log();
        var a = log.AddText(MessageDirection.Sent, "x", "hi");
        var b = log.AddSystem("connected");
        Assert.Equal(1, a.Sequence);
        Assert.Equal(2, b.Sequence);
        Assert.Equal("connected", b.Text);
        Assert.Null(b.Binary);
        Assert.Equal(2, log.Snapshot().Count);
    }

    [Fact]
    public void Capacity_drops_the_oldest_and_counts_them()
    {
        var log = Log(capacity: 2);
        for (var i = 0; i < 5; i++)
        {
            log.AddSystem(i.ToString());
        }

        Assert.Equal([4L, 5L], log.Snapshot().Select(m => m.Sequence));
        Assert.Equal(3, log.Dropped);
    }

    [Fact]
    public void Text_is_cut_without_splitting_a_character()
    {
        var m = Log(max: 4).AddText(MessageDirection.Received, "", "abéé"); // 6 bytes
        Assert.True(m.Truncated);
        Assert.Equal(6, m.Size);
        Assert.Equal("abé", m.Text);
    }

    [Fact]
    public void Binary_is_cut()
    {
        var m = Log(max: 3).AddBinary(MessageDirection.Received, "", new byte[] { 1, 2, 3, 4, 5 });
        Assert.True(m.Truncated);
        Assert.Equal(5, m.Size);
        Assert.Equal(new byte[] { 1, 2, 3 }, m.Binary);
        Assert.Null(m.Text);
    }

    [Fact]
    public void Clear_resets_dropped_keeps_sequence_and_raises_events()
    {
        var log = Log(capacity: 1);
        var events = new List<MessageLogChangedEventArgs>();
        log.Changed += (_, e) => events.Add(e);
        log.AddSystem("a");
        log.AddSystem("b");
        log.Clear();
        Assert.Empty(log.Snapshot());
        Assert.Equal(0, log.Dropped);
        Assert.Equal(3, events.Count);
        Assert.NotNull(events[0].Added);
        Assert.True(events[2].Cleared);
        Assert.Equal(3, log.AddSystem("c").Sequence);
    }

    [Fact]
    public void Details_are_kept()
    {
        var m = Log().AddText(MessageDirection.Received, "e", "t", [new KeyValueEntry("id", "7")]);
        Assert.Equal("7", Assert.Single(m.Details).Value);
    }

    [Fact]
    public void Concurrent_adds_keep_a_consistent_count()
    {
        var log = Log(capacity: 100_000);
        Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 8 }, _ =>
        {
            for (var i = 0; i < 500; i++)
            {
                log.AddSystem("x");
            }
        });

        var all = log.Snapshot();
        Assert.Equal(4000, all.Count);
        Assert.Equal(4000, all.Select(m => m.Sequence).Distinct().Count());
    }
}
