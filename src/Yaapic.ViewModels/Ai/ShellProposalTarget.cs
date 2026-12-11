using Yaapic.Core.Ai;
using Yaapic.Core.Variables;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Collections;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Tabs;

namespace Yaapic.ViewModels.Ai;

/// <summary>
/// The <see cref="IProposalTarget"/> of the application: the active tab for requests and scripts, the tab list for new requests and the
/// folder settings being edited for documentation. Applying only changes drafts (ADR 0035).
/// </summary>
public sealed class ShellProposalTarget : IProposalTarget
{
    private readonly TabsViewModel _tabs;
    private readonly IVariableScopeProvider? _scopes;
    private readonly IDialogService? _dialogs;

    /// <summary>Initializes a new instance.</summary>
    /// <param name="tabs">The open tabs.</param>
    /// <param name="scopes">Gives the variables in scope; <see langword="null"/> means none are known.</param>
    /// <param name="dialogs">Puts text on the clipboard; <see langword="null"/> makes copying do nothing.</param>
    public ShellProposalTarget(TabsViewModel tabs, IVariableScopeProvider? scopes = null, IDialogService? dialogs = null)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        (_tabs, _scopes, _dialogs) = (tabs, scopes, dialogs);
    }

    /// <summary>Gets or sets the folder settings a documentation proposal lands in; set by "Write the description with AI".</summary>
    public FolderSettingsViewModel? Folder { get; set; }

    /// <inheritdoc/>
    public HttpRequestDefinition? ActiveRequest => _tabs.ActiveTab is { IsHttp: true } tab ? tab.ToDefinition() : null;

    /// <inheritdoc/>
    public FolderDefinition? TargetFolder => Folder?.Folder;

    /// <inheritdoc/>
    public IEnumerable<string> VariableNames => VariableNamesOf(_tabs.ActiveTab);

    /// <summary>Describes what the editor shows now, as input to the context recipes.</summary>
    /// <param name="tab">The tab to describe; <see langword="null"/> for the active one.</param>
    /// <returns>The state; the request is <see langword="null"/> when no HTTP tab is open.</returns>
    public AiEditorState State(RequestEditorViewModel? tab = null)
    {
        tab ??= _tabs.ActiveTab;
        return tab is not { IsHttp: true }
            ? new AiEditorState(null, null, null, [], [])
            : new AiEditorState(tab.ToDefinition(), tab.Response.Data, tab.Response.Failure, tab.Response.Tests.Results, [.. VariableNamesOf(tab)]);
    }

    /// <inheritdoc/>
    public void ReplaceActiveDraft(HttpRequestDefinition request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_tabs.ActiveTab is { IsHttp: true } tab)
        {
            tab.ApplyDraft(request with { Id = tab.Id });
        }
    }

    /// <inheritdoc/>
    public void OpenAsNew(HttpRequestDefinition request) => _tabs.OpenAsNew(request);

    /// <inheritdoc/>
    public string? CurrentScript(ScriptPhase phase) =>
        _tabs.ActiveTab is { IsHttp: true } tab ? Block(tab, phase).ToBlock().Source : null;

    /// <inheritdoc/>
    public void SetScript(ScriptPhase phase, string source)
    {
        if (_tabs.ActiveTab is { IsHttp: true } tab)
        {
            Block(tab, phase).Source = source;
        }
    }

    /// <inheritdoc/>
    public void SetFolderDescription(string markdown)
    {
        if (Folder is { } folder)
        {
            folder.Description = markdown;
        }
    }

    /// <inheritdoc/>
    public Task SetClipboardTextAsync(string text) => _dialogs?.SetClipboardTextAsync(text) ?? Task.CompletedTask;

    private static Scripting.ScriptBlockEditorViewModel Block(RequestEditorViewModel tab, ScriptPhase phase) =>
        phase == ScriptPhase.PreRequest ? tab.Scripts.PreRequest : tab.Scripts.PostResponse;

    private IEnumerable<string> VariableNamesOf(RequestEditorViewModel? tab)
    {
        if (tab is null || _scopes is null)
        {
            return [];
        }

        var scopes = _scopes.GetScopes(tab.Id);
        return [.. (scopes.Environment?.Variables ?? []).Concat(scopes.Collection).Concat(scopes.Globals)
            .Where(v => v.Enabled && v.Key.Length > 0).Select(v => v.Key).Distinct(StringComparer.Ordinal)];
    }
}
