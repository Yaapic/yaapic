using Yaapic.Core.Ai;
using Yaapic.TestDoubles;
using Yaapic.TestDoubles.Ai;
using Yaapic.ViewModels.Ai;

namespace Yaapic.ViewModels.Tests.Ai;

public sealed class AiSettingsViewModelTests
{
    private readonly FakeAiProvider _fake = new();
    private readonly InMemoryAiSettingsStore _store = new();
    private readonly InMemorySecretVault _vault = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly FakeAiProviderFactory _factory;
    private readonly AiSettingsViewModel _vm;

    public AiSettingsViewModelTests()
    {
        _vault.Arrange(Yaapic.Core.Secrets.VaultState.Unlocked);
        _factory = new FakeAiProviderFactory(_fake);
        var keys = new AiKeyStore(_vault);
        var service = new AiAssistantService(_store, keys, _vault, _factory, TimeProvider.System);
        _vm = new AiSettingsViewModel(service, _store, keys, _dialogs);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task LoadAsync(AiSettings? settings = null)
    {
        _store.Settings = settings ?? AiSettings.Default;
        await _vm.LoadAsync(Ct);
    }

    [Fact]
    public async Task Load_and_save_round_trip_keeps_enabled_and_consent()
    {
        await LoadAsync(AiSettings.Default with { Enabled = true, ConsentVersion = 1, Model = "m", MaxOutputTokens = 1000, ResponseExcerptBytes = 4096 });
        Assert.Equal("m", _vm.Model);
        Assert.Equal(4, _vm.ResponseExcerptKilobytes);

        _vm.Model = "other";
        _vm.ResponseExcerptKilobytes = 2;
        _vm.InputPrice = "3.5";
        await _vm.SaveCommand.ExecuteAsync(null);

        var saved = _store.Settings;
        Assert.True(saved.Enabled);
        Assert.Equal(1, saved.ConsentVersion);
        Assert.Equal("other", saved.Model);
        Assert.Equal(2048, saved.ResponseExcerptBytes);
        Assert.Equal(3.5m, saved.InputPricePerMillion);
        Assert.Null(saved.OutputPricePerMillion);
    }

    [Fact]
    public async Task Picking_a_preset_sets_provider_and_url_and_editing_the_url_selects_custom()
    {
        await LoadAsync();
        var ollama = _vm.Presets.Single(p => p.Name == "Ollama");
        _vm.SelectedPreset = ollama;
        Assert.Equal(AiProviderKind.OpenAiCompatible, _vm.Provider);
        Assert.Equal("http://localhost:11434/v1", _vm.BaseUrl);

        _vm.BaseUrl = "http://localhost:9999/v1";
        Assert.Equal("Custom", _vm.SelectedPreset?.Name);
        Assert.Equal(AiProviderKind.OpenAiCompatible, _vm.Provider);
    }

    [Fact]
    public async Task Validation_errors_block_save_and_http_to_a_remote_host_is_refused()
    {
        await LoadAsync();
        Assert.True(_vm.CanSave);

        _vm.BaseUrl = "http://example.com";
        Assert.False(_vm.CanSave);
        Assert.NotEmpty(_vm.Errors);
        Assert.False(_vm.SaveCommand.CanExecute(null));

        _vm.BaseUrl = "https://example.com";
        _vm.MaxOutputTokens = 10;
        Assert.False(_vm.CanSave);

        _vm.MaxOutputTokens = 1024;
        _vm.InputPrice = "abc";
        Assert.False(_vm.CanSave);
        _vm.InputPrice = "";
        Assert.True(_vm.CanSave);
    }

    [Fact]
    public async Task Load_models_fills_the_list_with_the_typed_key()
    {
        await LoadAsync();
        _fake.Models.AddRange(["a", "b"]);
        _vm.ApiKey = "sk-typed";

        await _vm.LoadModelsCommand.ExecuteAsync(null);

        Assert.Equal(["a", "b"], _vm.Models);
        Assert.Equal("sk-typed", _factory.Calls.Single().ApiKey);
        Assert.Single(_dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task Test_connection_reports_success()
    {
        await LoadAsync(AiSettings.Default with { Model = "m" });
        _fake.Enqueue([new AiTextDelta("pong"), new AiCompleted(AiStopReason.EndTurn)]);

        await _vm.TestConnectionCommand.ExecuteAsync(null);

        Assert.Equal("Connected: m answered.", _vm.TestResult);
        Assert.False(_vm.IsBusy);
    }

    [Theory]
    [InlineData(AiErrorKind.Unauthorized, "The provider refused the key.")]
    [InlineData(AiErrorKind.Network, "Connection failed: The provider cannot be reached.")]
    [InlineData(AiErrorKind.RateLimited, "Connection failed: slow down")]
    public async Task Test_connection_reports_each_error_kind(AiErrorKind kind, string expected)
    {
        await LoadAsync();
        _fake.EnqueueError(new AiProviderException(kind, "slow down"));

        await _vm.TestConnectionCommand.ExecuteAsync(null);

        Assert.EndsWith(expected, _vm.TestResult);
    }

    [Fact]
    public async Task Declining_the_confirmation_makes_no_call_and_a_yes_is_asked_once_per_host()
    {
        await LoadAsync();
        _dialogs.ConfirmAnswer = false;
        await _vm.LoadModelsCommand.ExecuteAsync(null);
        Assert.Empty(_factory.Calls);

        _dialogs.ConfirmAnswer = true;
        await _vm.LoadModelsCommand.ExecuteAsync(null);
        await _vm.LoadModelsCommand.ExecuteAsync(null);
        Assert.Equal(2, _factory.Calls.Count);
        Assert.Equal(2, _dialogs.ConfirmMessages.Count);
    }

    [Fact]
    public async Task Opening_and_editing_make_no_provider_call()
    {
        await LoadAsync();
        _vm.SelectedPreset = _vm.Presets[1];
        _vm.Model = "x";
        _vm.BaseUrl = "https://example.org";

        Assert.Empty(_factory.Calls);
        Assert.Equal(0, _fake.CallCount);
    }
}
