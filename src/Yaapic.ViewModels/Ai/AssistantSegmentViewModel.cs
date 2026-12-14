using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Ai;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Ai;

/// <summary>The kinds of <see cref="AssistantSegmentViewModel"/>.</summary>
public enum AssistantSegmentKind
{
    /// <summary>Plain text.</summary>
    Text,

    /// <summary>A code block that is not a proposal.</summary>
    Code,

    /// <summary>A proposal card.</summary>
    Proposal,

    /// <summary>A proposal block that could not be read.</summary>
    Invalid,
}

/// <summary>One part of an assistant message: text, code, a proposal card or an unreadable proposal.</summary>
public sealed class AssistantSegmentViewModel
{
    /// <summary>Initializes a new instance.</summary>
    /// <param name="segment">The parsed segment.</param>
    /// <param name="review">Opens the review of a proposal.</param>
    /// <param name="copy">Copies text to the clipboard.</param>
    public AssistantSegmentViewModel(AiAnswerSegment segment, Func<AiProposal, Task> review, Func<string, Task> copy)
    {
        ArgumentNullException.ThrowIfNull(segment);
        ArgumentNullException.ThrowIfNull(review);
        ArgumentNullException.ThrowIfNull(copy);
        switch (segment)
        {
            case AiCodeSegment c:
                (Kind, Text, Language, Error) = (AssistantSegmentKind.Code, c.Code, c.Language, c.Note);
                break;
            case AiProposalSegment p:
                Kind = AssistantSegmentKind.Proposal;
                Title = TitleOf(p.Proposal);
                ReviewCommand = new AsyncRelayCommand(() => review(p.Proposal));
                break;
            case AiInvalidProposalSegment i:
                (Kind, Text, Error) = (AssistantSegmentKind.Invalid, i.Raw, i.Error);
                break;
            case AiTextSegment t:
                Text = t.Text;
                break;
        }

        CopyCommand = new AsyncRelayCommand(() => copy(Text));
    }

    /// <summary>Gets the kind of segment.</summary>
    public AssistantSegmentKind Kind { get; }

    /// <summary>Gets the text, the code or the raw block.</summary>
    public string Text { get; } = "";

    /// <summary>Gets the language of a code block.</summary>
    public string Language { get; } = "";

    /// <summary>Gets the title of a proposal card.</summary>
    public string Title { get; } = "";

    /// <summary>Gets the error of an unreadable proposal, or the note of a code block.</summary>
    public string? Error { get; }

    /// <summary>Gets the command opening the review of a proposal; <see langword="null"/> for other kinds.</summary>
    public IAsyncRelayCommand? ReviewCommand { get; }

    /// <summary>Gets the command copying <see cref="Text"/>.</summary>
    public IAsyncRelayCommand CopyCommand { get; }

    private static string TitleOf(AiProposal proposal) => proposal switch
    {
        RequestProposal r => Strings.AiPanelProposedRequest(r.Request.Name),
        ScriptProposal s => Strings.AiPanelProposedScript(s.Language),
        _ => Strings.AiPanelProposedDocumentation,
    };
}
