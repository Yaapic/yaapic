using Yaapic.Core.Plugins.State;

namespace Yaapic.Core.Tests.Plugins;

public class PluginStateKeyTests
{
    [Fact]
    public void A_user_plugin_key_ignores_the_workspace() =>
        Assert.Equal("user/acme.tool", PluginStateKey.For(PluginLocation.User, "acme.tool", "ws1"));

    [Fact]
    public void A_workspace_plugin_key_includes_the_workspace() =>
        Assert.Equal("workspace/ws1/acme.tool", PluginStateKey.For(PluginLocation.Workspace, "acme.tool", "ws1"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void A_workspace_plugin_without_a_workspace_id_throws(string? workspaceId) =>
        Assert.Throws<ArgumentException>(() => PluginStateKey.For(PluginLocation.Workspace, "acme.tool", workspaceId));
}
