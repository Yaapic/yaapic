using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Yaapic.Core.Ai;
using Yaapic.Core.Realtime.Sse;

namespace Yaapic.Infrastructure.Ai;

/// <summary>The <see cref="IAiProvider"/> adapter for Chat Completions endpoints: OpenAI, Ollama, LM Studio (ADR 0036).</summary>
public sealed class OpenAiCompatibleProvider : IAiProvider, IDisposable
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string? _apiKey;
    private readonly AiHttp _ai;

    /// <summary>Initializes a new instance.</summary>
    /// <param name="handler">The message handler; the provider owns and disposes it.</param>
    /// <param name="baseUrl">The API base URL, already ending with <c>/v1</c> for the presets.</param>
    /// <param name="apiKey">The API key, or <see langword="null"/> when the server needs none.</param>
    /// <param name="time">The clock used for the time limits.</param>
    public OpenAiCompatibleProvider(HttpMessageHandler handler, Uri baseUrl, string? apiKey, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(baseUrl);
        ArgumentNullException.ThrowIfNull(time);
        _http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        _baseUrl = baseUrl.AbsoluteUri.TrimEnd('/');
        _apiKey = string.IsNullOrEmpty(apiKey) ? null : apiKey;
        _ai = new AiHttp(_http, _apiKey, time, HttpStatusCode.ServiceUnavailable);
    }

    /// <inheritdoc />
    public AiProviderKind Kind => AiProviderKind.OpenAiCompatible;

    /// <inheritdoc />
    public void Dispose() => _http.Dispose();

    /// <inheritdoc />
    public async IAsyncEnumerable<AiStreamEvent> StreamAsync(AiChatRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        List<ChatMessageDto> messages = [new() { Role = "system", Content = request.System }];
        messages.AddRange(request.Messages.Select(m => new ChatMessageDto { Role = m.Role == AiRole.User ? "user" : "assistant", Content = m.Text }));
        var body = JsonSerializer.Serialize(
            new ChatRequestDto
            {
                Model = request.Model,
                Messages = messages,
                MaxTokens = request.MaxOutputTokens,
                Stream = true,
                StreamOptions = new StreamOptionsDto { IncludeUsage = true },
            },
            OpenAiJsonContext.Default.ChatRequestDto);

        using var limits = _ai.NewLimits(ct);
        using var message = NewRequest(HttpMethod.Post, "/chat/completions");
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        message.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await _ai.Guard(() => _ai.SendAsync(message, limits), ct).ConfigureAwait(false);
        await using var stream = await _ai.Guard(() => response.Content.ReadAsStreamAsync(limits.Token), ct).ConfigureAwait(false);
        await using var events = new SseReader().ReadAsync(stream, limits.Token).GetAsyncEnumerator(limits.Token);

        AiStopReason? stop = null;
        while (true)
        {
            if (!await _ai.Guard(async () => await events.MoveNextAsync().ConfigureAwait(false), ct).ConfigureAwait(false))
            {
                if (stop is { } seen)
                {
                    yield return new AiCompleted(seen);
                    yield break;
                }

                throw _ai.Fail(AiErrorKind.InvalidResponse, "The answer ended early.");
            }

            limits.Touch();
            var data = events.Current.Data;
            if (data.Length == 0)
            {
                continue;
            }

            if (data.Trim() == "[DONE]")
            {
                if (stop is null)
                {
                    throw _ai.Fail(AiErrorKind.InvalidResponse, "The answer ended early.");
                }

                yield return new AiCompleted(stop.Value);
                yield break;
            }

            ChunkDto chunk;
            try
            {
                chunk = JsonSerializer.Deserialize(data, OpenAiJsonContext.Default.ChunkDto) ?? new ChunkDto();
            }
            catch (JsonException)
            {
                throw _ai.Fail(AiErrorKind.InvalidResponse, "The provider sent an event that could not be read.");
            }

            if (chunk.Error is { } error)
            {
                throw _ai.Fail(AiErrorKind.InvalidResponse, ErrorText(error) ?? "The provider reported an error.");
            }

            var choice = chunk.Choices?.FirstOrDefault();
            if (!string.IsNullOrEmpty(choice?.Delta?.Content))
            {
                yield return new AiTextDelta(choice.Delta.Content);
            }

            if (choice?.FinishReason is { } reason)
            {
                stop = reason switch
                {
                    "stop" => AiStopReason.EndTurn,
                    "length" => AiStopReason.MaxTokens,
                    "content_filter" => AiStopReason.Refused,
                    _ => AiStopReason.Other,
                };
            }

            if (chunk.Usage is { } usage)
            {
                yield return new AiUsage(usage.PromptTokens, usage.CompletionTokens);
            }
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct)
    {
        using var limits = _ai.NewLimits(ct);
        using var message = NewRequest(HttpMethod.Get, "/models");
        var dto = await _ai.Guard(
            async () =>
            {
                using var response = await _ai.SendAsync(message, limits).ConfigureAwait(false);
                await using var stream = await response.Content.ReadAsStreamAsync(limits.Token).ConfigureAwait(false);
                return await JsonSerializer.DeserializeAsync(stream, OpenAiJsonContext.Default.OpenAiModelListDto, limits.Token).ConfigureAwait(false);
            },
            ct).ConfigureAwait(false);
        var ids = (dto?.Data ?? []).Select(m => m.Id).OfType<string>().ToList();
        ids.Sort(StringComparer.Ordinal);
        return ids;
    }

    private static string? ErrorText(JsonElement error) => error.ValueKind switch
    {
        JsonValueKind.String => error.GetString(),
        JsonValueKind.Object when error.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String => m.GetString(),
        _ => null,
    };

    private HttpRequestMessage NewRequest(HttpMethod method, string path)
    {
        var message = new HttpRequestMessage(method, _baseUrl + path);
        if (_apiKey is not null)
        {
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        }

        return message;
    }
}

internal sealed class ChatMessageDto
{
    public string Role { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;
}

internal sealed class StreamOptionsDto
{
    public bool IncludeUsage { get; set; }
}

internal sealed class ChatRequestDto
{
    public string Model { get; set; } = string.Empty;

    public List<ChatMessageDto> Messages { get; set; } = [];

    public int MaxTokens { get; set; }

    public bool Stream { get; set; }

    public StreamOptionsDto? StreamOptions { get; set; }
}

internal sealed class ChunkDeltaDto
{
    public string? Content { get; set; }
}

internal sealed class ChunkChoiceDto
{
    public ChunkDeltaDto? Delta { get; set; }

    public string? FinishReason { get; set; }
}

internal sealed class ChunkUsageDto
{
    public int? PromptTokens { get; set; }

    public int? CompletionTokens { get; set; }
}

internal sealed class ChunkDto
{
    public List<ChunkChoiceDto>? Choices { get; set; }

    public ChunkUsageDto? Usage { get; set; }

    public JsonElement? Error { get; set; }
}

internal sealed class OpenAiModelDto
{
    public string? Id { get; set; }
}

internal sealed class OpenAiModelListDto
{
    public List<OpenAiModelDto>? Data { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ChatRequestDto))]
[JsonSerializable(typeof(ChunkDto))]
[JsonSerializable(typeof(OpenAiModelListDto))]
internal partial class OpenAiJsonContext : JsonSerializerContext;
