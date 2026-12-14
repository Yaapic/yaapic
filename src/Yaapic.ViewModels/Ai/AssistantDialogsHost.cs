using Yaapic.Core.Ai;
using Yaapic.UI.Abstractions;

namespace Yaapic.ViewModels.Ai;

/// <summary>
/// The <see cref="IAssistantDialogs"/> the composition root hands the panel before any view exists; a front-end sets <see cref="Target"/>.
/// Until then a preview counts as cancelled, so nothing is ever sent without the user seeing it.
/// </summary>
public sealed class AssistantDialogsHost(IDialogService? clipboard = null) : IAssistantDialogs
{
    /// <summary>Gets or sets the platform implementation.</summary>
    public IAssistantDialogs? Target { get; set; }

    /// <inheritdoc/>
    public Task<AiOutboundPreview?> ShowPreviewAsync(AiOutboundPreviewViewModel preview) =>
        Target?.ShowPreviewAsync(preview) ?? Task.FromResult<AiOutboundPreview?>(null);

    /// <inheritdoc/>
    public Task ShowReviewAsync(ProposalReviewViewModel review) => Target?.ShowReviewAsync(review) ?? Task.CompletedTask;

    /// <inheritdoc/>
    public Task SetClipboardTextAsync(string text) =>
        Target?.SetClipboardTextAsync(text) ?? clipboard?.SetClipboardTextAsync(text) ?? Task.CompletedTask;
}
