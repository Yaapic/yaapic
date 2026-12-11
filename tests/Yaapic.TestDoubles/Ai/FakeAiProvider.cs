using Yaapic.Core.Ai;

namespace Yaapic.TestDoubles.Ai;

/// <summary>An <see cref="IAiProvider"/> that replays scripted responses.</summary>
public sealed class FakeAiProvider(AiProviderKind kind = AiProviderKind.Anthropic) : IAiProvider
{
    private readonly Queue<(IReadOnlyList<AiStreamEvent> Events, Exception? Error, TimeSpan Delay)> _responses = new();

    /// <summary>Gets the requests received, in order.</summary>
    public List<AiChatRequest> Requests { get; } = [];

    /// <summary>Gets the model ids returned by <see cref="ListModelsAsync"/>.</summary>
    public List<string> Models { get; } = [];

    /// <summary>Gets the number of streams started.</summary>
    public int CallCount { get; private set; }

    /// <inheritdoc />
    public AiProviderKind Kind { get; } = kind;

    /// <summary>Queues a successful response.</summary>
    /// <param name="events">The events to replay.</param>
    /// <param name="delay">The wait before each event; it honours the cancellation token.</param>
    /// <returns>This fake.</returns>
    public FakeAiProvider Enqueue(IEnumerable<AiStreamEvent> events, TimeSpan delay = default)
    {
        _responses.Enqueue(([.. events], null, delay));
        return this;
    }

    /// <summary>Queues a failing response.</summary>
    /// <param name="error">The exception thrown when the stream is read.</param>
    /// <returns>This fake.</returns>
    public FakeAiProvider EnqueueError(Exception error)
    {
        _responses.Enqueue(([], error, default));
        return this;
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<AiStreamEvent> StreamAsync(AiChatRequest request, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        CallCount++;
        Requests.Add(request);
        var (events, error, delay) = _responses.Count > 0 ? _responses.Dequeue() : throw new InvalidOperationException("No scripted AI response.");
        foreach (var e in events)
        {
            if (delay > TimeSpan.Zero)
                await Task.Delay(delay, ct);
            ct.ThrowIfCancellationRequested();
            yield return e;
        }

        if (error is not null)
            throw error;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([.. Models]);
}

/// <summary>An <see cref="IAiProviderFactory"/> that returns one <see cref="FakeAiProvider"/> and records what it was asked for.</summary>
/// <param name="provider">The provider returned by every call.</param>
public sealed class FakeAiProviderFactory(FakeAiProvider provider) : IAiProviderFactory
{
    /// <summary>Gets the calls received, in order.</summary>
    public List<(AiProviderKind Kind, Uri BaseUrl, string? ApiKey)> Calls { get; } = [];

    /// <inheritdoc />
    public IAiProvider Create(AiProviderKind kind, Uri baseUrl, string? apiKey)
    {
        Calls.Add((kind, baseUrl, apiKey));
        return provider;
    }
}
