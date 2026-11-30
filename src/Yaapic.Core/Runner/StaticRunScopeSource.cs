using Yaapic.Core.Scripting;
using Yaapic.Core.Variables;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Environments;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Runner;

/// <summary>A read-only <see cref="IRunScopeSource"/> built from a loaded collection tree, for headless runs.</summary>
/// <param name="roots">The root nodes of the collection tree.</param>
/// <param name="environment">The environment of the run, or <see langword="null"/> for none.</param>
/// <param name="globals">The global variables.</param>
public sealed class StaticRunScopeSource(
    IReadOnlyList<CollectionNode> roots,
    EnvironmentDefinition? environment,
    IReadOnlyList<KeyValueEntry> globals) : IRunScopeSource
{
    /// <inheritdoc/>
    public VariableScopes GetScopes(Guid requestId) =>
        new(environment, FindCollection(requestId)?.Folder!.Variables ?? [], globals);

    /// <inheritdoc/>
    public IReadOnlyList<VariableScopeKind> GetWritableScopes(Guid requestId)
    {
        List<VariableScopeKind> scopes = [];
        if (environment is not null)
        {
            scopes.Add(VariableScopeKind.Environment);
        }

        if (FindCollection(requestId) is not null)
        {
            scopes.Add(VariableScopeKind.Collection);
        }

        scopes.Add(VariableScopeKind.Globals);
        return scopes;
    }

    /// <summary>Does nothing: headless runs never write to the workspace.</summary>
    /// <param name="requestId">The request whose scripts made the changes.</param>
    /// <param name="changes">The changes, ignored.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>An empty list.</returns>
    public Task<IReadOnlyList<string>> PersistAsync(Guid requestId, IReadOnlyList<VariableChange> changes, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<string>>([]);

    private CollectionNode? FindCollection(Guid requestId) =>
        roots.FirstOrDefault(r => r.Kind == CollectionNodeKind.Folder
            && r.Descendants().Any(n => n.Kind == CollectionNodeKind.Request && n.Id == requestId));
}
