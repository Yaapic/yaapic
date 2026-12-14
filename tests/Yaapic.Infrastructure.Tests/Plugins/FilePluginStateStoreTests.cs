using Yaapic.Core.Plugins.State;
using Yaapic.Infrastructure.Plugins;

namespace Yaapic.Infrastructure.Tests.Plugins;

public sealed class FilePluginStateStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "yaapic-plg-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_dir, "Yaapic", "plugins.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static PluginApproval Approval(string key, bool enabled = true) =>
        new(key, "1.2.0", "sha256:abc", ["api.example.com", "*.cdn.example.com"], enabled, new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));

    private async Task WriteRawAsync(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        await File.WriteAllTextAsync(FilePath, json, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Approvals_round_trip()
    {
        var ct = TestContext.Current.CancellationToken;
        var approvals = new[] { Approval("user/a"), Approval("workspace/w/b", enabled: false) };

        await new FilePluginStateStore(_dir).SaveAsync(approvals, ct);
        var loaded = await new FilePluginStateStore(_dir).LoadAsync(ct);

        Assert.Equal(2, loaded.Count);
        Assert.Equal(approvals[0].Key, loaded[0].Key);
        Assert.Equal(approvals[0].ApprovedAt, loaded[0].ApprovedAt);
        Assert.Equal(approvals[0].GrantedNetwork, loaded[0].GrantedNetwork);
        Assert.False(loaded[1].Enabled);
    }

    [Fact]
    public async Task A_missing_file_gives_an_empty_list() =>
        Assert.Empty(await new FilePluginStateStore(_dir).LoadAsync(TestContext.Current.CancellationToken));

    [Fact]
    public async Task A_corrupt_file_gives_an_empty_list()
    {
        await WriteRawAsync("{ not json");

        Assert.Empty(await new FilePluginStateStore(_dir).LoadAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Another_version_gives_an_empty_list()
    {
        await WriteRawAsync("""{ "version": 2, "plugins": [ { "key": "user/a", "version": "1", "contentHash": "h", "enabled": true } ] }""");

        Assert.Empty(await new FilePluginStateStore(_dir).LoadAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Entries_are_written_sorted_by_key_and_no_temp_file_remains()
    {
        var ct = TestContext.Current.CancellationToken;

        await new FilePluginStateStore(_dir).SaveAsync([Approval("user/z"), Approval("user/a")], ct);

        var text = await File.ReadAllTextAsync(FilePath, ct);
        Assert.True(text.IndexOf("user/a", StringComparison.Ordinal) < text.IndexOf("user/z", StringComparison.Ordinal));
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public async Task The_file_is_user_only_on_unix()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Unix file modes only.");
            return;
        }

        await new FilePluginStateStore(_dir).SaveAsync([Approval("user/a")], TestContext.Current.CancellationToken);

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(FilePath));
    }
}
