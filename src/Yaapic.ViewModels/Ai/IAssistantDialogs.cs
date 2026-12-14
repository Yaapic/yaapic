using Yaapic.Core.Ai;

namespace Yaapic.ViewModels.Ai;

/// <summary>The dialogs the assistant panel opens; each platform implements it (ADR 0035, ADR 0036).</summary>
public interface IAssistantDialogs
{
    /// <summary>Shows what is about to be sent and lets the user untick parts.</summary>
    /// <param name="preview">The preview view model.</param>
    /// <returns>The preview to send, or <see langword="null"/> when the user cancelled.</returns>
    Task<AiOutboundPreview?> ShowPreviewAsync(AiOutboundPreviewViewModel preview);

    /// <summary>Shows the review of a proposal.</summary>
    /// <param name="review">The review view model.</param>
    /// <returns>A task that completes when the dialog is closed.</returns>
    Task ShowReviewAsync(ProposalReviewViewModel review);

    /// <summary>Puts text on the clipboard.</summary>
    /// <param name="text">The text.</param>
    /// <returns>A task that completes when the text is copied.</returns>
    Task SetClipboardTextAsync(string text);
}
