using Yaapic.Core.Plugins.Packages;

namespace Yaapic.Core.Tests.Plugins;

public class PluginPackageRulesTests
{
    [Theory]
    [InlineData("a/../b.js")]
    [InlineData("../b.js")]
    [InlineData("a/./b.js")]
    [InlineData("a//b.js")]
    [InlineData("")]
    [InlineData("/a.js")]
    [InlineData("C:/a.js")]
    [InlineData("c:a.js")]
    [InlineData("a\b.js")]
    [InlineData("a:b.js")]
    [InlineData("a*b.js")]
    [InlineData("a?b.js")]
    [InlineData("a\"b.js")]
    [InlineData("a<b.js")]
    [InlineData("a>b.js")]
    [InlineData("a|b.js")]
    [InlineData("a\tb.js")]
    [InlineData("a\u0000b.js")]
    [InlineData("CON")]
    [InlineData("a/nul.txt")]
    [InlineData("COM1")]
    [InlineData("LPT9.js")]
    [InlineData("prn.tar.gz")]
    public void Unsafe_paths_are_refused(string path)
    {
        Assert.False(PluginPackageRules.IsSafePath(path, out var error));
        Assert.StartsWith("Unsafe path in the plugin:", error);
    }

    [Fact]
    public void Long_segment_and_long_path_are_refused()
    {
        Assert.True(PluginPackageRules.IsSafePath(new string((char)97, 100), out _));
        Assert.False(PluginPackageRules.IsSafePath(new string((char)97, 101), out _));
        var path260 = string.Join("/", Enumerable.Repeat(new string((char)97, 51), 5)) + "/ab"; // 5*51 + 5 + 2 = 262
        Assert.False(PluginPackageRules.IsSafePath(path260, out _));
        var ok = string.Join("/", Enumerable.Repeat(new string((char)97, 51), 5)); // 259
        Assert.True(PluginPackageRules.IsSafePath(ok + "b", out _)); // 260
        Assert.False(PluginPackageRules.IsSafePath(ok + "bc", out _));
    }

    [Theory]
    [InlineData("plugin.yaml")]
    [InlineData("src/lib/main.js")]
    [InlineData("a b/c-d_e.lua")]
    [InlineData("console.js")]
    [InlineData("com10.js")]
    public void Safe_paths_are_accepted(string path)
    {
        Assert.True(PluginPackageRules.IsSafePath(path, out var error), error);
    }

    private static (string, long)[] Valid(params string[] extra) =>
        [("plugin.yaml", 10), .. extra.Select(p => (p, 1L))];

    [Fact]
    public void A_valid_package_has_no_problem() => Assert.Empty(PluginPackageRules.Check(Valid("src/a.js")));

    [Fact]
    public void Paths_differing_by_case_are_reported()
    {
        var problems = PluginPackageRules.Check(Valid("A.js", "a.js"));
        Assert.Equal(["Two files differ only by case: A.js and a.js."], problems);
    }

    [Fact]
    public void File_count_limit()
    {
        var atLimit = Enumerable.Range(0, 199).Select(i => ($"f{i}.js", 1L)).Prepend(("plugin.yaml", 1L)).ToList();
        Assert.Empty(PluginPackageRules.Check(atLimit));
        atLimit.Add(("extra.js", 1));
        Assert.Equal(["The plugin has more than 200 files."], PluginPackageRules.Check(atLimit));
    }

    [Fact]
    public void File_size_limit()
    {
        Assert.Empty(PluginPackageRules.Check([("plugin.yaml", 1), ("a.js", PluginPackageRules.MaxFileBytes)]));
        Assert.Equal(["a.js is larger than 5 MiB."],
            PluginPackageRules.Check([("plugin.yaml", 1), ("a.js", PluginPackageRules.MaxFileBytes + 1)]));
    }

    [Fact]
    public void Total_size_limit()
    {
        var half = PluginPackageRules.MaxFileBytes;
        Assert.Empty(PluginPackageRules.Check([("plugin.yaml", 1), ("a.js", half), ("b.js", half - 1)]));
        Assert.Equal(["The plugin is larger than 10 MiB."],
            PluginPackageRules.Check([("plugin.yaml", 1), ("a.js", half), ("b.js", half)]));
    }

    [Fact]
    public void The_manifest_must_be_at_the_root()
    {
        Assert.Equal(["The plugin has no plugin.yaml at its root."], PluginPackageRules.Check([("a.js", 1)]));
        Assert.Equal(["The plugin has no plugin.yaml at its root."], PluginPackageRules.Check([("sub/plugin.yaml", 1)]));
    }
}
