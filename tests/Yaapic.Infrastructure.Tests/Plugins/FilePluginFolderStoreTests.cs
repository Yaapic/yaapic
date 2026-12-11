using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.State;
using Yaapic.Infrastructure.Plugins;

namespace Yaapic.Infrastructure.Tests.Plugins;

public sealed class FilePluginFolderStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "yaapic-pfs-" + Guid.NewGuid().ToString("N"));

    private string UserRoot => Path.Combine(_dir, "user", "Yaapic", "plugins");

    private string WorkspaceRoot => Path.Combine(_dir, "ws", "plugins");

    private FilePluginFolderStore Store() => new(Path.Combine(_dir, "ws"), Path.Combine(_dir, "user"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static PluginPackage Pkg(string marker = "a") =>
        new([new PluginFile("plugin.yaml", "id: x\n"u8.ToArray()), new PluginFile("src/main.js", System.Text.Encoding.UTF8.GetBytes(marker))]);

    private static void Put(string root, string name, string file = "plugin.yaml", string text = "id: x")
    {
        var path = Path.Combine(root, name, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    [Fact]
    public async Task Lists_user_then_workspace_sorted_and_skips_hidden()
    {
        Put(UserRoot, "b");
        Put(UserRoot, "a");
        Put(UserRoot, ".hidden");
        Put(WorkspaceRoot, "c");
        var list = await Store().ListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["a", "b", "c"], list.Select(f => f.Name));
        Assert.Equal([PluginLocation.User, PluginLocation.User, PluginLocation.Workspace], list.Select(f => f.Location));
        Assert.All(list, f => Assert.NotNull(f.Package));
    }

    [Fact]
    public async Task Nothing_exists_before_an_install()
    {
        Assert.Empty(await Store().ListAsync(TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(UserRoot));
        Assert.False(new FilePluginFolderStore(null, _dir).HasWorkspace);
    }

    [Fact]
    public async Task A_folder_without_manifest_reports_problems()
    {
        Put(UserRoot, "bad", "other.txt");
        var folder = Assert.Single(await Store().ListAsync(TestContext.Current.CancellationToken));
        Assert.Null(folder.Package);
        Assert.NotEmpty(folder.Problems);
    }

    [Fact]
    public async Task An_oversized_folder_is_reported_without_reading_it()
    {
        Put(UserRoot, "big");
        await using (var fs = File.Create(Path.Combine(UserRoot, "big", "huge.bin")))
        {
            fs.SetLength(PluginPackageRules.MaxFileBytes + 1);
        }

        var folder = Assert.Single(await Store().ListAsync(TestContext.Current.CancellationToken));
        Assert.Null(folder.Package);
        Assert.Contains(folder.Problems, p => p.Contains("huge.bin"));
    }

    [Fact]
    public async Task Symlinks_are_skipped_or_reported()
    {
        Put(UserRoot, "real");
        Put(UserRoot, "withlink");
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(UserRoot, "linked"), Path.Combine(UserRoot, "real"));
            File.CreateSymbolicLink(Path.Combine(UserRoot, "withlink", "x.js"), Path.Combine(UserRoot, "real", "plugin.yaml"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return; // Symlinks cannot be created here.
        }

        var list = await Store().ListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["real", "withlink"], list.Select(f => f.Name));
        Assert.Null(list[1].Package);
        Assert.Contains("Symbolic links", list[1].Problems[0]);
    }

    [Fact]
    public async Task Install_new_then_over_an_existing_version()
    {
        var store = Store();
        var ct = TestContext.Current.CancellationToken;
        await store.InstallAsync(PluginLocation.User, "p", Pkg("one"), ct);
        await store.InstallAsync(PluginLocation.User, "p", Pkg("two"), ct);
        var folder = Assert.Single(await store.ListAsync(ct));
        Assert.Equal("two", System.Text.Encoding.UTF8.GetString(folder.Package!.Find("src/main.js")!.Content.Span));
        Assert.Equal(store.PathOf(PluginLocation.User, "p"), folder.Path);
        Assert.Single(Directory.GetFileSystemEntries(UserRoot));
    }

    [Fact]
    public async Task A_failed_install_restores_the_old_folder()
    {
        var store = Store();
        var ct = TestContext.Current.CancellationToken;
        await store.InstallAsync(PluginLocation.Workspace, "p", Pkg("old"), ct);
        store.AfterOldMoved = () => throw new IOException("boom");
        await Assert.ThrowsAsync<IOException>(() => store.InstallAsync(PluginLocation.Workspace, "p", Pkg("new"), ct));
        store.AfterOldMoved = null;
        var folder = Assert.Single(await store.ListAsync(ct));
        Assert.Equal("old", System.Text.Encoding.UTF8.GetString(folder.Package!.Find("src/main.js")!.Content.Span));
        Assert.Single(Directory.GetFileSystemEntries(WorkspaceRoot));
    }

    [Fact]
    public async Task A_failure_while_writing_leaves_no_temporary_folder()
    {
        var store = Store();
        var ct = TestContext.Current.CancellationToken;
        var broken = new PluginPackage([new PluginFile("plugin.yaml", new byte[1]), new PluginFile("plugin.yaml/x", new byte[1])]);
        await Assert.ThrowsAnyAsync<Exception>(() => store.InstallAsync(PluginLocation.User, "p", broken, ct));
        Assert.Empty(Directory.GetFileSystemEntries(UserRoot));
    }

    [Fact]
    public async Task Remove_deletes_and_tolerates_a_missing_folder()
    {
        var store = Store();
        var ct = TestContext.Current.CancellationToken;
        await store.InstallAsync(PluginLocation.User, "p", Pkg(), ct);
        await store.RemoveAsync(PluginLocation.User, "p", ct);
        await store.RemoveAsync(PluginLocation.User, "p", ct);
        Assert.Empty(await store.ListAsync(ct));
    }

    [Fact]
    public void An_unsafe_id_is_refused() =>
        Assert.Throws<ArgumentException>(() => Store().PathOf(PluginLocation.User, "../x"));
}
