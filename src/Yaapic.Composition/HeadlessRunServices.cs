using Yaapic.Core.Flows;
using Yaapic.Core.Http;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Runner;
using Yaapic.Core.Scripting;
using Yaapic.Core.Secrets;
using Yaapic.Core.Storage;
using Yaapic.Core.Variables;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;
using Yaapic.Infrastructure.Import;

namespace Yaapic.Composition;

/// <summary>The services of a headless run: read-only stores, the runner and the transport behind it.</summary>
public sealed class HeadlessRunServices : IDisposable
{
    private readonly ScriptedRequestSender _sender;
    private readonly RequestSender _plainSender;
    private readonly ScriptEngineRegistry _engines;
    private readonly ISecretRedactor _redactor;
    private readonly IReadOnlyList<KeyValueEntry> _overrides;
    private readonly TimeProvider _time;
    private readonly IDisposable[] _owned;

    internal HeadlessRunServices(
        string workspaceRoot, IReadOnlyList<KeyValueEntry> overrides, ScriptedRequestSender sender,
        RequestSender plainSender, ScriptEngineRegistry engines, ISecretRedactor redactor, TimeProvider time, PluginCatalog plugins, IDisposable[] owned)
    {
        Flows = new Yaapic.Infrastructure.Storage.FileFlowStore(workspaceRoot);
        _plainSender = plainSender;
        _engines = engines;
        _redactor = redactor;
        Collections = new Yaapic.Infrastructure.Storage.FileCollectionStore(workspaceRoot);
        Environments = new Yaapic.Infrastructure.Storage.FileEnvironmentStore(workspaceRoot);
        Globals = new Yaapic.Infrastructure.Storage.FileGlobalsStore(workspaceRoot);
        _overrides = overrides;
        _sender = sender;
        _time = time;
        _owned = owned;
        Plugins = plugins;
    }

    /// <summary>Gets the plugin catalog, empty until the caller reloads it (nothing is scanned at creation).</summary>
    public PluginCatalog Plugins { get; }

    /// <summary>Gets the collection store (plain, not secret-aware).</summary>
    public ICollectionStore Collections { get; }

    /// <summary>Gets the environment store.</summary>
    public IEnvironmentStore Environments { get; }

    /// <summary>Gets the globals store.</summary>
    public IGlobalsStore Globals { get; }

    /// <summary>Gets the flow store.</summary>
    public IFlowStore Flows { get; }

    /// <summary>Gets the reader of iteration data files.</summary>
    public IImportInputReader Files { get; } = new FileImportInputReader();

    /// <summary>Creates a runner over a loaded collection tree; its runs never write to the workspace.</summary>
    /// <param name="roots">The collection tree.</param>
    /// <param name="environment">The environment, or <see langword="null"/> for none.</param>
    /// <param name="globals">The global variables.</param>
    /// <returns>The runner.</returns>
    public CollectionRunner CreateRunner(IReadOnlyList<CollectionNode> roots, EnvironmentDefinition? environment, IReadOnlyList<KeyValueEntry> globals)
    {
        var env = VariableOverrides.Apply(environment, _overrides);
        return new CollectionRunner(
            new RunStepExecutor(_sender, new TreeScriptChainProvider(roots), new StaticRunScopeSource(roots, env, globals)), _time);
    }

    /// <summary>Creates a flow runner over a loaded collection tree; its runs never write to the workspace.</summary>
    /// <param name="roots">The collection tree.</param>
    /// <param name="environment">The environment, or <see langword="null"/> for none.</param>
    /// <param name="globals">The global variables.</param>
    /// <returns>The runner.</returns>
    public FlowRunner CreateFlowRunner(IReadOnlyList<CollectionNode> roots, EnvironmentDefinition? environment, IReadOnlyList<KeyValueEntry> globals)
    {
        var scopes = new StaticRunScopeSource(roots, VariableOverrides.Apply(environment, _overrides), globals);
        return new FlowRunner(
            new RunStepExecutor(_sender, new TreeScriptChainProvider(roots), scopes),
            new FlowScriptRunner(_plainSender, _engines, _time, scopes, _redactor),
            new TreeFlowRequestResolver(roots),
            _time);
    }

    /// <summary>Releases the transport and the certificate provider; calling it again does nothing.</summary>
    public void Dispose()
    {
        foreach (var owned in _owned)
        {
            owned.Dispose();
        }
    }
}
