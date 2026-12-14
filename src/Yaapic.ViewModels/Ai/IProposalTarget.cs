using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;

namespace Yaapic.ViewModels.Ai;

/// <summary>Where a reviewed proposal lands: the editor draft or the folder draft; never saved, sent or run by the review (ADR 0035).</summary>
public interface IProposalTarget
{
    /// <summary>Gets the active request, or <see langword="null"/> when none is open.</summary>
    HttpRequestDefinition? ActiveRequest { get; }

    /// <summary>Gets the folder a documentation proposal can be applied to, or <see langword="null"/>.</summary>
    FolderDefinition? TargetFolder { get; }

    /// <summary>Gets the names of the variables in scope.</summary>
    IEnumerable<string> VariableNames { get; }

    /// <summary>Replaces the draft of the active request; the tab becomes dirty.</summary>
    /// <param name="request">The new definition.</param>
    void ReplaceActiveDraft(HttpRequestDefinition request);

    /// <summary>Opens a request in a new tab.</summary>
    /// <param name="request">The request.</param>
    void OpenAsNew(HttpRequestDefinition request);

    /// <summary>Gets the script of a phase in the active request.</summary>
    /// <param name="phase">The phase.</param>
    /// <returns>The source, or <see langword="null"/> when there is no active request.</returns>
    string? CurrentScript(ScriptPhase phase);

    /// <summary>Sets the script of a phase in the active request draft.</summary>
    /// <param name="phase">The phase.</param>
    /// <param name="source">The new source.</param>
    void SetScript(ScriptPhase phase, string source);

    /// <summary>Sets the description in the folder draft; the folder becomes dirty.</summary>
    /// <param name="markdown">The new description.</param>
    void SetFolderDescription(string markdown);

    /// <summary>Puts text on the clipboard.</summary>
    /// <param name="text">The text.</param>
    /// <returns>A task that completes when the text is copied.</returns>
    Task SetClipboardTextAsync(string text);
}
