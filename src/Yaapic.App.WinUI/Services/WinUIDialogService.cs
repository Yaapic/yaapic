using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using WinRT.Interop;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;
using Yaapic.UI.Abstractions.Plugins;

namespace Yaapic.App.WinUI.Services;

/// <summary>A dialog that hides while another dialog is shown, then comes back (WinUI shows one ContentDialog at a time).</summary>
internal interface ISuspendableDialog
{
    /// <summary>Hides the dialog and completes once it is hidden.</summary>
    /// <returns>A task completing when the dialog is closed.</returns>
    Task SuspendAsync();

    /// <summary>Lets the owner show the dialog again.</summary>
    void Resume();
}

/// <summary>Shows the ViewModel confirmation prompts as <see cref="ContentDialog"/>s on the Yaapic window the user is in.</summary>
public sealed class WinUIDialogService : IDialogService
{
    private readonly Func<Window> _owner;

    /// <summary>Gets or sets the dialog currently open that nested dialogs must hide first.</summary>
    internal static ISuspendableDialog? Foreground { get; set; }

    /// <summary>Gets or sets a task that completes when a dialog that is closing itself is gone; the next dialog waits for it.</summary>
    internal static Task Closing { get; set; } = Task.CompletedTask;

    /// <summary>Runs a dialog, hiding the foreground dialog while it is shown.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="show">Shows the dialog.</param>
    /// <returns>The result of <paramref name="show"/>.</returns>
    internal static async Task<T> NestedAsync<T>(Func<Task<T>> show)
    {
        if (Foreground is not { } parent)
        {
            await Closing;
            return await show();
        }

        await parent.SuspendAsync();
        try
        {
            return await show();
        }
        finally
        {
            parent.Resume();
        }
    }

    /// <summary>Creates the service.</summary>
    /// <param name="owner">Returns the window that owns the dialogs and the file pickers, evaluated at each call.</param>
    public WinUIDialogService(Func<Window> owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
    }

    /// <inheritdoc/>
    public async Task<bool> ConfirmAsync(string title, string message) =>
        await ShowAsync(new ContentDialog
        {
            Title = title,
            Content = new ScrollViewer { MaxHeight = 360, Content = Body(message) },
            PrimaryButtonText = Strings.CommonContinue,
            PrimaryButtonStyle = (Style)Application.Current.Resources["YaapicPrimaryButtonStyle"],
            CloseButtonText = Strings.CommonCancel,
            CloseButtonStyle = DialogButtonStyle,
            DefaultButton = ContentDialogButton.Close,
        }) == ContentDialogResult.Primary;

