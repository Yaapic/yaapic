using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.App.WinUI.Services;
using Yaapic.Localization;
using Yaapic.ViewModels.Ai;

namespace Yaapic.App.WinUI.Views;

/// <summary>Dialog that edits the AI assistant settings through an <see cref="AiSettingsViewModel"/>.</summary>
public sealed partial class AiSettingsDialog : ContentDialog, ISuspendableDialog
{
    private TaskCompletionSource? _resume;
    private TaskCompletionSource? _hidden;

    private AiSettingsDialog(AiSettingsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DialogButtons.Normalize(this, new Thickness(0, 10, 16, 10));
        Loaded += (_, _) =>
        {
            Fit();
            XamlRoot.Changed += (_, _) => Fit();
        };
        Closed += (_, _) => _hidden?.TrySetResult();
    }

    /// <summary>Gets the edited settings.</summary>
    public AiSettingsViewModel ViewModel { get; }

    /// <summary>Shows the dialog until the user closes it; a nested dialog (consent, vault) hides it meanwhile and it comes back.</summary>
    /// <param name="viewModel">The loaded settings.</param>
    /// <param name="xamlRoot">The XAML root of the window.</param>
    /// <param name="theme">The theme to apply.</param>
    /// <returns>A task that completes when the dialog is closed for good.</returns>
    public static async Task RunAsync(AiSettingsViewModel viewModel, XamlRoot xamlRoot, ElementTheme theme)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(xamlRoot);
        try
        {
            while (true)
            {
                var dialog = new AiSettingsDialog(viewModel) { XamlRoot = xamlRoot, RequestedTheme = theme };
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

    private string StatusText(bool enabled) => enabled ? Strings.AiSettingsStatusOn : Strings.AiSettingsStatusOff;

    private bool IsEditable(string? blockedText) => string.IsNullOrEmpty(blockedText);

    private Visibility ErrorsVisibility(IReadOnlyList<string> errors) => errors.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    private string ErrorsText(IReadOnlyList<string> errors) => string.Join(' ', errors);

    // The footer Save runs the command; the dialog stays open.
    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        ViewModel.SaveCommand.Execute(null);
    }

    // Keeps the dialog clear of the title bar when the window is small.
    private void Fit()
    {
        var size = XamlRoot.Size;
        Body.Width = Math.Clamp(size.Width - 64, 320, 640);
        Scroller.MaxHeight = Math.Max(64, size.Height - 2 * 56 - 52 - 56);
    }
}
