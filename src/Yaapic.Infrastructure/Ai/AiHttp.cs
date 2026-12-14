using System.Net;
using System.Text.Json;
using Yaapic.Core.Ai;

namespace Yaapic.Infrastructure.Ai;

/// <summary>HTTP plumbing shared by the AI provider adapters: time limits, error mapping and key scrubbing.</summary>
internal sealed class AiHttp(HttpClient http, string? apiKey, TimeProvider time, HttpStatusCode overloadedStatus)
{
    private const int MaxErrorBytes = 64 * 1024;

    private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan MaxRetryAfter = TimeSpan.FromMinutes(10);

    /// <summary>Creates the limits (user token, idle and total) of one call.</summary>
    /// <param name="ct">The user token.</param>
    /// <returns>The limits, to dispose.</returns>
    public Limits NewLimits(CancellationToken ct) => new(time, ct);

    /// <summary>Sends a request and returns the response when it succeeds, otherwise throws the mapped error.</summary>
    /// <param name="message">The request.</param>
    /// <param name="limits">The limits of the call.</param>
    /// <returns>The successful response (headers read).</returns>
    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message, Limits limits)
    {
        var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, limits.Token).ConfigureAwait(false);
        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            throw await ReadErrorAsync(response, limits.Token).ConfigureAwait(false);
        }
    }

    /// <summary>Runs work and maps timeouts, network and parsing failures to <see cref="AiProviderException"/>.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="work">The work.</param>
    /// <param name="ct">The user token, to tell a cancel from a timeout.</param>
    /// <returns>The result of the work.</returns>
    public async Task<T> Guard<T>(Func<Task<T>> work, CancellationToken ct)
    {
        try
        {
            return await work().ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw Fail(AiErrorKind.Timeout, "The provider did not answer in time.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw Fail(AiErrorKind.Network, ex.Message);
        }
        catch (JsonException)
        {
            throw Fail(AiErrorKind.InvalidResponse, "The provider sent an answer that could not be read.");
        }
    }

    /// <summary>Builds an error whose message never contains the API key.</summary>
    /// <param name="kind">The error kind.</param>
    /// <param name="message">The message.</param>
    /// <returns>The exception.</returns>
    public AiProviderException Fail(AiErrorKind kind, string message) => new(kind, Scrub(message));

    private string Scrub(string message) => string.IsNullOrEmpty(apiKey) ? message : message.Replace(apiKey, "***", StringComparison.Ordinal);

    private async Task<AiProviderException> ReadErrorAsync(HttpResponseMessage response, CancellationToken token)
    {
        var status = (int)response.StatusCode;
        var text = response.ReasonPhrase ?? "The provider rejected the request.";
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            var buffer = new byte[MaxErrorBytes];
            var total = 0;
            int read;
            while (total < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(total), token).ConfigureAwait(false)) > 0)
            {
                total += read;
            }

            var message = ErrorMessage(buffer.AsSpan(0, total));
            if (!string.IsNullOrWhiteSpace(message))
            {
                text = message;
            }
        }
        catch (JsonException)
        {
            // Keep the reason phrase.
        }

        var kind = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => AiErrorKind.Unauthorized,
            HttpStatusCode.Forbidden => AiErrorKind.Forbidden,
            HttpStatusCode.NotFound => AiErrorKind.ModelNotFound,
            HttpStatusCode.RequestEntityTooLarge => AiErrorKind.RequestTooLarge,
            HttpStatusCode.TooManyRequests => AiErrorKind.RateLimited,
            var s when s == overloadedStatus => AiErrorKind.Overloaded,
            >= HttpStatusCode.InternalServerError => AiErrorKind.ServerError,
            _ => AiErrorKind.BadRequest,
        };
        return new AiProviderException(kind, Scrub(text), status, RetryAfter(response));
    }

    /// <summary>Reads <c>error.message</c>, or <c>error</c> when it is a string (Ollama).</summary>
    private static string? ErrorMessage(ReadOnlySpan<byte> json)
    {
        var reader = new Utf8JsonReader(json);
        using var doc = JsonDocument.ParseValue(ref reader);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("error", out var error))
        {
            return null;
        }

        return error.ValueKind switch
        {
            JsonValueKind.String => error.GetString(),
            JsonValueKind.Object when error.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String => m.GetString(),
            _ => null,
        };
    }

    private TimeSpan? RetryAfter(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        var wait = header?.Delta ?? (header?.Date is { } date ? date - time.GetUtcNow() : null);
        return wait is { } w ? TimeSpan.FromTicks(Math.Clamp(w.Ticks, 0, MaxRetryAfter.Ticks)) : null;
    }

    /// <summary>The user token plus the 60 s idle and 10 min total limits.</summary>
    internal sealed class Limits : IDisposable
    {
        private readonly CancellationTokenSource _total;
        private readonly CancellationTokenSource _idle;
        private readonly CancellationTokenSource _linked;

        public Limits(TimeProvider time, CancellationToken ct)
        {
            _total = new CancellationTokenSource(TotalTimeout, time);
            _idle = new CancellationTokenSource(IdleTimeout, time);
            _linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _total.Token, _idle.Token);
        }

        public CancellationToken Token => _linked.Token;

        public void Touch() => _idle.CancelAfter(IdleTimeout);

        public void Dispose()
        {
            _linked.Dispose();
            _idle.Dispose();
            _total.Dispose();
        }
    }
}
