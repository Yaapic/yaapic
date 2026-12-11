using Yaapic.Core.Plugins;
using Yaapic.UI.Abstractions.Editing;

namespace Yaapic.ViewModels.Scripting;

/// <summary>Keeps the script editors' snippet list in step with the snippets of the enabled plugins.</summary>
public sealed class PluginSnippetSync
{
    private readonly IPluginContributions _contributions;

    /// <summary>Initializes a new instance of the <see cref="PluginSnippetSync"/> class and publishes the current snippets.</summary>
    /// <param name="contributions">The plugin contributions, followed live.</param>
    public PluginSnippetSync(IPluginContributions contributions)
    {
        ArgumentNullException.ThrowIfNull(contributions);
        _contributions = contributions;
        contributions.Changed += (_, _) => Apply();
        Apply();
    }

    private void Apply() =>
        ScriptSnippetCatalogue.SetContributed([.. _contributions.Snippets.Select(p => new ScriptSnippet(
            p.Snippet.Prefix,
            $"{p.Snippet.Name} ({p.PluginName})",
            p.Snippet.Phase switch
            {
                "preRequest" => ScriptSnippetPhase.PreRequest,
                "postResponse" => ScriptSnippetPhase.PostResponse,
                _ => ScriptSnippetPhase.Any,
            },
            p.Snippet.JavaScript,
            p.Snippet.Lua))]);
}
