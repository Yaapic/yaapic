using System.Text;

namespace Yaapic.Core.Ai;

/// <summary>The exact content shown to the user, then sent to the provider (ADR 0036, "Preview of what will be sent").</summary>
/// <param name="Provider">The provider kind.</param>
/// <param name="Host">The host the request goes to.</param>
/// <param name="Model">The model id.</param>
/// <param name="System">The system prompt.</param>
/// <param name="History">The earlier turns, as they will be sent.</param>
/// <param name="UserText">The user message text.</param>
/// <param name="Parts">The context parts.</param>
/// <param name="Excluded">The indexes of the unticked parts.</param>
public sealed record AiOutboundPreview(
    AiProviderKind Provider,
    string Host,
    string Model,
    string System,
    IReadOnlyList<AiMessage> History,
    string UserText,
    IReadOnlyList<AiContextPart> Parts,
    IReadOnlySet<int> Excluded)
{
    /// <summary>Gets the number of characters sent: system prompt, history and composed message.</summary>
    public int Characters => System.Length + History.Sum(m => m.Text.Length) + ComposeUserMessage().Length;

    /// <summary>Gets a rough token estimate (four characters per token).</summary>
    public int EstimatedTokens => (Characters + 3) / 4;

    /// <summary>Gets the number of values masked in the included parts.</summary>
    public int Redactions => Parts.Where((_, i) => !Excluded.Contains(i)).Sum(p => p.Redactions);

    /// <summary>Builds the user message: the included parts in order, then the user text.</summary>
    /// <returns>The composed message.</returns>
    public string ComposeUserMessage()
    {
        var sb = new StringBuilder();
        for (var i = 0; i < Parts.Count; i++)
        {
            if (!Excluded.Contains(i))
            {
                sb.Append("### ").Append(Parts[i].Title).Append('\n').Append(Parts[i].Text).Append("\n\n");
            }
        }

        return sb.Append(UserText).ToString();
    }

    /// <summary>Returns a copy with one part ticked or unticked.</summary>
    /// <param name="index">The part index.</param>
    /// <param name="excluded">True to leave the part out.</param>
    /// <returns>The updated preview.</returns>
    public AiOutboundPreview WithExcluded(int index, bool excluded)
    {
        var set = new HashSet<int>(Excluded);
        _ = excluded ? set.Add(index) : set.Remove(index);
        return this with { Excluded = set };
    }

    /// <summary>Builds the provider request: the history, then the composed message.</summary>
    /// <param name="maxOutputTokens">The maximum answer size.</param>
    /// <returns>The request.</returns>
    public AiChatRequest ToRequest(int maxOutputTokens) =>
        new(Model, System, [.. History, new AiMessage(AiRole.User, ComposeUserMessage())], maxOutputTokens);
}
