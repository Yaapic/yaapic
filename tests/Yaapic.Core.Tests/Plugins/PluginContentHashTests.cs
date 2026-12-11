using System.Security.Cryptography;
using System.Text;
using Yaapic.Core.Plugins.Packages;

namespace Yaapic.Core.Tests.Plugins;

public class PluginContentHashTests
{
    private static PluginFile F(string path, string content) => new(path, Encoding.UTF8.GetBytes(content));

    private static readonly PluginFile A = F("a.txt", "hi");
    private static readonly PluginFile M = F("plugin.yaml", "id: x");

    [Fact]
    public void Known_value() =>
        Assert.Equal("ccf5dfb33f88088d126663d871737677e8ae1336f8a1577ec0e4ef2d303d876e", PluginContentHash.Compute([A, M]));

    [Fact]
    public void Order_does_not_matter() =>
        Assert.Equal(PluginContentHash.Compute([A, M]), PluginContentHash.Compute([M, A]));

    [Fact]
    public void Any_change_changes_the_hash()
    {
        var baseline = PluginContentHash.Compute([A, M]);
        Assert.NotEqual(baseline, PluginContentHash.Compute([F("a.txt", "hj"), M]));
        Assert.NotEqual(baseline, PluginContentHash.Compute([F("b.txt", "hi"), M]));
        Assert.NotEqual(baseline, PluginContentHash.Compute([A, M, F("empty.txt", "")]));
    }

    [Fact]
    public void No_files_hash_nothing() =>
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData([])), PluginContentHash.Compute([]));
}
