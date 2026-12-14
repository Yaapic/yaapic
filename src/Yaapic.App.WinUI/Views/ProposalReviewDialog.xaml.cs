using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.Core.Ai;
using Yaapic.Localization;
using Yaapic.ViewModels.Ai;

namespace Yaapic.App.WinUI.Views;

/// <summary>
/// Dialog that shows the diff of an AI proposal and applies it to a draft through a <see cref="ProposalReviewViewModel"/>.
/// The two actions are the primary and secondary buttons; applying never sends or runs anything (ADR 0035).
/// </summary>
public sealed partial class ProposalReviewDialog : ContentDialog
{
    private ProposalReviewDialog(ProposalReviewViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Services.DialogButtons.Normalize(this);
        switch (viewModel.Proposal)
        {
            case RequestProposal:
                PrimaryButtonText = Strings.AiReviewOpenAsNew;
                SecondaryButtonText = Strings.AiReviewApplyToActive;
                IsSecondaryButtonEnabled = viewModel.CanApplyTo;
                break;
            case ScriptProposal:
                PrimaryButtonText = Strings.AiReviewReplace;
                SecondaryButtonText = Strings.AiReviewAppend;
                break;
            default:
                PrimaryButtonText = Strings.AiReviewApply;
                SecondaryButtonText = Strings.CommonCopy;
                IsPrimaryButtonEnabled = viewModel.HasFolder;
                break;
        }
    }

    /// <summary>Gets the proposal under review.</summary>
    public ProposalReviewViewModel ViewModel { get; }

    private Visibility RequestVisibility => ViewModel.Proposal is RequestProposal ? Visibility.Visible : Visibility.Collapsed;

    private Visibility TextVisibility => ViewModel.Proposal is RequestProposal ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Shows the dialog until the user applies the proposal or cancels.</summary>
    /// <param name="viewModel">The review view model.</param>
    /// <param name="xamlRoot">The XAML root of the window.</param>
    /// <param name="theme">The theme to apply.</param>
    /// <returns>A task that completes when the dialog is closed.</returns>
    public static Task ShowAsync(ProposalReviewViewModel viewModel, XamlRoot xamlRoot, ElementTheme theme)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        var dialog = new ProposalReviewDialog(viewModel) { XamlRoot = xamlRoot, RequestedTheme = theme };
        return Services.WinUIDialogService.NestedAsync(() => dialog.ShowAsync().AsTask());
    }

    // Every apply closes the dialog (the button's default); the buttons that cannot apply are disabled.
    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        switch (ViewModel.Proposal)
        {
            case RequestProposal:
                ViewModel.OpenAsNewCommand.Execute(null);
                break;
            case ScriptProposal:
                ViewModel.ReplaceCommand.Execute(null);
                break;
            default:
                ViewModel.ApplyCommand.Execute(null);
                break;
        }
    }

    private void OnSecondaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        switch (ViewModel.Proposal)
        {
            case RequestProposal:
                ViewModel.ApplyToActiveCommand.Execute(null);
                break;
            case ScriptProposal:
                ViewModel.AppendCommand.Execute(null);
                break;
            default:
                args.Cancel = true; // Copy keeps the dialog open.
                ViewModel.CopyCommand.Execute(null);
                break;
        }
    }
}
