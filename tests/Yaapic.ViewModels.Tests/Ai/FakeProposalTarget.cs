using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.ViewModels.Ai;

namespace Yaapic.ViewModels.Tests.Ai;

internal sealed class FakeProposalTarget : IProposalTarget
{
    public HttpRequestDefinition? ActiveRequest { get; set; }

    public FolderDefinition? TargetFolder { get; set; }

    public IEnumerable<string> VariableNames { get; set; } = [];

    public List<HttpRequestDefinition> Opened { get; } = [];

    public List<HttpRequestDefinition> Replaced { get; } = [];

    public Dictionary<ScriptPhase, string> Scripts { get; } = [];

    public string? FolderDescription { get; private set; }

    public string? Clipboard { get; private set; }

    public void ReplaceActiveDraft(HttpRequestDefinition request) => Replaced.Add(request);

    public void OpenAsNew(HttpRequestDefinition request) => Opened.Add(request);

    public string? CurrentScript(ScriptPhase phase) => Scripts.GetValueOrDefault(phase);

    public void SetScript(ScriptPhase phase, string source) => Scripts[phase] = source;

    public void SetFolderDescription(string markdown) => FolderDescription = markdown;

    public Task SetClipboardTextAsync(string text)
    {
        Clipboard = text;
        return Task.CompletedTask;
    }
}
