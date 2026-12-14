using Microsoft.UI.Xaml;
using Yaapic.Core.Ai;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Ai;

namespace Yaapic.App.WinUI.Services;

/// <summary>The WinUI side of <see cref="IAssistantDialogs"/>: the outbound preview and the proposal review, shown over the main window.</summary>
/// <param name="root">Gives the XAML root of the main window.</param>
/// <param name="theme">Gives the theme of the main window.</param>
/// <param name="clipboard">The service that owns the clipboard.</param>
internal sealed class WinUIAssistantDialogs(Func<XamlRoot?> root, Func<ElementTheme> theme, IDialogService clipboard) : IAssistantDialogs
{
    /// <inheritdoc/>
    public Task<AiOutboundPreview?> ShowPreviewAsync(AiOutboundPreviewViewModel preview) =>
        root() is { } xamlRoot ? Views.AiPreviewDialog.ShowAsync(preview, xamlRoot, theme()) : Task.FromResult<AiOutboundPreview?>(null);

    /// <inheritdoc/>
    public Task ShowReviewAsync(ProposalReviewViewModel review) =>
        root() is { } xamlRoot ? Views.ProposalReviewDialog.ShowAsync(review, xamlRoot, theme()) : Task.CompletedTask;

    /// <inheritdoc/>
    public Task SetClipboardTextAsync(string text) => clipboard.SetClipboardTextAsync(text);
}
