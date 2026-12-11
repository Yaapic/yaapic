using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.Core.Ai;
using Yaapic.ViewModels.Ai;

namespace Yaapic.App.WinUI.Views;

/// <summary>Dialog that shows what is about to be sent to the AI provider and lets the user untick parts (ADR 0036).</summary>
public sealed partial class AiPreviewDialog : ContentDialog
{
    private AiPreviewDialog(AiOutboundPreviewViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Services.DialogButtons.Normalize(this);
    }

    /// <summary>Gets the preview being edited.</summary>
    public AiOutboundPreviewViewModel ViewModel { get; }

    /// <summary>Shows the dialog.</summary>
    /// <param name="viewModel">The preview view model.</param>
    /// <param name="xamlRoot">The XAML root of the window.</param>
    /// <param name="theme">The theme to apply.</param>
    /// <returns>The preview to send, or <see langword="null"/> when the user cancelled.</returns>
    public static async Task<AiOutboundPreview?> ShowAsync(AiOutboundPreviewViewModel viewModel, XamlRoot xamlRoot, ElementTheme theme)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        var dialog = new AiPreviewDialog(viewModel) { XamlRoot = xamlRoot, RequestedTheme = theme };
        await Services.WinUIDialogService.NestedAsync(() => dialog.ShowAsync().AsTask());
        return viewModel.Outcome;
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) => ViewModel.SendCommand.Execute(null);
}
