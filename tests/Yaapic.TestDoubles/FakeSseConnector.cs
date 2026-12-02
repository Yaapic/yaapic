using System.IO.Pipelines;
using Yaapic.Core.Realtime;
using Yaapic.Core.Realtime.Sse;

namespace Yaapic.TestDoubles;

/// <summary>An <see cref="ISseConnector"/> that hands out a stream the test feeds.</summary>
public sealed class FakeSseConnector : ISseConnector
{
    private readonly Pipe _pipe = new();

    /// <summary>Gets the requests received, in order.</summary>
    public List<SseOpenRequest> Requests { get; } = [];

    /// <summary>Gets or sets the error the next open throws.</summary>
    public RealtimeConnectException? OpenError { get; set; }

    /// <summary>Gets the number of times the stream was disposed.</summary>
    public int Disposals { get; private set; }

    /// <summary>Feeds raw bytes of the event stream.</summary>
    /// <param name="text">The UTF-8 text the server sends.</param>
    public void Feed(string text) => _pipe.Writer.WriteAsync(System.Text.Encoding.UTF8.GetBytes(text)).AsTask().GetAwaiter().GetResult();

    /// <summary>Ends the stream as the server closing the connection.</summary>
    public void End() => _pipe.Writer.Complete();

    /// <summary>Breaks the stream with an exception.</summary>
    /// <param name="error">The exception.</param>
    public void Fail(Exception error) => _pipe.Writer.Complete(error);

    /// <inheritdoc />
    public Task<ISseStream> OpenAsync(SseOpenRequest request, CancellationToken ct)
    {
        Requests.Add(request);
        return OpenError is { } error
            ? Task.FromException<ISseStream>(error)
            : Task.FromResult<ISseStream>(new FakeStream(this));
    }

    private sealed class FakeStream(FakeSseConnector owner) : ISseStream
    {
        public Stream Body { get; } = owner._pipe.Reader.AsStream();

        public int StatusCode => 200;

        public ValueTask DisposeAsync()
        {
            owner.Disposals++;
            return Body.DisposeAsync();
        }
    }
}
