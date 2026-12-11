using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.ViewModels.Ai;

namespace Yaapic.App.WinUI.Views;

/// <summary>
/// Dialog that creates a request from a description or a pasted cURL command through a <see cref="NewRequestFromTextViewModel"/>.
/// A cURL command is converted locally and the dialog stays open with the message; any other text closes it and goes to the assistant.
/// </summary>
public sealed partial class NewRequestFromTextDialog : ContentDialog
{
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private NewRequestFromTextDialog(NewRequestFromTextViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Services.DialogButtons.Normalize(this);
        Loaded += (_, _) => Input.Focus(FocusState.Programmatic);
        Closed += (_, _) => _closed.TrySetResult();
        viewModel.CloseRequested += (_, _) =>
        {
            // The preview dialog opens right after this one: it waits for the close (WinUI shows one dialog at a time).
            Services.WinUIDialogService.Closing = _closed.Task;
            Hide();
        };
    }

    /// <summary>Gets the view model.</summary>
    public NewRequestFromTextViewModel ViewModel { get; }

    /// <summary>Shows the dialog until it is closed.</summary>
    /// <param name="viewModel">The view model.</param>
    /// <param name="xamlRoot">The XAML root of the window.</param>
    /// <param name="theme">The theme to apply.</param>
    /// <returns>A task that completes when the dialog is closed.</returns>
    public static Task ShowAsync(NewRequestFromTextViewModel viewModel, XamlRoot xamlRoot, ElementTheme theme)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        return new NewRequestFromTextDialog(viewModel) { XamlRoot = xamlRoot, RequestedTheme = theme }.ShowAsync().AsTask();
    }

    // Generate runs the command; the dialog stays open unless the view model asks to close it.
    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ViewModel.GenerateCommand.Execute(null);
    }
}
