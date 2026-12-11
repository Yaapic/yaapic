using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Ai;

/// <summary>A piece of an assistant answer (ADR 0035, "Proposals and review").</summary>
public abstract record AiAnswerSegment;

/// <summary>Plain text of the answer.</summary>
/// <param name="Text">The text.</param>
public sealed record AiTextSegment(string Text) : AiAnswerSegment;

/// <summary>A fenced block that is not a proposal.</summary>
/// <param name="Language">The first word of the info string, as written.</param>
/// <param name="Code">The content of the block.</param>
public sealed record AiCodeSegment(string Language, string Code) : AiAnswerSegment
{
    /// <summary>Gets a note explaining why the block is not a proposal, or <see langword="null"/>.</summary>
    public string? Note { get; init; }
}

/// <summary>A proposal the user can review and apply.</summary>
/// <param name="Proposal">The proposal.</param>
public sealed record AiProposalSegment(AiProposal Proposal) : AiAnswerSegment;

/// <summary>A proposal block that could not be read.</summary>
/// <param name="Raw">The content of the block.</param>
/// <param name="Error">The localised error.</param>
public sealed record AiInvalidProposalSegment(string Raw, string Error) : AiAnswerSegment;

/// <summary>Something the assistant proposes.</summary>
public abstract record AiProposal;

/// <summary>A new request.</summary>
/// <param name="Request">The request, with a new identifier.</param>
/// <param name="Notes">Warnings about the request, such as script conversion findings.</param>
public sealed record RequestProposal(HttpRequestDefinition Request, IReadOnlyList<string> Notes) : AiProposal;

/// <summary>A script for the active request.</summary>
/// <param name="Language">The script language.</param>
/// <param name="Phase">The phase the script is proposed for.</param>
/// <param name="Code">The script source.</param>
/// <param name="Warnings">Conversion findings.</param>
public sealed record ScriptProposal(ScriptLanguage Language, ScriptPhase Phase, string Code, IReadOnlyList<string> Warnings) : AiProposal;

/// <summary>Documentation text.</summary>
/// <param name="Markdown">The Markdown.</param>
public sealed record DocumentationProposal(string Markdown) : AiProposal;