    /// <inheritdoc/>
    public async Task<int> ChooseAsync(string title, string message, IReadOnlyList<string> choices)
    {
        // A content dialog has three buttons at most, so the actions are radio buttons and the buttons Continue and Cancel.
        var options = new RadioButtons { Margin = new Thickness(0, 12, 0, 0) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(options, title);
        foreach (var choice in choices)
        {
            options.Items.Add(choice);
        }

        options.SelectedIndex = 0;

        var result = await ShowAsync(new ContentDialog
        {
            Title = title,
            Content = new StackPanel { Children = { Body(message), options } },
            PrimaryButtonText = Strings.CommonContinue,
            PrimaryButtonStyle = (Style)Application.Current.Resources["YaapicPrimaryButtonStyle"],
            CloseButtonText = Strings.CommonCancel,
            CloseButtonStyle = DialogButtonStyle,
            DefaultButton = ContentDialogButton.Primary,
        });
        return result == ContentDialogResult.Primary ? Math.Max(0, options.SelectedIndex) : -1;
    }

    /// <inheritdoc/>
    public async Task<UnsavedChoice> ConfirmUnsavedAsync(string itemName)
    {
        var result = await ShowAsync(new ContentDialog
        {
            Title = Strings.DialogSaveChangesTitle(itemName),
            Content = Body(Strings.DialogSaveChangesBody),
            PrimaryButtonText = Strings.CommonSave,
            SecondaryButtonText = Strings.DialogDontSave,
            CloseButtonText = Strings.CommonCancel,
            DefaultButton = ContentDialogButton.Primary,
            PrimaryButtonStyle = (Style)Application.Current.Resources["YaapicPrimaryButtonStyle"],
            SecondaryButtonStyle = DialogButtonStyle,
            CloseButtonStyle = DialogButtonStyle,
        });
        return result switch
        {
            ContentDialogResult.Primary => UnsavedChoice.Save,
            ContentDialogResult.Secondary => UnsavedChoice.Discard,
            _ => UnsavedChoice.Cancel,
        };
    }

    /// <inheritdoc/>
    public async Task<bool> ConfirmDeleteAsync(string itemName) =>
        await ShowAsync(new ContentDialog
        {
            Title = Strings.DialogDeleteTitle(itemName),
            Content = Body(Strings.DialogDeleteBody),
            PrimaryButtonText = Strings.CommonDelete,
            PrimaryButtonStyle = (Style)Application.Current.Resources["YaapicDangerButtonStyle"],
            CloseButtonText = Strings.CommonCancel,
            CloseButtonStyle = DialogButtonStyle,
            DefaultButton = ContentDialogButton.Close,
        }) == ContentDialogResult.Primary;

    /// <inheritdoc/>
    public async Task<string?> PromptTextAsync(string title, string label, string initialText)
    {
        var box = new TextBox { Header = label, Text = initialText };
        box.Loaded += (_, _) => box.SelectAll();
        var dialog = new ContentDialog
        {
            Title = title,
            Content = box,
            PrimaryButtonText = Strings.CommonOk,
            PrimaryButtonStyle = (Style)Application.Current.Resources["YaapicPrimaryButtonStyle"],
            CloseButtonText = Strings.CommonCancel,
            CloseButtonStyle = DialogButtonStyle,
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(initialText),
        };
        box.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(box.Text);
        return await ShowAsync(dialog) == ContentDialogResult.Primary ? box.Text.Trim() : null;
    }

    /// <inheritdoc/>
    public async Task<bool> ConfirmPluginAsync(PluginConsentRequest request) =>
        await ShowAsync(Views.PluginConsentDialog.Create(request)) == ContentDialogResult.Primary;

    /// <inheritdoc/>
    public async Task<string?> PickFileAsync(string title)
    {
        var picker = new FileOpenPicker { CommitButtonText = title };
        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(_owner()));
        return (await picker.PickSingleFileAsync())?.Path;
    }

    /// <inheritdoc/>
    public async Task<string?> PickFolderAsync(string title)
    {
        try
        {
            var picker = new FolderPicker { CommitButtonText = title, SuggestedStartLocation = PickerLocationId.DocumentsLibrary };
            picker.FileTypeFilter.Add("*");
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(_owner()));
            return (await picker.PickSingleFolderAsync())?.Path;
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> SaveFileAsync(string suggestedName, byte[] content)
    {
        var picker = new FileSavePicker { SuggestedFileName = suggestedName };
        var extension = Path.GetExtension(suggestedName);
        if (extension.Length > 1)
        {
            picker.FileTypeChoices.Add(Strings.FilesFileOfType(extension.TrimStart('.').ToUpperInvariant()), [extension]);
        }

        picker.FileTypeChoices.Add(Strings.FilesAll, ["."]);
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(_owner()));
        if (await picker.PickSaveFileAsync() is not { } file)
        {
            return false;
        }

        try
        {
            await File.WriteAllBytesAsync(file.Path, content);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public Task SetClipboardTextAsync(string text)
    {
        var package = new DataPackage();
        package.SetText(text);
        Clipboard.SetContent(package);
        return Task.CompletedTask;
    }

    private static Style DialogButtonStyle => (Style)Application.Current.Resources["YaapicDialogButtonStyle"];

    private static TextBlock Body(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Style = (Style)Application.Current.Resources["YaapicDialogBodyTextStyle"],
    };

    private async Task<ContentDialogResult> ShowAsync(ContentDialog dialog)
    {
        if (_owner().Content?.XamlRoot is not { } root)
        {
            return ContentDialogResult.None;
        }

        dialog.XamlRoot = root;
        DialogButtons.Normalize(dialog);
        // A dialog is hosted in a popup layer that ignores the window content theme override.
        dialog.RequestedTheme = ((FrameworkElement)root.Content).RequestedTheme;
        return await NestedAsync(() => dialog.ShowAsync().AsTask());
    }
}
