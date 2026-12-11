using Yaapic.Core.Plugins;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.TestDoubles;
using Yaapic.UI.Abstractions.Editing;
using Yaapic.ViewModels.Scripting;

namespace Yaapic.ViewModels.Tests.Scripting;

public sealed class PluginSnippetSyncTests : IDisposable
{
    private static ScriptSnippet Snip(string prefix, ScriptSnippetPhase phase, string? js = "js", string? lua = "lua") =>
        new(prefix, prefix, phase, js, lua);

    public void Dispose() => ScriptSnippetCatalogue.SetContributed([]);

    [Fact]
    public void Contributed_snippets_follow_the_built_ins_and_are_filtered()
    {
        ScriptSnippetCatalogue.SetContributed([
            Snip("zzAny", ScriptSnippetPhase.Any),
            Snip("zzPre", ScriptSnippetPhase.PreRequest),
            Snip("zzJsOnly", ScriptSnippetPhase.Any, lua: null)]);

        var js = ScriptSnippetCatalogue.For(false, ScriptSnippetPhase.PostResponse);
        var lua = ScriptSnippetCatalogue.For(true, ScriptSnippetPhase.PostResponse);

        Assert.Equal(["zzAny", "zzJsOnly"], js.Skip(js.Count - 2).Select(s => s.Prefix));
        Assert.DoesNotContain(js, s => s.Prefix == "zzPre");
        Assert.Equal("zzAny", lua[^1].Prefix);
        Assert.Equal(ScriptSnippetCatalogue.All[0], js[0]);
    }

    [Fact]
    public void Setting_the_list_replaces_the_previous_one()
    {
        ScriptSnippetCatalogue.SetContributed([Snip("zzOne", ScriptSnippetPhase.Any)]);
        ScriptSnippetCatalogue.SetContributed([Snip("zzTwo", ScriptSnippetPhase.Any)]);

        var all = ScriptSnippetCatalogue.For(false, ScriptSnippetPhase.Any);

        Assert.DoesNotContain(all, s => s.Prefix == "zzOne");
        Assert.Contains(all, s => s.Prefix == "zzTwo");
    }

    [Fact]
    public async Task Reads_during_a_replace_never_throw()
    {
        var writer = Task.Run(() =>
        {
            for (var i = 0; i < 2000; i++)
            {
                ScriptSnippetCatalogue.SetContributed([Snip("zz" + i, ScriptSnippetPhase.Any)]);
            }
        }, TestContext.Current.CancellationToken);
        for (var i = 0; i < 2000; i++)
        {
            Assert.NotEmpty(ScriptSnippetCatalogue.For(true, ScriptSnippetPhase.Any));
        }

        await writer;
    }

    [Fact]
    public void Sync_maps_names_and_phases_and_clears_when_the_plugin_is_disabled()
    {
        var fake = new FakePluginContributions
        {
            Snippets =
            [
                new("Acme", new SnippetContribution("zzA", "Sign", "preRequest", "js", null)),
                new("Acme", new SnippetContribution("zzB", "Check", "postResponse", null, "lua")),
                new("Acme", new SnippetContribution("zzC", "Both", "any", "js", "lua")),
            ],
        };
        _ = new PluginSnippetSync(fake);

        var js = ScriptSnippetCatalogue.For(false, ScriptSnippetPhase.Any).Where(s => s.Prefix.StartsWith("zz", StringComparison.Ordinal)).ToList();
        Assert.Equal(["zzA", "zzC"], js.Select(s => s.Prefix));
        Assert.Equal("Sign (Acme)", js[0].Name);
        Assert.Equal(ScriptSnippetPhase.PreRequest, js[0].Phase);
        var lua = ScriptSnippetCatalogue.For(true, ScriptSnippetPhase.PostResponse);
        Assert.Contains(lua, s => s.Prefix == "zzB" && s.Phase == ScriptSnippetPhase.PostResponse);

        fake.Snippets = [];
        fake.Raise();

        Assert.DoesNotContain(ScriptSnippetCatalogue.For(false, ScriptSnippetPhase.Any), s => s.Prefix.StartsWith("zz", StringComparison.Ordinal));
    }
}
