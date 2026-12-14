namespace Yaapic.Core.Ai;

/// <summary>Why an answer ended.</summary>
public enum AiStopReason
{
    /// <summary>The model finished its turn.</summary>
    EndTurn,

    /// <summary>The output token limit was reached.</summary>
    MaxTokens,

    /// <summary>The model or provider refused to answer.</summary>
    Refused,

    /// <summary>Any other reason.</summary>
    Other,
}

/// <summary>An event of a streamed answer.</summary>
public abstract record AiStreamEvent;

/// <summary>A piece of answer text.</summary>
/// <param name="Text">The text.</param>
public sealed record AiTextDelta(string Text) : AiStreamEvent;

/// <summary>Token usage; the last value received wins.</summary>
/// <param name="InputTokens">The input tokens, when known.</param>
/// <param name="OutputTokens">The output tokens, when known.</param>
public sealed record AiUsage(int? InputTokens, int? OutputTokens) : AiStreamEvent;

/// <summary>The end of a successful stream.</summary>
/// <param name="Reason">Why the answer ended.</param>
public sealed record AiCompleted(AiStopReason Reason) : AiStreamEvent;
