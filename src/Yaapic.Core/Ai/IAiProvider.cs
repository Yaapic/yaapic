namespace Yaapic.Core.Ai;

/// <summary>A connection to one AI provider.</summary>
public interface IAiProvider
{
    /// <summary>Gets the provider kind.</summary>
    AiProviderKind Kind { get; }

    /// <summary>Streams the answer to a request.</summary>
    /// <remarks>
    /// Exactly one <see cref="AiCompleted"/> ends a successful stream. <see cref="AiUsage"/> may come at any time and more than once;
    /// the last value wins.
    /// </remarks>
    /// <param name="request">The request.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The stream events.</returns>
    /// <exception cref="AiProviderException">The provider failed.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    IAsyncEnumerable<AiStreamEvent> StreamAsync(AiChatRequest request, CancellationToken ct);

    /// <summary>Lists the model ids the provider offers.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The model ids.</returns>
    /// <exception cref="AiProviderException">The provider failed.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct);
}

/// <summary>Creates providers from settings.</summary>
public interface IAiProviderFactory
{
    /// <summary>Creates a provider.</summary>
    /// <param name="kind">The provider kind.</param>
    /// <param name="baseUrl">The base URL.</param>
    /// <param name="apiKey">The API key, or <see langword="null"/> for none.</param>
    /// <returns>The provider.</returns>
    IAiProvider Create(AiProviderKind kind, Uri baseUrl, string? apiKey);
}
