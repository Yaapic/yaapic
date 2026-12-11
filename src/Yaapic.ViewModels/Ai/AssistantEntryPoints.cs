using Yaapic.Core.Ai;
using Yaapic.ViewModels.Collections;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Ai;

/// <summary>
/// The quick actions of the editors (explain, generate tests, write a folder description): each builds the context plan of its task
/// and hands it to the assistant panel. Hidden views bind to <see cref="IsReady"/>; a not-ready assistant never gets a call (ADR 0035).
/// </summary>
public sealed class AssistantEntryPoints
{
    private readonly AiAssistantService _service;
    private readonly AssistantPanelViewModel _panel;
    private readonly AiTaskContext _contexts;
    private readonly ShellProposalTarget _target;
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;

    /// <summary>Initializes a new instance.</summary>
    /// <param name="service">The assistant service, for its readiness and settings.</param>
    /// <param name="panel">The panel that runs the plans.</param>
    /// <param name="contexts">The context recipes.</param>
    /// <param name="target">The proposal target, which also describes the editor state.</param>
    public AssistantEntryPoints(AiAssistantService service, AssistantPanelViewModel panel, AiTaskContext contexts, ShellProposalTarget target)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentNullException.ThrowIfNull(contexts);
        ArgumentNullException.ThrowIfNull(target);
        (_service, _panel, _contexts, _target) = (service, panel, contexts, target);
        service.ReadinessChanged += (_, _) =>
        {
            if (_context is null)
            {
                ReadinessChanged?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                _context.Post(_ => ReadinessChanged?.Invoke(this, EventArgs.Empty), null);
            }
        };
    }

    /// <summary>Raised when <see cref="IsReady"/> may have changed, on the context the entry points were created on.</summary>
    public event EventHandler? ReadinessChanged;

    /// <summary>Gets a value indicating whether the assistant can be used now.</summary>
    public bool IsReady => _service.Readiness == AiReadinessState.Ready;

    /// <summary>Explains the response or failure of a tab.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>A task that completes when the answer ended or the user cancelled.</returns>
    public Task ExplainAsync(RequestEditorViewModel tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        var state = _target.State(tab);
        return IsReady && state.Request is not null && (state.Response is not null || state.Failure is not null)
            ? _panel.RunAsync(_contexts.ExplainResponse(state, _service.Settings.ResponseExcerptBytes), "")
            : Task.CompletedTask;
    }

    /// <summary>Generates tests for the request of a tab; the answer is a script proposal for the post-response phase.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>A task that completes when the answer ended or the user cancelled.</returns>
    public Task GenerateTestsAsync(RequestEditorViewModel tab)
    {
        ArgumentNullException.ThrowIfNull(tab);
        var state = _target.State(tab);
        return IsReady && state.Request is not null
            ? _panel.RunAsync(_contexts.GenerateTests(state, _service.Settings.ResponseExcerptBytes), "")
            : Task.CompletedTask;
    }

    /// <summary>Writes the description of a folder; the proposal is reviewed against that folder.</summary>
    /// <param name="folder">The folder settings being edited.</param>
    /// <returns>A task that completes when the answer ended or the user cancelled.</returns>
    public Task WriteDescriptionAsync(FolderSettingsViewModel folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (!IsReady)
        {
            return Task.CompletedTask;
        }

        _target.Folder = folder;
        return _panel.RunAsync(_contexts.DocumentFolder(folder.Folder, folder.Children), "");
    }
}
