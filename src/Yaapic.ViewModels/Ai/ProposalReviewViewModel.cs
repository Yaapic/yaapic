using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Ai;
using Yaapic.Core.Diff;
using Yaapic.Localization;
using Yaapic.ViewModels.Responses;

namespace Yaapic.ViewModels.Ai;

/// <summary>One field a request proposal changes, with display-ready diff lines.</summary>
/// <param name="Field">The localised field name.</param>
/// <param name="Before">The current text.</param>
/// <param name="After">The proposed text.</param>
/// <param name="Lines">The diff lines; empty when too large to diff.</param>
public sealed record AiFieldChangeViewModel(string Field, string Before, string After, IReadOnlyList<DiffItem> Lines);

/// <summary>The view model of the proposal review dialog: the diff and the apply actions. Applying only changes drafts (ADR 0035).</summary>
public sealed partial class ProposalReviewViewModel
{
    private readonly IProposalTarget _target;

    /// <summary>Initializes a new instance.</summary>
    /// <param name="proposal">The proposal to review.</param>
    /// <param name="target">Where the proposal can be applied.</param>
    public ProposalReviewViewModel(AiProposal proposal, IProposalTarget target)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(target);
        (Proposal, _target) = (proposal, target);
        switch (proposal)
        {
            case RequestProposal r:
                Notes = r.Notes;
                if (target.ActiveRequest is { } active)
                {
                    Fields = [.. AiProposalDiff.ForRequest(active, r).Select(c => new AiFieldChangeViewModel(c.Field, c.Before, c.After, Items(c.Lines)))];
                    CanApplyTo = AiProposalDiff.CanApplyTo(active);
                    var unknown = AiProposalDiff.UnknownVariables(string.Join("\n", [r.Request.Url, .. r.Request.QueryParams.Select(q => q.Value), .. r.Request.Headers.Select(h => h.Value), r.Request.Body.Text]), target.VariableNames);
                    UnknownVariables = unknown.Count == 0 ? "" : Strings.AiReviewUnknownVariables(string.Join(", ", unknown));
                }

                break;
            case ScriptProposal s:
                Notes = s.Warnings;
                DiffLines = Items(AiProposalDiff.ForText(target.CurrentScript(s.Phase) ?? "", s.Code));
                break;
            case DocumentationProposal d:
                DiffLines = Items(AiProposalDiff.ForText(target.TargetFolder?.Description ?? "", d.Markdown));
                break;
        }
    }

    /// <summary>Raised when the dialog should close after an apply action.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Gets the proposal under review.</summary>
    public AiProposal Proposal { get; }

    /// <summary>Gets the changed fields of a request proposal; empty otherwise or without active request.</summary>
    public IReadOnlyList<AiFieldChangeViewModel> Fields { get; } = [];

    /// <summary>Gets the lines of a script or documentation diff.</summary>
    public IReadOnlyList<DiffItem> DiffLines { get; } = [];

    /// <summary>Gets the warnings of the proposal (request notes or script findings).</summary>
    public IReadOnlyList<string> Notes { get; } = [];

    /// <summary>Gets the "variables not defined here" line; empty when every variable is known.</summary>
    public string UnknownVariables { get; } = "";

    /// <summary>Gets a value indicating whether a request proposal can be applied to the active request.</summary>
    public bool CanApplyTo { get; }

    /// <summary>Gets a value indicating whether a documentation proposal has a folder to apply to.</summary>
    public bool HasFolder => _target.TargetFolder is not null;

    [RelayCommand]
    private void OpenAsNew()
    {
        if (Proposal is RequestProposal r)
        {
            _target.OpenAsNew(r.Request);
            Close();
        }
    }

    [RelayCommand(CanExecute = nameof(CanApplyTo))]
    private void ApplyToActive()
    {
        if (Proposal is RequestProposal r && _target.ActiveRequest is { } active && CanApplyTo)
        {
            _target.ReplaceActiveDraft(AiProposalDiff.ApplyRequest(active, r));
            Close();
        }
    }

    [RelayCommand]
    private void Replace()
    {
        if (Proposal is ScriptProposal s)
        {
            _target.SetScript(s.Phase, s.Code);
            Close();
        }
    }

    [RelayCommand]
    private void Append()
    {
        if (Proposal is ScriptProposal s)
        {
            _target.SetScript(s.Phase, AiProposalDiff.AppendScript(_target.CurrentScript(s.Phase) ?? "", s.Code));
            Close();
        }
    }

    [RelayCommand(CanExecute = nameof(HasFolder))]
    private void Apply()
    {
        if (Proposal is DocumentationProposal d && HasFolder)
        {
            _target.SetFolderDescription(d.Markdown);
            Close();
        }
    }

    [RelayCommand]
    private Task Copy() => Proposal switch
    {
        DocumentationProposal d => _target.SetClipboardTextAsync(d.Markdown),
        ScriptProposal s => _target.SetClipboardTextAsync(s.Code),
        _ => Task.CompletedTask,
    };

    private static IReadOnlyList<DiffItem> Items(IReadOnlyList<DiffLine> lines) =>
        [.. lines.Select(l => new DiffItem(l.Op, l.Text, l.OldLine?.ToString() ?? "", l.NewLine?.ToString() ?? "", false))];

    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);
}
