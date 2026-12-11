using Yaapic.Core.Ai;

namespace Yaapic.ViewModels.Ai;

/// <summary>The view model of the proposal review dialog (the diff and the apply actions are added by M9-79).</summary>
/// <param name="proposal">The proposal to review.</param>
public sealed class ProposalReviewViewModel(AiProposal proposal)
{
    /// <summary>Gets the proposal to review.</summary>
    public AiProposal Proposal { get; } = proposal;
}
