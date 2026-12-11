using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Ai;
using Yaapic.Core.Secrets;
using Yaapic.Core.Storage;
using Yaapic.Localization;
using Yaapic.UI.Abstractions;

namespace Yaapic.ViewModels.Ai;

/// <summary>
/// The AI settings dialog: provider, URL, model, limits and prices, with "Load models" and "Test connection" (ADR 0036).
/// Nothing here calls a provider unless the user asks, and only after confirming the host that will be contacted.
/// </summary>
public sealed partial class AiSettingsViewModel : ObservableObject
{
    private static readonly HashSet<string> DraftProperties =
    [
        nameof(Provider), nameof(BaseUrl), nameof(Model), nameof(MaxOutputTokens), nameof(ResponseExcerptKilobytes),
        nameof(InputPrice), nameof(OutputPrice),
    ];

    private readonly AiAssistantService _service;
    private readonly IAiSettingsStore _store;
    private readonly AiKeyStore _keys;
    private readonly IDialogService _dialogs;
    private readonly ISecretVault _vault;
    private readonly TimeProvider _time;
    private AiSettings _loaded = AiSettings.Default;
    private bool _applying;
    private string? _confirmedHost;

    [ObservableProperty]
    private AiProviderPreset? _selectedPreset;

    [ObservableProperty]
    private AiProviderKind _provider = AiProviderKind.Anthropic;

    [ObservableProperty]
    private string _baseUrl = "";

    [ObservableProperty]
    private string _model = "";

    [ObservableProperty]
    private int _maxOutputTokens = 4096;

    [ObservableProperty]
    private int _responseExcerptKilobytes = 8;

    [ObservableProperty]
    private bool _previewEachMessage = true;

    [ObservableProperty]
    private string _inputPrice = "";

    [ObservableProperty]
    private string _outputPrice = "";

