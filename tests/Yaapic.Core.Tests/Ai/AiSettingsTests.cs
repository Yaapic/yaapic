using Yaapic.Core.Ai;
using Yaapic.Core.Secrets;

namespace Yaapic.Core.Tests.Ai;

public class AiSettingsTests
{
    private static AiSettings Ok => AiSettings.Default with
    {
        Enabled = true,
        ConsentVersion = 1,
        Model = "m",
    };

    [Fact]
    public void Defaults_are_off()
    {
        var s = AiSettings.Default;
        Assert.False(s.Enabled);
        Assert.Equal(0, s.ConsentVersion);
        Assert.Equal(4096, s.MaxOutputTokens);
        Assert.Equal(8192, s.ResponseExcerptBytes);
        Assert.True(s.PreviewEachMessage);
        Assert.Equal("https://api.anthropic.com", s.EffectiveBaseUrl);
        Assert.Empty(AiSettingsValidator.Validate(s));
    }

    [Theory]
    [InlineData("https://example.com/v1", true)]
    [InlineData("http://localhost:11434/v1", true)]
    [InlineData("http://127.0.0.1", true)]
    [InlineData("http://[::1]", true)]
    [InlineData("http://example.com", false)]
    [InlineData("/relative", false)]
    public void Base_url_rules(string url, bool valid) =>
        Assert.Equal(valid, AiSettingsValidator.Validate(Ok with { BaseUrl = url }).Count == 0);

    [Fact]
    public void Numbers_and_prices_are_range_checked()
    {
        Assert.Single(AiSettingsValidator.Validate(Ok with { MaxOutputTokens = 255 }));
        Assert.Single(AiSettingsValidator.Validate(Ok with { MaxOutputTokens = 64001 }));
        Assert.Single(AiSettingsValidator.Validate(Ok with { ResponseExcerptBytes = -1 }));
        Assert.Single(AiSettingsValidator.Validate(Ok with { ResponseExcerptBytes = 65537 }));
        Assert.Single(AiSettingsValidator.Validate(Ok with { InputPricePerMillion = -1m }));
        Assert.Single(AiSettingsValidator.Validate(Ok with { OutputPricePerMillion = -1m }));
        Assert.Empty(AiSettingsValidator.Validate(Ok with { InputPricePerMillion = 0m, ResponseExcerptBytes = 0 }));
        Assert.Single(AiSettingsValidator.Validate(Ok with { Model = " " }));
    }

    [Fact]
    public void Loopback_follows_the_effective_url()
    {
        Assert.False(Ok.IsLoopback);
        Assert.True((Ok with { BaseUrl = "http://localhost:1234/v1" }).IsLoopback);
    }

    [Fact]
    public void Evaluate_returns_each_state_in_order()
    {
        const VaultState u = VaultState.Unlocked;
        Assert.Equal(AiReadinessState.Off, AiReadiness.Evaluate(AiSettings.Default, true, false, VaultState.Locked));
        Assert.Equal(AiReadinessState.NeedsConsent, AiReadiness.Evaluate(Ok with { ConsentVersion = 0 }, true, false, VaultState.Locked));
        Assert.Equal(AiReadinessState.NeedsModel, AiReadiness.Evaluate(Ok with { Model = "" }, true, false, VaultState.Locked));
        Assert.Equal(AiReadinessState.NeedsKey, AiReadiness.Evaluate(Ok, true, false, VaultState.Locked));
        Assert.Equal(AiReadinessState.VaultLocked, AiReadiness.Evaluate(Ok, true, true, VaultState.Locked));
        Assert.Equal(AiReadinessState.Invalid, AiReadiness.Evaluate(Ok with { MaxOutputTokens = 1 }, true, true, u));
        Assert.Equal(AiReadinessState.Ready, AiReadiness.Evaluate(Ok, true, true, u));
        Assert.Equal(AiReadinessState.Ready, AiReadiness.Evaluate(Ok with { Provider = AiProviderKind.OpenAiCompatible, BaseUrl = "http://localhost:11434/v1" }, false, false, u));
    }
}
