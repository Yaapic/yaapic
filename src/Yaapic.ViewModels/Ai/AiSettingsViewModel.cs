using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Ai;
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

    /// <summary>Creates the view model.</summary>
    /// <param name="service">The assistant service.</param>
    /// <param name="store">The settings store.</param>
    /// <param name="keys">The API key store.</param>
    /// <param name="dialogs">The dialog service.</param>
    public AiSettingsViewModel(AiAssistantService service, IAiSettingsStore store, AiKeyStore keys, IDialogService dialogs)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(dialogs);
        (_service, _store, _keys, _dialogs) = (service, store, keys, dialogs);
    }

    /// <summary>Gets the provider presets, "Custom" last.</summary>
    public IReadOnlyList<AiProviderPreset> Presets => AiProviderDefaults.Presets;

    /// <summary>Gets the model ids found by <see cref="LoadModelsCommand"/>.</summary>
    public ObservableCollection<string> Models { get; } = [];

    /// <summary>Gets or sets the API key typed in the dialog, used instead of the stored one for the provider calls (set by the key field).</summary>
    public string? ApiKey { get; set; }

    /// <summary>Gets a value indicating whether the draft can be saved.</summary>
    public bool CanSave => Errors.Count == 0 && !IsBusy;

    /// <summary>Fills the draft from the store. It makes no network call.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>A task completing when the draft is filled.</returns>
    public async Task LoadAsync(CancellationToken ct)
    {
        _loaded = await _store.LoadAsync(ct);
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
            await _store.SaveAsync(BuildDraft(), CancellationToken.None);
            await _service.ReloadSettingsAsync(CancellationToken.None);
        }
        catch (StorageException ex)
        {
            ErrorMessage = ex.Message;
        }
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
        !string.IsNullOrWhiteSpace(ApiKey) ? ApiKey : _keys.TryGet(draft.Provider, out var stored) ? stored : null;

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