    [ObservableProperty]
    private IReadOnlyList<string> _errors = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadModelsCommand), nameof(TestConnectionCommand), nameof(SaveCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string? _testResult;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveKeyCommand))]
    private string _keyText = "";

    /// <summary>Creates the view model.</summary>
    /// <param name="service">The assistant service.</param>
    /// <param name="store">The settings store.</param>
    /// <param name="keys">The API key store.</param>
    /// <param name="dialogs">The dialog service.</param>
    /// <param name="vault">The secret vault holding the API keys.</param>
    /// <param name="time">The clock stamping the consent.</param>
    public AiSettingsViewModel(
        AiAssistantService service, IAiSettingsStore store, AiKeyStore keys, IDialogService dialogs, ISecretVault vault, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(vault);
        ArgumentNullException.ThrowIfNull(time);
        (_service, _store, _keys, _dialogs, _vault, _time) = (service, store, keys, dialogs, vault, time);
        vault.StateChanged += (_, _) => NotifyKeyState();
    }

    /// <summary>Raised when the user asks to create or unlock the vault; the shell opens its vault dialog.</summary>
    public event EventHandler? VaultRequested;

    /// <summary>Gets a value indicating whether the assistant is turned on in the saved settings.</summary>
    public bool IsEnabled => _loaded.Enabled;

    /// <summary>Gets a value indicating whether the draft provider needs an API key (not for a loopback host).</summary>
    public bool KeyRequired => !BuildDraft().IsLoopback;

    /// <summary>Gets a value indicating whether a key is stored for the draft provider.</summary>
    public bool HasStoredKey => _keys.HasKey(Provider);

    /// <summary>Gets why the key cannot be changed (vault missing or locked), or <see langword="null"/>.</summary>
    public string? KeyBlockedText => _vault.State switch
    {
        VaultState.NotCreated => Strings.AiSettingsVaultNotCreated,
        VaultState.Locked => Strings.AiSettingsVaultLocked,
        _ => null,
    };

    /// <summary>Gets the provider presets, "Custom" last.</summary>
    public IReadOnlyList<AiProviderPreset> Presets => AiProviderDefaults.Presets;

    /// <summary>Gets the model ids found by <see cref="LoadModelsCommand"/>.</summary>
    public ObservableCollection<string> Models { get; } = [];

    /// <summary>Gets a value indicating whether the draft can be saved.</summary>
    public bool CanSave => Errors.Count == 0 && !IsBusy;

    /// <summary>Fills the draft from the store. It makes no network call.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task completing when the draft is filled.</returns>
    public async Task LoadAsync(CancellationToken ct)
    {
        _loaded = await _store.LoadAsync(ct);
        OnPropertyChanged(nameof(IsEnabled));
        _applying = true;
        try
        {
            Provider = _loaded.Provider;
            BaseUrl = _loaded.EffectiveBaseUrl;
            Model = _loaded.Model;
            MaxOutputTokens = _loaded.MaxOutputTokens;
            ResponseExcerptKilobytes = _loaded.ResponseExcerptBytes / 1024;
            PreviewEachMessage = _loaded.PreviewEachMessage;
            InputPrice = FormatPrice(_loaded.InputPricePerMillion);
            OutputPrice = FormatPrice(_loaded.OutputPricePerMillion);
            SelectedPreset = Presets.FirstOrDefault(p => p.Kind == Provider && p.BaseUrl == BaseUrl) ?? Presets[^1];
        }
        finally
        {
            _applying = false;
        }

        Revalidate();
        NotifyKeyState();
    }

    partial void OnSelectedPresetChanged(AiProviderPreset? value)
    {
        if (_applying || value is null)
        {
            return;
        }

        _applying = true;
        try
        {
            Provider = value.Kind;
            BaseUrl = value.BaseUrl;
        }
        finally
        {
            _applying = false;
        }
    }

    partial void OnBaseUrlChanged(string value)
    {
        if (!_applying && SelectedPreset is { } p && p.BaseUrl != value.Trim())
        {
            _applying = true;
            SelectedPreset = Presets[^1];
            _applying = false;
        }
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is not null && DraftProperties.Contains(e.PropertyName))
        {
            Revalidate();
        }

        if (e.PropertyName is nameof(Provider) or nameof(BaseUrl))
        {
            NotifyKeyState();
        }

        if (e.PropertyName is nameof(Errors))
        {
            OnPropertyChanged(nameof(CanSave));
            SaveCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>Lists the models of the provider and fills <see cref="Models"/>.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task completing when the list is loaded or the call failed.</returns>
    [RelayCommand(CanExecute = nameof(CanCall), IncludeCancelCommand = true)]
    private Task LoadModelsAsync(CancellationToken ct) => CallAsync(async draft =>
    {
        var ids = await _service.ListModelsAsync(draft, EffectiveKey(draft), ct);
        Models.Clear();
        foreach (var id in ids)
        {
            Models.Add(id);
        }

        TestResult = null;
    }, ex => ex.Kind is AiErrorKind.Unauthorized or AiErrorKind.Forbidden ? Describe(ex) : Strings.AiSettingsModelListFailed(Describe(ex)));

    /// <summary>Sends a one-token message to check the connection.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task completing when the provider answered or the call failed.</returns>
    [RelayCommand(CanExecute = nameof(CanCall), IncludeCancelCommand = true)]
    private Task TestConnectionAsync(CancellationToken ct) => CallAsync(async draft =>
    {
        await _service.TestConnectionAsync(draft, EffectiveKey(draft), ct);
        TestResult = Strings.AiSettingsConnected(draft.Model);
    }, ex => Strings.AiSettingsConnectionFailed(Describe(ex)));

    /// <summary>Saves the draft, keeping the saved "enabled" flag and consent, and reloads the service.</summary>
    /// <returns>A task completing when the settings are saved.</returns>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        ErrorMessage = null;
        try
        {
            await PersistAsync(BuildDraft());
        }
        catch (StorageException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    /// <summary>Turns the assistant on after the consent dialog; nothing changes when the user cancels.</summary>
    /// <returns>A task completing when the assistant is on or the user declined.</returns>
    [RelayCommand]
    private async Task TurnOnAsync()
    {
        ErrorMessage = null;
        var draft = BuildDraft();
        if (Errors.Count > 0)
        {
            ErrorMessage = string.Join(' ', Errors);
            return;
        }

        if (draft.Model.Length == 0)
        {
            ErrorMessage = Strings.AiSettingsChooseModel;
            return;
        }

        if (KeyRequired && !HasStoredKey)
        {
            ErrorMessage = Strings.AiSettingsKeyMissing;
            return;
        }

        var host = new Uri(draft.EffectiveBaseUrl).Host;
        if (!await _dialogs.ConfirmAsync(Strings.AiConsentTitle, AiConsentText.Build(host, draft.IsLoopback)))
        {
            return;
        }

        try
        {
            await PersistAsync(draft with
            {
                Enabled = true,
                ConsentVersion = AiSettings.CurrentConsentVersion,
                ConsentedAt = _time.GetUtcNow(),
            });
        }
        catch (StorageException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    /// <summary>Turns the assistant off, keeping the provider settings, the key and the consent.</summary>
    /// <returns>A task completing when the assistant is off.</returns>
    [RelayCommand]
    private async Task TurnOffAsync()
    {
        ErrorMessage = null;
        try
        {
            await PersistAsync(_loaded with { Enabled = false });
        }
        catch (StorageException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    /// <summary>Stores the typed key in the vault for the draft provider, then clears the entry.</summary>
    /// <returns>A task completing when the key is stored.</returns>
    [RelayCommand(CanExecute = nameof(CanSaveKey))]
    private async Task SaveKeyAsync()
    {
        ErrorMessage = null;
        try
        {
            await _keys.SetAsync(Provider, KeyText, CancellationToken.None);
            KeyText = "";
            await _service.ReloadSettingsAsync(CancellationToken.None);
            NotifyKeyState();
        }
        catch (VaultException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    /// <summary>Removes the stored key of the draft provider after a confirmation.</summary>
    /// <returns>A task completing when the key is removed or the user declined.</returns>
    [RelayCommand]
    private async Task RemoveKeyAsync()
    {
        if (!await _dialogs.ConfirmAsync(Strings.AiSettingsRemoveKeyTitle, Strings.AiSettingsRemoveKeyMessage))
        {
            return;
        }

        ErrorMessage = null;
        try
        {
            await _keys.RemoveAsync(Provider, CancellationToken.None);
            await _service.ReloadSettingsAsync(CancellationToken.None);
            NotifyKeyState();
        }
        catch (VaultException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    /// <summary>Asks the shell to open the vault dialog (create or unlock).</summary>
    [RelayCommand]
    private void OpenVault() => VaultRequested?.Invoke(this, EventArgs.Empty);

    private bool CanSaveKey() => KeyText.Trim().Length > 0 && _vault.State == VaultState.Unlocked;

    private async Task PersistAsync(AiSettings settings)
    {
        await _store.SaveAsync(settings, CancellationToken.None);
        _loaded = settings;
        await _service.ReloadSettingsAsync(CancellationToken.None);
        OnPropertyChanged(nameof(IsEnabled));
    }

    private void NotifyKeyState()
    {
        OnPropertyChanged(nameof(KeyRequired));
        OnPropertyChanged(nameof(HasStoredKey));
        OnPropertyChanged(nameof(KeyBlockedText));
        SaveKeyCommand.NotifyCanExecuteChanged();
    }

    private bool CanCall() => !IsBusy;

    private async Task CallAsync(Func<AiSettings, Task> call, Func<AiProviderException, string> describe)
    {
        var draft = BuildDraft();
        if (Errors.Count > 0)
        {
            TestResult = string.Join(' ', Errors);
            return;
        }

        var host = new Uri(draft.EffectiveBaseUrl).Host;
        if (_confirmedHost != host)
        {
            if (!await _dialogs.ConfirmAsync(Strings.AiSettingsContactTitle(host), Strings.AiSettingsContactMessage))
            {
                return;
            }

            _confirmedHost = host;
        }

        IsBusy = true;
        try
        {
            await call(draft);
        }
        catch (AiProviderException ex)
        {
            TestResult = describe(ex);
        }
        catch (OperationCanceledException)
        {
            // The user cancelled: nothing to report.
        }
        finally
        {
            IsBusy = false;
        }
    }

    private string? EffectiveKey(AiSettings draft) =>
        !string.IsNullOrWhiteSpace(KeyText) ? KeyText : _keys.TryGet(draft.Provider, out var stored) ? stored : null;

    private static string Describe(AiProviderException ex) => ex.Kind switch
    {
        AiErrorKind.Unauthorized or AiErrorKind.Forbidden => Strings.AiSettingsKeyRefused,
        AiErrorKind.Network => Strings.AiSettingsUnreachable,
        AiErrorKind.Timeout => Strings.AiSettingsTimedOut,
        _ => ex.Message,
    };

    private void Revalidate()
    {
        if (_applying)
        {
            return;
        }

        List<string> errors = [.. AiSettingsValidator.Validate(BuildDraft())];
        if (!TryParsePrice(InputPrice, out _) || !TryParsePrice(OutputPrice, out _))
        {
            errors.Add(Strings.AiSettingsPriceInvalid);
        }

        Errors = errors;
    }

    private AiSettings BuildDraft()
    {
        var url = BaseUrl.Trim();
        return _loaded with
        {
            Provider = Provider,
            BaseUrl = url.Length == 0 ? null : url,
            Model = Model.Trim(),
            MaxOutputTokens = MaxOutputTokens,
            ResponseExcerptBytes = ResponseExcerptKilobytes * 1024,
            PreviewEachMessage = PreviewEachMessage,
            InputPricePerMillion = TryParsePrice(InputPrice, out var i) ? i : null,
            OutputPricePerMillion = TryParsePrice(OutputPrice, out var o) ? o : null,
        };
    }

    private static string FormatPrice(decimal? price) => price?.ToString(CultureInfo.CurrentCulture) ?? "";

    private static bool TryParsePrice(string text, out decimal? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var d)
            || decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out d))
        {
            value = d;
            return true;
        }

        return false;
    }
}
