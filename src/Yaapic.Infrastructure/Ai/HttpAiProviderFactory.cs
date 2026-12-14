using Yaapic.Core.Ai;

namespace Yaapic.Infrastructure.Ai;

/// <summary>
/// The <see cref="IAiProviderFactory"/> of the application: providers over one shared handler that never follows redirects and keeps no
/// cookie (ADR 0036). Dispose it with the shell.
/// </summary>
public sealed class HttpAiProviderFactory : IAiProviderFactory, IDisposable
{
    private readonly HttpMessageHandler _handler;

    /// <summary>Initializes a new instance.</summary>
    /// <param name="handler">The shared handler, for tests; <see langword="null"/> creates the real one. The factory owns it.</param>
    public HttpAiProviderFactory(HttpMessageHandler? handler = null) =>
        _handler = handler ?? new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };

    /// <inheritdoc />
    public IAiProvider Create(AiProviderKind kind, Uri baseUrl, string? apiKey)
    {
        ArgumentNullException.ThrowIfNull(baseUrl);
        // Providers dispose their handler: give each a wrapper that leaves the shared one alone.
        var handler = new SharedHandler(_handler);
        return kind == AiProviderKind.Anthropic
            ? new AnthropicMessagesProvider(handler, baseUrl, apiKey ?? "", TimeProvider.System)
            : new OpenAiCompatibleProvider(handler, baseUrl, apiKey, TimeProvider.System);
    }

    /// <inheritdoc />
    public void Dispose() => _handler.Dispose();

    private sealed class SharedHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override void Dispose(bool disposing)
        {
            // Never dispose the shared inner handler.
        }
    }
}
