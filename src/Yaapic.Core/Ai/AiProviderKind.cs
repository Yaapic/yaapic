namespace Yaapic.Core.Ai;

/// <summary>The kinds of AI provider the assistant can talk to.</summary>
public enum AiProviderKind
{
    /// <summary>The Anthropic Messages API.</summary>
    Anthropic,

    /// <summary>An OpenAI-compatible Chat Completions API.</summary>
    OpenAiCompatible,

    /// <summary>A local agent command line (<c>claude -p</c>, ...), used by <c>yaapic-cli ai</c> only (ADR 0038).</summary>
    CliAgent,
}

/// <summary>Stable text ids of <see cref="AiProviderKind"/> values, used in files and vault references.</summary>
public static class AiProviderIds
{
    /// <summary>Gets the id of a provider kind.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns><c>anthropic</c> or <c>openai-compatible</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not defined.</exception>
    public static string Id(AiProviderKind kind) => kind switch
    {
        AiProviderKind.Anthropic => "anthropic",
        AiProviderKind.OpenAiCompatible => "openai-compatible",
        AiProviderKind.CliAgent => "cli-agent",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>Parses a provider id.</summary>
    /// <param name="id">The id.</param>
    /// <param name="kind">The kind when the id is known.</param>
    /// <returns><see langword="true"/> when the id is known; <c>cli-agent</c> is never accepted, a workspace cannot select it.</returns>
    public static bool TryParse(string? id, out AiProviderKind kind)
    {
        switch (id)
        {
            case "anthropic":
                kind = AiProviderKind.Anthropic;
                return true;
            case "openai-compatible":
                kind = AiProviderKind.OpenAiCompatible;
                return true;
            default:
                kind = default;
                return false;
        }
    }
}
