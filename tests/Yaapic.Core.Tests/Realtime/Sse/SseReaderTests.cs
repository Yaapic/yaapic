using System.Text;
using Yaapic.Core.Realtime.Sse;

namespace Yaapic.Core.Tests.Realtime.Sse;

public class SseReaderTests
{
    private sealed class OneByteStream(byte[] data) : MemoryStream(data)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(1, buffer.Length)], cancellationToken);
    }

    private static async Task<List<SseEvent>> Run(byte[] bytes, SseReader? reader = null, bool oneByte = false)
    {
        reader ??= new SseReader();
        Stream s = oneByte ? new OneByteStream(bytes) : new MemoryStream(bytes);
        var list = new List<SseEvent>();
        await foreach (var e in reader.ReadAsync(s, TestContext.Current.CancellationToken))
        {
            list.Add(e);
        }

        return list;
    }

    private static Task<List<SseEvent>> Run(string text, SseReader? reader = null, bool oneByte = false) =>
        Run(Encoding.UTF8.GetBytes(text), reader, oneByte);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Multi_line_data_event_and_id(bool oneByte)
    {
        var events = await Run(": hi\nevent: add\ndata: 73857293\ndata:2\ndata\nid: 7\n\ndata: x\n\n", oneByte: oneByte);
        Assert.Equal(2, events.Count);
        Assert.Equal(new SseEvent("add", "73857293\n2\n", "7", null, false), events[0]);
        Assert.Equal(new SseEvent("message", "x", "7", null, false), events[1]);
    }

    [Theory]
    [InlineData("data: a\r\n\r\n")]
    [InlineData("data: a\r\r")]
    [InlineData("data: a\n\n")]
    public async Task Line_endings(string text)
    {
        foreach (var oneByte in new[] { false, true })
        {
            var events = await Run(text, oneByte: oneByte);
            Assert.Equal("a", Assert.Single(events).Data);
        }
    }

    [Fact]
    public async Task Bom_is_skipped()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("data: a\n\n")).ToArray();
        Assert.Equal("a", Assert.Single(await Run(bytes, oneByte: true)).Data);
    }

    [Fact]
    public async Task Retry_accepts_digits_only()
    {
        var events = await Run("retry: 1500\ndata: a\n\nretry: 15x\ndata: b\n\n");
        Assert.Equal(1500, events[0].Retry);
        Assert.Null(events[1].Retry);
    }

    [Fact]
    public async Task Id_with_nul_is_ignored_and_id_carries_over()
    {
        var events = await Run("id: 1\ndata: a\n\nid: a\0b\ndata: b\n\n");
        Assert.Equal("1", events[1].LastEventId);
    }

    [Fact]
    public async Task Blank_event_is_not_dispatched_and_unterminated_event_is_dropped()
    {
        var events = await Run("event: x\n\ndata: a\n\ndata: lost");
        Assert.Equal("a", Assert.Single(events).Data);
        Assert.Equal("message", events[0].Type);
    }

    [Fact]
    public async Task Initial_last_event_id_is_used()
    {
        var events = await Run("data: a\n\n", new SseReader { LastEventId = "42" });
        Assert.Equal("42", events[0].LastEventId);
    }

    [Fact]
    public async Task Huge_data_is_truncated()
    {
        var text = "data: " + new string('a', 100) + "\ndata: more\n\ndata: ok\n\n";
        var events = await Run(text, new SseReader(10));
        Assert.True(events[0].Truncated);
        Assert.False(events[1].Truncated);
    }

    [Fact]
    public async Task Huge_line_is_cut()
    {
        var events = await Run("data: " + new string('a', 1000) + "\n\n", new SseReader(20));
        Assert.True(Assert.Single(events).Truncated);
        Assert.True(events[0].Data.Length <= 20);
    }

    [Fact]
    public async Task Cancellation_stops_reading()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var unused in new SseReader().ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes("data: a\n\n")), cts.Token))
            {
            }
        });
    }
}
