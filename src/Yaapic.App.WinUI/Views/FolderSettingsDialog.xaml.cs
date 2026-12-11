using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.App.WinUI.Services;
using Yaapic.ViewModels.Collections;

namespace Yaapic.App.WinUI.Views;

/// <summary>Dialog that edits the name, description, variables and scripts of a folder through a <see cref="FolderSettingsViewModel"/>.</summary>
public sealed partial class FolderSettingsDialog : ContentDialog, ISuspendableDialog
{
    private TaskCompletionSource? _resume;
    private TaskCompletionSource? _hidden;

    private FolderSettingsDialog(FolderSettingsViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ViewModel = viewModel;
        InitializeComponent();
        Services.DialogButtons.Normalize(this, new Thickness(0, 10, 16, 10));
        Variables.ViewModel = viewModel.Variables;
        ScriptsEditor.ViewModel = viewModel.Scripts;
        Closed += (_, _) => _hidden?.TrySetResult();
        Loaded += (_, _) =>
        {
            Fit();
            XamlRoot.Changed += (_, _) => Fit();
        };
    }

    /// <summary>Gets the edited folder settings.</summary>
    public FolderSettingsViewModel ViewModel { get; }

    /// <summary>Shows the dialog until the user closes it; the assistant's preview dialog hides it meanwhile and it comes back.</summary>
    /// <param name="viewModel">The folder settings to edit.</param>
    /// <param name="xamlRoot">The XAML root of the window.</param>
    /// <param name="theme">The theme to apply.</param>
    /// <returns>A task that completes when the dialog is closed for good.</returns>
    public static async Task RunAsync(FolderSettingsViewModel viewModel, XamlRoot xamlRoot, ElementTheme theme)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        try
        {
            while (true)
            {
                var dialog = new FolderSettingsDialog(viewModel) { XamlRoot = xamlRoot, RequestedTheme = theme };
                WinUIDialogService.Foreground = dialog;
                await dialog.ShowAsync();
                if (dialog._resume is not { } resume)
                {
                    return;
                }

                await resume.Task;
            }
        }
        finally
        {
            WinUIDialogService.Foreground = null;
        }
    }

    /// <inheritdoc/>
    public async Task SuspendAsync()
    {
        _resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _hidden = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Hide();
        await _hidden.Task;
    }

    /// <inheritdoc/>
    public void Resume() => _resume?.TrySetResult();

    // The footer Save runs the command; the dialog stays open unless the view model closes it.
    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ViewModel.SaveCommand.Execute(null);
    }

    // Keeps the dialog clear of the title bar (the system caption buttons draw above any popup) when the window is small.
    private void Fit()
    {
        var size = XamlRoot.Size;
        Body.Width = Math.Clamp(size.Width - 64, 320, 640);
        Scroller.MaxHeight = Math.Max(64, size.Height - 2 * 56 - 52 - 56);
    }
}
