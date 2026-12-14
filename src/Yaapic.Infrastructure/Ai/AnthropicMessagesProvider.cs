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
    private const int MaxModelPages = 5;

    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string _apiKey;
    private readonly AiHttp _ai;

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
        _ai = new AiHttp(_http, apiKey, time, (HttpStatusCode)529);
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

        using var limits = _ai.NewLimits(ct);
        using var message = NewRequest(HttpMethod.Post, "/v1/messages");
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        message.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await _ai.Guard(() => _ai.SendAsync(message, limits), ct).ConfigureAwait(false);
        await using var stream = await _ai.Guard(() => response.Content.ReadAsStreamAsync(limits.Token), ct).ConfigureAwait(false);
        await using var events = new SseReader().ReadAsync(stream, limits.Token).GetAsyncEnumerator(limits.Token);

        var stop = AiStopReason.Other;
        while (true)
        {
            if (!await _ai.Guard(async () => await events.MoveNextAsync().ConfigureAwait(false), ct).ConfigureAwait(false))
            {
                throw _ai.Fail(AiErrorKind.InvalidResponse, "The answer ended early.");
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
                throw _ai.Fail(AiErrorKind.InvalidResponse, "The provider sent an event that could not be read.");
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
                    throw _ai.Fail(kind, dto.Error?.Message ?? "The provider reported an error.");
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
            using var limits = _ai.NewLimits(ct);
            using var message = NewRequest(HttpMethod.Get, path);
            var dto = await _ai.Guard(
                async () =>
                {
                    using var response = await _ai.SendAsync(message, limits).ConfigureAwait(false);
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
[JsonSerializable(typeof(ModelListDto))]
internal partial class AnthropicJsonContext : JsonSerializerContext;
