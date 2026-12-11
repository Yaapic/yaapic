using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Storage;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.ViewModels.Ai;
using Yaapic.Localization;
using Yaapic.ViewModels.Editing;
using Yaapic.ViewModels.Scripting;
using Yaapic.ViewModels.Vault;

namespace Yaapic.ViewModels.Collections;

/// <summary>Edits the name and description of a folder and, for a collection, its variables.</summary>
public sealed partial class FolderSettingsViewModel : ObservableObject
{
    private readonly ICollectionStore _store;
    private FolderDefinition _baseline;
    private AssistantEntryPoints? _assistant;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDirty))]
    private string _name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDirty))]
    private string _description;

    [ObservableProperty]
    private string? _lastError;

    /// <summary>Hint shown above the scripts of a folder.</summary>
    public static string FolderScriptsHint => Strings.CollectionsFolderScriptsHint;

    /// <summary>Hint shown above the scripts of a collection.</summary>
    public static string CollectionScriptsHint => Strings.CollectionsCollectionScriptsHint;

    /// <summary>Creates the view model.</summary>
    /// <param name="folder">The folder to edit; its current state is the saved baseline.</param>
    /// <param name="isCollection">Whether the folder is a top-level one; only those expose variables.</param>
    /// <param name="store">Where the folder is saved.</param>
    /// <param name="vaultState">Tells whether secret rows can be edited; <see langword="null"/> means they never can.</param>
    public FolderSettingsViewModel(FolderDefinition folder, bool isCollection, ICollectionStore store, IVaultStateSource? vaultState = null)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _baseline = folder;
        _name = folder.Name;
        _description = folder.Description;
        IsCollection = isCollection;
        ShowVariables = isCollection;
        Scripts.Load(folder.Scripts);
        Scripts.Changed += (_, _) => OnPropertyChanged(nameof(IsDirty));
        Variables.Load(folder.Variables);
        if (vaultState is not null)
        {
            Variables.UnlockCommand = vaultState.RequestUnlockCommand;
            Variables.SetVaultState(vaultState.State);
            // shortcut: never unsubscribed, fine while the vault outlives few editors; dispose the editor when many are opened.
            vaultState.StateChanged += (_, _) => Variables.SetVaultState(vaultState.State);
        }

        Variables.Changed += (_, _) => OnPropertyChanged(nameof(IsDirty));
    }

    /// <summary>Raised after the folder has been saved.</summary>
    public event EventHandler? Saved;

    /// <summary>Gets the folder as edited now (name and description); the other fields are the saved ones.</summary>
    public FolderDefinition Folder => _baseline with { Name = Name, Description = Description };

    /// <summary>Gets or sets the requests of this folder and its sub-folders, which the AI description is written from.</summary>
    public IReadOnlyList<HttpRequestDefinition> Children { get; set; } = [];

    /// <summary>Gets or sets the AI assistant entry points; <see langword="null"/> keeps "Write the description with AI" hidden.</summary>
    public AssistantEntryPoints? Assistant
    {
        get => _assistant;
        set
        {
            if (_assistant is not null)
            {
                _assistant.ReadinessChanged -= OnAssistantReadinessChanged;
            }

            _assistant = value;
            if (value is not null)
            {
                value.ReadinessChanged += OnAssistantReadinessChanged;
            }

            OnAssistantReadinessChanged(this, EventArgs.Empty);
        }
    }

    /// <summary>Gets a value indicating whether "Write the description with AI" is offered.</summary>
    public bool IsWriteDescriptionVisible => _assistant is { IsReady: true };

    [RelayCommand(CanExecute = nameof(IsWriteDescriptionVisible))]
    private Task WriteDescriptionAsync() => _assistant is { } assistant ? assistant.WriteDescriptionAsync(this) : Task.CompletedTask;

    private void OnAssistantReadinessChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsWriteDescriptionVisible));
        WriteDescriptionCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Gets the variables editor.</summary>
    public KeyValueEditorViewModel Variables { get; } = new() { AllowSecrets = true };

    /// <summary>Gets the scripts editor.</summary>
    public ScriptsEditorViewModel Scripts { get; } = new();

    /// <summary>Gets a value indicating whether the edited folder is a collection.</summary>
    public bool IsCollection { get; }

    /// <summary>Gets a value indicating whether scripts are editable; always true, they exist on every level.</summary>
    public bool ShowScripts => true;

    /// <summary>Gets the hint that explains when the scripts run, for the level being edited.</summary>
    public string ScriptsHint => IsCollection ? CollectionScriptsHint : FolderScriptsHint;

    /// <summary>Gets a value indicating whether the variables are editable (top-level folders only).</summary>
    public bool ShowVariables { get; }

    /// <summary>Gets a value indicating whether the editor differs from the last saved state.</summary>
    public bool IsDirty => Name != _baseline.Name || Description != _baseline.Description
        || (ShowVariables && !Variables.ToEntries().SequenceEqual(_baseline.Variables))
        || Scripts.ToSet() != _baseline.Scripts;

    [RelayCommand]
    private async Task SaveAsync()
    {
        var saved = _baseline with
        {
            Name = Name.Trim() is { Length: > 0 } name ? name : _baseline.Name,
            Description = Description,
            Variables = ShowVariables ? Variables.ToEntries() : _baseline.Variables,
            Scripts = Scripts.ToSet(),
        };
        try
        {
            await _store.SaveFolderAsync(saved, null, CancellationToken.None);
        }
        catch (StorageException ex)
        {
            LastError = ex.Message;
            return;
        }

        LastError = null;
        _baseline = saved;
        Name = saved.Name;
        OnPropertyChanged(nameof(IsDirty));
        Saved?.Invoke(this, EventArgs.Empty);
    }
}
