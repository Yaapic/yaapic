using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Yaapic.Core.Ai;
using Yaapic.Core.Realtime.Sse;

namespace Yaapic.Infrastructure.Ai;

/// <summary>The <see cref="IAiProvider"/> adapter for the Anthropic Messages API (ADR 0036).</summary>
public sealed class AnthropicMessagesProvider : IAiProvider, IDisposable
{
    private const string ApiVersion = "2026-10-21";
    private const int MaxErrorBytes = 64 * 1024;
    private const int MaxModelPages = 5;

    private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan MaxRetryAfter = TimeSpan.FromMinutes(10);

    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string _apiKey;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance.</summary>
    /// <param name="handler">The message handler; the provider owns and disposes it.</param>
    /// <param name="baseUrl">The API base URL, without <c>/v1</c>.</param>
    /// <param name="apiKey">The API key.</param>
    /// <param name="time">The clock used for the time limits.</param>
    public AnthropicMessagesProvider(HttpMessageHandler handler, Uri baseUrl, string apiKey, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(baseUrl);
        ArgumentNullException.ThrowIfNull(apiKey);
        ArgumentNullException.ThrowIfNull(time);
        _http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        _baseUrl = baseUrl.AbsoluteUri.TrimEnd('/');
        _apiKey = apiKey;
        _time = time;
    }

    /// <inheritdoc />
    public AiProviderKind Kind => AiProviderKind.Anthropic;

    /// <inheritdoc />
    public void Dispose() => _http.Dispose();

    /// <inheritdoc />
    public async IAsyncEnumerable<AiStreamEvent> StreamAsync(AiChatRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var body = JsonSerializer.Serialize(
            new MessagesRequestDto
            {
                Model = request.Model,
                MaxTokens = request.MaxOutputTokens,
                System = request.System,
                Messages = [.. request.Messages.Select(m => new MessageDto { Role = m.Role == AiRole.User ? "user" : "assistant", Content = m.Text })],
                Stream = true,
            },
            AnthropicJsonContext.Default.MessagesRequestDto);

        using var limits = new Limits(_time, ct);
        using var message = NewRequest(HttpMethod.Post, "/v1/messages");
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        message.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await Guard(() => SendAsync(message, limits), ct).ConfigureAwait(false);
        await using var stream = await Guard(() => response.Content.ReadAsStreamAsync(limits.Token), ct).ConfigureAwait(false);
        await using var events = new SseReader().ReadAsync(stream, limits.Token).GetAsyncEnumerator(limits.Token);

        var stop = AiStopReason.Other;
        while (true)
        {
            if (!await Guard(async () => await events.MoveNextAsync().ConfigureAwait(false), ct).ConfigureAwait(false))
            {
                throw Fail(AiErrorKind.InvalidResponse, "The answer ended early.");
            }

            limits.Touch();
            var data = events.Current.Data;
            if (data.Length == 0)
            {
                continue;
            }

            StreamEventDto dto;
            try
            {
                dto = JsonSerializer.Deserialize(data, AnthropicJsonContext.Default.StreamEventDto) ?? new StreamEventDto();
            }
            catch (JsonException)
            {
                throw Fail(AiErrorKind.InvalidResponse, "The provider sent an event that could not be read.");
            }

            switch (dto.Type)
            {
                case "message_start":
                    yield return new AiUsage(dto.Message?.Usage?.InputTokens, dto.Message?.Usage?.OutputTokens);
                    break;
                case "content_block_delta" when dto.Delta is { Type: "text_delta", Text: { } text }:
                    yield return new AiTextDelta(text);
                    break;
                case "message_delta":
                    stop = dto.Delta?.StopReason switch
                    {
                        "end_turn" or "stop_sequence" => AiStopReason.EndTurn,
                        "max_tokens" => AiStopReason.MaxTokens,
                        "refusal" => AiStopReason.Refused,
                        _ => AiStopReason.Other,
                    };
                    yield return new AiUsage(null, dto.Usage?.OutputTokens);
                    break;
                case "message_stop":
                    yield return new AiCompleted(stop);
                    yield break;
                case "error":
                    var kind = dto.Error?.Type switch
                    {
                        "overloaded_error" => AiErrorKind.Overloaded,
                        "rate_limit_error" => AiErrorKind.RateLimited,
                        "api_error" => AiErrorKind.ServerError,
                        _ => AiErrorKind.InvalidResponse,
                    };
                    throw Fail(kind, dto.Error?.Message ?? "The provider reported an error.");
            }
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct)
    {
        var ids = new List<string>();
        string? after = null;
        for (var page = 0; page < MaxModelPages; page++)
        {
            var path = "/v1/models?limit=100" + (after is null ? string.Empty : "&after_id=" + Uri.EscapeDataString(after));
            using var limits = new Limits(_time, ct);
            using var message = NewRequest(HttpMethod.Get, path);
            var dto = await Guard(
                async () =>
                {
                    using var response = await SendAsync(message, limits).ConfigureAwait(false);
                    await using var stream = await response.Content.ReadAsStreamAsync(limits.Token).ConfigureAwait(false);
                    return await JsonSerializer.DeserializeAsync(stream, AnthropicJsonContext.Default.ModelListDto, limits.Token).ConfigureAwait(false);
                },
                ct).ConfigureAwait(false);
            ids.AddRange((dto?.Data ?? []).Select(m => m.Id).OfType<string>());
            after = dto?.LastId;
            if (dto?.HasMore != true || after is null)
            {
                break;
            }
        }

        return ids;
    }

    private HttpRequestMessage NewRequest(HttpMethod method, string path)
    {
        var message = new HttpRequestMessage(method, _baseUrl + path);
        message.Headers.TryAddWithoutValidation("x-api-key", _apiKey);
        message.Headers.TryAddWithoutValidation("anthropic-version", ApiVersion);
        return message;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message, Limits limits)
    {
        var response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, limits.Token).ConfigureAwait(false);
        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            throw await ReadErrorAsync(response, limits.Token).ConfigureAwait(false);
        }
    }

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

            var message = JsonSerializer.Deserialize(buffer.AsSpan(0, total), AnthropicJsonContext.Default.ErrorBodyDto)?.Error?.Message;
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
            (HttpStatusCode)529 => AiErrorKind.Overloaded,
            >= HttpStatusCode.InternalServerError => AiErrorKind.ServerError,
            _ => AiErrorKind.BadRequest,
        };
        return new AiProviderException(kind, Scrub(text), status, RetryAfter(response));
    }

    private TimeSpan? RetryAfter(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        var wait = header?.Delta ?? (header?.Date is { } date ? date - _time.GetUtcNow() : null);
        return wait is { } w ? TimeSpan.FromTicks(Math.Clamp(w.Ticks, 0, MaxRetryAfter.Ticks)) : null;
    }

    private async Task<T> Guard<T>(Func<Task<T>> work, CancellationToken ct)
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

    private AiProviderException Fail(AiErrorKind kind, string message) => new(kind, Scrub(message));

    private string Scrub(string message) => _apiKey.Length == 0 ? message : message.Replace(_apiKey, "***", StringComparison.Ordinal);

    /// <summary>The user token plus the 60 s idle and 10 min total limits.</summary>
    private sealed class Limits : IDisposable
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

