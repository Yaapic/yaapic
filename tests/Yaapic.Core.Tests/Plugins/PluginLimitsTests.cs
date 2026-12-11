using Yaapic.Core.Plugins.Runtime;
using Yaapic.Domain.Scripting;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Plugins;

public sealed class PluginLimitsTests
{
    [Theory]
    [InlineData(PluginCallKind.CodeGenerator, 2, 64, 0, 1024 * 1024)]
    [InlineData(PluginCallKind.Sniff, 1, 64, 0, 1024)]
    [InlineData(PluginCallKind.Import, 15, 128, 0, 20 * 1024 * 1024)]
    [InlineData(PluginCallKind.Export, 15, 128, 0, 20 * 1024 * 1024)]
    [InlineData(PluginCallKind.Auth, 10, 64, 10, 64 * 1024)]
    public void For_matches_the_adr_table(PluginCallKind kind, int seconds, int mib, int http, int resultBytes)
    {
        var limits = PluginLimits.For(kind);

        Assert.Equal(TimeSpan.FromSeconds(seconds), limits.Timeout);
        Assert.Equal(mib * 1024L * 1024, limits.MemoryLimitBytes);
        Assert.Equal(http, limits.MaxHttpCalls);
        Assert.Equal(resultBytes, limits.MaxResultBytes);
        Assert.Equal(200, limits.MaxConsoleEntries);
        Assert.Equal(8192, limits.MaxConsoleEntryLength);
    }

    [Fact]
    public void For_rejects_an_undefined_kind() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PluginLimits.For((PluginCallKind)99));

    [Fact]
    public void Limits_are_compared_by_value() =>
        Assert.Equal(PluginLimits.For(PluginCallKind.Auth), PluginLimits.For(PluginCallKind.Auth));

    [Fact]
    public void Result_success_follows_the_status()
    {
        Assert.True(new PluginCallResult(PluginCallStatus.Succeeded, "1", null, [], TimeSpan.Zero).IsSuccess);
        Assert.False(new PluginCallResult(PluginCallStatus.TimedOut, null, "x", [], TimeSpan.Zero).IsSuccess);
    }

    [Fact]
    public async Task Fake_runtime_records_calls_and_scripts_results()
    {
        var fake = new FakePluginRuntime().Returns("generate", "\"ok\"");
        var call = new PluginCall("p", "1.0.0", ScriptLanguage.JavaScript, "main.js", "", "generate", "{}",
            PluginCallKind.CodeGenerator, PluginLimits.For(PluginCallKind.CodeGenerator), null!);

        var ok = await fake.CallAsync(call, CancellationToken.None);
        var missing = await fake.CallAsync(call with { Function = "other" }, CancellationToken.None);

        Assert.Equal("\"ok\"", ok.ResultJson);
        Assert.Equal(PluginCallStatus.Failed, missing.Status);
        Assert.Equal(2, fake.Calls.Count);
        await Assert.ThrowsAsync<ArgumentNullException>(() => fake.CallAsync(null!, CancellationToken.None));
    }
}
