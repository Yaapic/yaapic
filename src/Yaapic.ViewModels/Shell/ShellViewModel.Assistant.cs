using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.ViewModels.Ai;

namespace Yaapic.ViewModels.Shell;

public sealed partial class ShellViewModel
{
    private Func<NewRequestFromTextViewModel>? _createNewFromText;
    private Func<AiSettingsViewModel>? _createAiSettings;

    /// <summary>Gets the AI assistant panel; <see langword="null"/> until <see cref="AttachAssistant"/> is called.</summary>
    public AssistantPanelViewModel? Assistant { get; private set; }

    /// <summary>Gets a value indicating whether the assistant panel is shown: it is open and the Requests section is showing.</summary>
    public bool IsAssistantVisible => Assistant is { IsOpen: true } && IsRequestsSection;

    /// <summary>Gets a value indicating whether the assistant is attached and ready; the views show the quick actions only then.</summary>
    public bool IsAiReady => Assistant is { IsReady: true };

    /// <summary>Raised when the user asks to set the assistant up; the views open the AI settings.</summary>
    public event EventHandler? AiSettingsRequested;

    /// <summary>Raised when the user asks for "New request from description"; the views open the dialog.</summary>
    public event EventHandler? NewRequestFromTextRequested;

    /// <summary>Hands the shell the assistant; the composition root calls it once.</summary>
    /// <param name="assistant">The assistant panel.</param>
    /// <param name="entryPoints">The quick actions, given to every tab and to the folder settings.</param>
    /// <param name="newFromText">Creates the "New request from description" view model.</param>
    /// <exception cref="InvalidOperationException">Already attached.</exception>
    public void AttachAssistant(AssistantPanelViewModel assistant, AssistantEntryPoints entryPoints, Func<NewRequestFromTextViewModel> newFromText)
    {
        ArgumentNullException.ThrowIfNull(assistant);
        ArgumentNullException.ThrowIfNull(entryPoints);
        ArgumentNullException.ThrowIfNull(newFromText);
        if (Assistant is not null)
        {
            throw new InvalidOperationException("The assistant is already attached.");
        }

        (Assistant, _createNewFromText) = (assistant, newFromText);
        assistant.PropertyChanged += OnAssistantPropertyChanged;
        assistant.SettingsRequested += (_, _) => RequestAiSettings();
        Collections.Assistant = entryPoints;
        foreach (var tab in Tabs.Tabs)
        {
            tab.Assistant = entryPoints;
        }

        Tabs.Tabs.CollectionChanged += (_, e) =>
        {
            foreach (var tab in e.NewItems?.OfType<Requests.RequestEditorViewModel>() ?? [])
            {
                tab.Assistant = entryPoints;
            }
        };
        OnPropertyChanged(nameof(Assistant));
        OnPropertyChanged(nameof(IsAssistantVisible));
        OnPropertyChanged(nameof(IsAiReady));
    }

    /// <summary>Gets the host the front-end gives its assistant dialogs to; <see langword="null"/> until <see cref="AttachAssistantUi"/> is called.</summary>
    public AssistantDialogsHost? AssistantDialogs { get; private set; }

    /// <summary>Hands the shell what the views need around the assistant; the composition root calls it once.</summary>
    /// <param name="dialogs">The host the front-end plugs its dialogs into.</param>
    /// <param name="settings">Creates the AI settings view model.</param>
    public void AttachAssistantUi(AssistantDialogsHost dialogs, Func<AiSettingsViewModel> settings)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(settings);
        (AssistantDialogs, _createAiSettings) = (dialogs, settings);
    }

    /// <summary>
    /// Creates the AI settings view model: its vault request opens the vault setup or unlock dialog and a saved change refreshes the panel.
    /// The view calls <see cref="AiSettingsViewModel.LoadAsync"/>.
    /// </summary>
    /// <returns>A new view model.</returns>
    /// <exception cref="InvalidOperationException"><see cref="AttachAssistantUi"/> was not called.</exception>
    public AiSettingsViewModel CreateAiSettings()
    {
        var settings = (_createAiSettings ?? throw new InvalidOperationException("The assistant is not attached.")).Invoke();
        settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AiSettingsViewModel.IsEnabled))
            {
                Assistant?.Refresh();
            }
        };
        settings.VaultRequested += (_, _) =>
        {
            if (Vault.RequestSetupCommand.CanExecute(null))
            {
                Vault.RequestSetupCommand.Execute(null);
            }
            else if (Vault.RequestUnlockCommand.CanExecute(null))
            {
                Vault.RequestUnlockCommand.Execute(null);
            }
        };
        return settings;
    }

    /// <summary>Asks the views to open the AI settings.</summary>
    public void RequestAiSettings() => AiSettingsRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Asks the views to open "New request from description"; does nothing unless the assistant is ready.</summary>
    public void RequestNewRequestFromText()
    {
        if (IsAiReady)
        {
            NewRequestFromTextRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Creates the view model of "New request from description".</summary>
    /// <returns>A new view model.</returns>
    /// <exception cref="InvalidOperationException"><see cref="AttachAssistant"/> was not called.</exception>
    public NewRequestFromTextViewModel CreateNewRequestFromText() =>
        (_createNewFromText ?? throw new InvalidOperationException("The assistant is not attached.")).Invoke();

    /// <summary>Shows or hides the assistant panel; bound to Ctrl+Shift+I (Cmd+Shift+I).</summary>
    [RelayCommand]
    private void ToggleAssistant()
    {
        if (Assistant is not { } assistant)
        {
            return;
        }

        assistant.IsOpen = !assistant.IsOpen;
        if (assistant.IsOpen)
        {
            assistant.Refresh();
        }
    }

    private void OnAssistantPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AssistantPanelViewModel.IsOpen))
        {
            OnPropertyChanged(nameof(IsAssistantVisible));
        }
        else if (e.PropertyName == nameof(AssistantPanelViewModel.IsReady))
        {
            OnPropertyChanged(nameof(IsAiReady));
        }
    }
}
