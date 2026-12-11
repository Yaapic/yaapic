namespace Yaapic.Core.Ai;

/// <summary>The kind of a context part the assistant may send (ADR 0036).</summary>
public enum AiContextKind
{
    /// <summary>The saved definition of the active request.</summary>
    Request,

    /// <summary>The last response.</summary>
    Response,

    /// <summary>The last send failure.</summary>
    Failure,

    /// <summary>The test results of the last send.</summary>
    Tests,

    /// <summary>A script.</summary>
    Script,

    /// <summary>A folder and its children.</summary>
    Folder,

    /// <summary>Variable names, never values.</summary>
    Variables,

    /// <summary>Text typed or pasted by the user.</summary>
    UserText,
}

/// <summary>One redacted piece of context, shown in the preview and sent to the provider.</summary>
/// <param name="Kind">The kind of part.</param>
/// <param name="Title">The localised title.</param>
/// <param name="Text">The redacted text.</param>
/// <param name="Redactions">The number of values masked in <paramref name="Text"/>.</param>
public sealed record AiContextPart(AiContextKind Kind, string Title, string Text, int Redactions);
