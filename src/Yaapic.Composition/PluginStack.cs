using Yaapic.Core.Http;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins;
using Yaapic.Core.Plugins.Adapters;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Plugins.Storage;
using Yaapic.Core.Scripting;
using Yaapic.Core.Secrets;
using Yaapic.Core.Updates;
using Yaapic.Domain.Scripting;
using Yaapic.Infrastructure.Import;
using Yaapic.Infrastructure.Plugins;
using Yaapic.Scripting.Plugins;

namespace Yaapic.Composition;

/// <summary>The Core side of the plugin system, shared by the applications and the headless run (ADR 0033).</summary>
internal sealed class PluginStack
{
    private PluginStack(
        PluginCatalog catalog, IPluginFolderStore folders, IPluginStateStore state, IPluginPackageReader reader,
        PluginManifestParser parser, PluginCallRunner calls, PluginContributions contributions)
    {
        Catalog = catalog;
        Folders = folders;
        State = state;
        Reader = reader;
        Parser = parser;
        Calls = calls;
        Contributions = contributions;
        AuthMethod = new PluginAuthMethod(contributions, calls);
    }

    public PluginCatalog Catalog { get; }

    public IPluginFolderStore Folders { get; }

    public IPluginStateStore State { get; }

    public IPluginPackageReader Reader { get; }

    public PluginManifestParser Parser { get; }

    public PluginCallRunner Calls { get; }

    public PluginContributions Contributions { get; }

    public PluginAuthMethod AuthMethod { get; }

    /// <summary>Builds the stack; <paramref name="transport"/> is the plugins' own one (no client certificates, ADR 0034).</summary>
    public static PluginStack Create(
        string workspaceRoot, string? userDataDirectory, IHttpTransport transport, ISecretRedactor redactor, TimeProvider time,
        IAppInfo app, Action<ConsoleEntry, string> console)
    {
        var workspaceId = Path.GetFullPath(workspaceRoot);
        var folders = new FilePluginFolderStore(workspaceRoot, userDataDirectory);
        var state = new FilePluginStateStore(userDataDirectory);
        var parser = new PluginManifestParser(new VYamlTreeReader());
        var catalog = new PluginCatalog(folders, state, parser, app, () => workspaceId);
        var calls = new PluginCallRunner(new PluginRuntime(time), transport, redactor, time, console);
        return new PluginStack(catalog, folders, state, new ZipPluginPackageReader(), parser, calls, new PluginContributions(catalog, calls));
    }

    public PluginManager CreateManager(IAppInfo app, string workspaceRoot, TimeProvider time)
    {
        var workspaceId = Path.GetFullPath(workspaceRoot);
        return new PluginManager(Catalog, Folders, State, Reader, Parser, app, () => workspaceId, time);
    }
}