internal sealed class MessageDto
{
    public string Role { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;
}

internal sealed class MessagesRequestDto
{
    public string Model { get; set; } = string.Empty;

    public int MaxTokens { get; set; }

    public string System { get; set; } = string.Empty;

    public List<MessageDto> Messages { get; set; } = [];

    public bool Stream { get; set; }
}

internal sealed class UsageDto
{
    public int? InputTokens { get; set; }

    public int? OutputTokens { get; set; }
}

internal sealed class StreamMessageDto
{
    public UsageDto? Usage { get; set; }
}

internal sealed class StreamDeltaDto
{
    public string? Type { get; set; }

    public string? Text { get; set; }

    public string? StopReason { get; set; }
}

internal sealed class ErrorDto
{
    public string? Type { get; set; }

    public string? Message { get; set; }
}

internal sealed class StreamEventDto
{
    public string? Type { get; set; }

    public StreamMessageDto? Message { get; set; }

    public StreamDeltaDto? Delta { get; set; }

    public UsageDto? Usage { get; set; }

    public ErrorDto? Error { get; set; }
}

internal sealed class ErrorBodyDto
{
    public ErrorDto? Error { get; set; }
}

internal sealed class ModelDto
{
    public string? Id { get; set; }
}

internal sealed class ModelListDto
{
    public List<ModelDto>? Data { get; set; }

    public bool HasMore { get; set; }

    public string? LastId { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(MessagesRequestDto))]
[JsonSerializable(typeof(StreamEventDto))]
[JsonSerializable(typeof(ErrorBodyDto))]
[JsonSerializable(typeof(ModelListDto))]
internal partial class AnthropicJsonContext : JsonSerializerContext;
