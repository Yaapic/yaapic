using System.Text.Json;
using System.Text.Json.Serialization;
using Yaapic.Core.Ai;
using Yaapic.Core.Storage;
using Yaapic.Infrastructure.Storage;

namespace Yaapic.Infrastructure.Ai;

/// <summary>Stores the AI settings in <c>&lt;workspace&gt;/.yaapic/ai.json</c>; it never holds a key or a secret (ADR 0036).</summary>
/// <param name="workspaceRoot">The workspace root directory.</param>
public sealed class FileAiSettingsStore(string workspaceRoot) : IAiSettingsStore
{
    private const int FileVersion = 1;

    private readonly string _path = Path.Combine(workspaceRoot, ".yaapic", "ai.json");

    /// <inheritdoc />
    public async Task<AiSettings> LoadAsync(CancellationToken ct)
    {
        try
        {
            if (!File.Exists(_path))
            {
                return AiSettings.Default;
            }

            var dto = JsonSerializer.Deserialize(await File.ReadAllTextAsync(_path, ct), AiSettingsJsonContext.Default.AiSettingsDto);
            if (dto is null || dto.Version != FileVersion || !AiProviderIds.TryParse(dto.Provider, out var provider))
            {
                return AiSettings.Default;
            }

            var defaults = AiSettings.Default;
            return new AiSettings
            {
                Enabled = dto.Enabled ?? defaults.Enabled,
                ConsentVersion = dto.ConsentVersion ?? defaults.ConsentVersion,
                ConsentedAt = dto.ConsentedAt,
                Provider = provider,
                BaseUrl = dto.BaseUrl,
                Model = dto.Model ?? defaults.Model,
                MaxOutputTokens = dto.MaxOutputTokens ?? defaults.MaxOutputTokens,
                ResponseExcerptBytes = dto.ResponseExcerptBytes ?? defaults.ResponseExcerptBytes,
                PreviewEachMessage = dto.PreviewEachMessage ?? defaults.PreviewEachMessage,
                InputPricePerMillion = dto.InputPricePerMillion,
                OutputPricePerMillion = dto.OutputPricePerMillion,
            };
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return AiSettings.Default;
        }
    }

    /// <inheritdoc />
    public async Task SaveAsync(AiSettings settings, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var dto = new AiSettingsDto
        {
            Version = FileVersion,
            Enabled = settings.Enabled,
            ConsentVersion = settings.ConsentVersion,
            ConsentedAt = settings.ConsentedAt,
            Provider = AiProviderIds.Id(settings.Provider),
            BaseUrl = settings.BaseUrl,
            Model = settings.Model,
            MaxOutputTokens = settings.MaxOutputTokens,
            ResponseExcerptBytes = settings.ResponseExcerptBytes,
            PreviewEachMessage = settings.PreviewEachMessage,
            InputPricePerMillion = settings.InputPricePerMillion,
            OutputPricePerMillion = settings.OutputPricePerMillion,
        };
        try
        {
            await WorkspaceFiles.WriteAtomicAsync(_path, JsonSerializer.Serialize(dto, AiSettingsJsonContext.Default.AiSettingsDto) + "\n", ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new StorageException($"Cannot write the AI settings: {ex.Message}", ex);
        }
    }
}

internal sealed class AiSettingsDto
{
    public int Version { get; set; }

    public bool? Enabled { get; set; }

    public int? ConsentVersion { get; set; }

    public DateTimeOffset? ConsentedAt { get; set; }

    public string? Provider { get; set; }

    public string? BaseUrl { get; set; }

    public string? Model { get; set; }

    public int? MaxOutputTokens { get; set; }

    public int? ResponseExcerptBytes { get; set; }

    public bool? PreviewEachMessage { get; set; }

    public decimal? InputPricePerMillion { get; set; }

    public decimal? OutputPricePerMillion { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AiSettingsDto))]
internal partial class AiSettingsJsonContext : JsonSerializerContext;
