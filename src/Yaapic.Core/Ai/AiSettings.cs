using Yaapic.Core.Secrets;
using Yaapic.Localization;

namespace Yaapic.Core.Ai;

/// <summary>The per-user, per-workspace AI assistant settings (ADR 0036).</summary>
public sealed record AiSettings
{
    /// <summary>The consent version the app currently asks for.</summary>
    public const int CurrentConsentVersion = 1;

    /// <summary>Gets the settings of a workspace that never opted in: everything off.</summary>
    public static AiSettings Default { get; } = new();

    /// <summary>Gets whether the user turned the assistant on.</summary>
    public bool Enabled { get; init; }

    /// <summary>Gets the consent version the user accepted, 0 when never.</summary>
    public int ConsentVersion { get; init; }

    /// <summary>Gets when the consent was given, or <see langword="null"/>.</summary>
    public DateTimeOffset? ConsentedAt { get; init; }

    /// <summary>Gets the provider kind.</summary>
    public AiProviderKind Provider { get; init; } = AiProviderKind.Anthropic;

    /// <summary>Gets the base URL, or <see langword="null"/> to use the provider default.</summary>
    public string? BaseUrl { get; init; }

    /// <summary>Gets the model id; empty until chosen.</summary>
    public string Model { get; init; } = "";

    /// <summary>Gets the maximum number of output tokens (256 to 64000).</summary>
    public int MaxOutputTokens { get; init; } = 4096;

    /// <summary>Gets how many bytes of a response body are sent (0 to 65536).</summary>
    public int ResponseExcerptBytes { get; init; } = 8192;

    /// <summary>Gets whether every message is previewed before sending.</summary>
    public bool PreviewEachMessage { get; init; } = true;

    /// <summary>Gets the user-entered input price per million tokens, or <see langword="null"/>.</summary>
    public decimal? InputPricePerMillion { get; init; }

    /// <summary>Gets the user-entered output price per million tokens, or <see langword="null"/>.</summary>
    public decimal? OutputPricePerMillion { get; init; }

    /// <summary>Gets the base URL in effect: the set one, or the default of the provider.</summary>
    public string EffectiveBaseUrl => string.IsNullOrWhiteSpace(BaseUrl) ? AiProviderDefaults.BaseUrl(Provider) : BaseUrl;

    /// <summary>Gets whether the effective base URL points at the local machine.</summary>
    public bool IsLoopback =>
        Uri.TryCreate(EffectiveBaseUrl, UriKind.Absolute, out var uri) && uri.IsLoopback;
}

/// <summary>A provider preset offered in the settings.</summary>
/// <param name="Name">The display name.</param>
/// <param name="Kind">The provider kind.</param>
/// <param name="BaseUrl">The preset base URL, empty for a custom one.</param>
public sealed record AiProviderPreset(string Name, AiProviderKind Kind, string BaseUrl);

/// <summary>Default base URLs and presets.</summary>
public static class AiProviderDefaults
{
    /// <summary>Gets the presets, in display order.</summary>
    public static IReadOnlyList<AiProviderPreset> Presets { get; } =
    [
        new("Anthropic", AiProviderKind.Anthropic, "https://api.anthropic.com"),
        new("OpenAI", AiProviderKind.OpenAiCompatible, "https://api.openai.com/v1"),
        new("Ollama", AiProviderKind.OpenAiCompatible, "http://localhost:11434/v1"),
        new("LM Studio", AiProviderKind.OpenAiCompatible, "http://localhost:1234/v1"),
        new("Custom", AiProviderKind.OpenAiCompatible, ""),
    ];

    /// <summary>Gets the default base URL of a provider kind.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The URL.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not defined.</exception>
    public static string BaseUrl(AiProviderKind kind) => kind switch
    {
        AiProviderKind.Anthropic => "https://api.anthropic.com",
        AiProviderKind.OpenAiCompatible => "https://api.openai.com/v1",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}

/// <summary>Validates <see cref="AiSettings"/>.</summary>
public static class AiSettingsValidator
{
    /// <summary>Validates settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The localized error messages; empty when valid.</returns>
    public static IReadOnlyList<string> Validate(AiSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        List<string> errors = [];
        if (!Uri.TryCreate(settings.EffectiveBaseUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            errors.Add(Strings.AiSettingsBaseUrlInvalid);
        }
        else if (uri.Scheme == Uri.UriSchemeHttp && !uri.IsLoopback)
        {
            errors.Add(Strings.AiSettingsUseHttps);
        }

        if (settings.MaxOutputTokens is < 256 or > 64000)
        {
            errors.Add(Strings.AiSettingsMaxOutputTokensRange);
        }

        if (settings.ResponseExcerptBytes is < 0 or > 65536)
        {
            errors.Add(Strings.AiSettingsExcerptRange);
        }

        if (settings.InputPricePerMillion < 0 || settings.OutputPricePerMillion < 0)
        {
            errors.Add(Strings.AiSettingsPriceNegative);
        }

        if (settings.Enabled && string.IsNullOrWhiteSpace(settings.Model))
        {
            errors.Add(Strings.AiSettingsChooseModel);
        }

        return errors;
    }
}

/// <summary>Persists <see cref="AiSettings"/>.</summary>
public interface IAiSettingsStore
{
    /// <summary>Loads the settings.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The saved settings, or <see cref="AiSettings.Default"/> when missing, unreadable or of an unknown version; never throws for those cases.</returns>
    Task<AiSettings> LoadAsync(CancellationToken ct);

    /// <summary>Saves the settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <exception cref="Yaapic.Core.Storage.StorageException">The store cannot be written.</exception>
    Task SaveAsync(AiSettings settings, CancellationToken ct);
}

/// <summary>Why the assistant can or cannot be used.</summary>
public enum AiReadinessState
{
    /// <summary>The assistant is turned off.</summary>
    Off,

    /// <summary>The user has not accepted the current consent.</summary>
    NeedsConsent,

    /// <summary>No model is chosen.</summary>
    NeedsModel,

    /// <summary>The provider needs an API key and none is stored.</summary>
    NeedsKey,

    /// <summary>The vault is not unlocked.</summary>
    VaultLocked,

    /// <summary>The settings are invalid.</summary>
    Invalid,

    /// <summary>The assistant can be used.</summary>
    Ready,
}

/// <summary>The single rule gating every provider call.</summary>
public static class AiReadiness
{
    /// <summary>Evaluates readiness; the first failing rule wins.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="keyRequired">Whether the provider needs a key.</param>
    /// <param name="hasKey">Whether a key is stored.</param>
    /// <param name="vault">The vault state.</param>
    /// <returns>The state.</returns>
    public static AiReadinessState Evaluate(AiSettings settings, bool keyRequired, bool hasKey, VaultState vault)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Enabled)
        {
            return AiReadinessState.Off;
        }

        if (settings.ConsentVersion < AiSettings.CurrentConsentVersion)
        {
            return AiReadinessState.NeedsConsent;
        }

        if (string.IsNullOrWhiteSpace(settings.Model))
        {
            return AiReadinessState.NeedsModel;
        }

        if (keyRequired && !hasKey)
        {
            return AiReadinessState.NeedsKey;
        }

        if (vault != VaultState.Unlocked)
        {
            return AiReadinessState.VaultLocked;
        }

        return AiSettingsValidator.Validate(settings).Count > 0 ? AiReadinessState.Invalid : AiReadinessState.Ready;
    }
}
