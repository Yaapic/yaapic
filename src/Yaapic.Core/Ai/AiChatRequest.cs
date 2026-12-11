namespace Yaapic.Core.Ai;

/// <summary>The author of a chat message.</summary>
public enum AiRole
{
    /// <summary>The user.</summary>
    User,

    /// <summary>The model.</summary>
    Assistant,
}

/// <summary>One message of a conversation.</summary>
/// <param name="Role">The author.</param>
/// <param name="Text">The message text.</param>
public sealed record AiMessage(AiRole Role, string Text);

/// <summary>A request to stream a model answer.</summary>
/// <param name="Model">The model id.</param>
/// <param name="System">The system prompt.</param>
/// <param name="Messages">The conversation so far, oldest first.</param>
/// <param name="MaxOutputTokens">The maximum number of tokens of the answer.</param>
public sealed record AiChatRequest(string Model, string System, IReadOnlyList<AiMessage> Messages, int MaxOutputTokens);
