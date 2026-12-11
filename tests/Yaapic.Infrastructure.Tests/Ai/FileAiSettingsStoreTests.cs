using Yaapic.Core.Ai;
using Yaapic.Infrastructure.Ai;

namespace Yaapic.Infrastructure.Tests.Ai;

public sealed class FileAiSettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "yaapic-ai-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private string AiFile => Path.Combine(_dir, ".yaapic", "ai.json");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task WriteRaw(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(AiFile)!);
        await File.WriteAllTextAsync(AiFile, json, Ct);
    }

    [Fact]
    public async Task Every_field_round_trips()
    {
        var settings = new AiSettings
        {
            Enabled = true,
            ConsentVersion = 1,
            ConsentedAt = new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.FromHours(1)),
            Provider = AiProviderKind.OpenAiCompatible,
            BaseUrl = "http://localhost:11434/v1",
            Model = "llama3",
            MaxOutputTokens = 2048,
            ResponseExcerptBytes = 1024,
            PreviewEachMessage = false,
            InputPricePerMillion = 1.5m,
            OutputPricePerMillion = 7.25m,
        };

        await new FileAiSettingsStore(_dir).SaveAsync(settings, Ct);

        Assert.Equal(settings, await new FileAiSettingsStore(_dir).LoadAsync(Ct));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(AiFile)!, "*.tmp"));
        var json = await File.ReadAllTextAsync(AiFile, Ct);
        Assert.Contains("\"version\": 1", json);
        Assert.Contains("\"provider\": \"openai-compatible\"", json);
        Assert.DoesNotContain("key", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Missing_file_reads_as_default() =>
        Assert.Equal(AiSettings.Default, await new FileAiSettingsStore(_dir).LoadAsync(Ct));

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "version": 2, "enabled": true, "provider": "anthropic" }""")]
    [InlineData("""{ "version": 1, "enabled": true, "provider": "mystery" }""")]
    public async Task Unreadable_content_reads_as_default(string json)
    {
        await WriteRaw(json);

        Assert.Equal(AiSettings.Default, await new FileAiSettingsStore(_dir).LoadAsync(Ct));
    }

    [Fact]
    public async Task Out_of_range_values_are_kept()
    {
        await WriteRaw("""{ "version": 1, "provider": "anthropic", "maxOutputTokens": 5 }""");

        Assert.Equal(5, (await new FileAiSettingsStore(_dir).LoadAsync(Ct)).MaxOutputTokens);
    }
}
