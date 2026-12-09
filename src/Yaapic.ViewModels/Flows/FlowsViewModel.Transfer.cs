using System.Text;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Export;
using Yaapic.Core.Flows;
using Yaapic.Core.Import;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

/// <summary>Export and import of flows (ADR 0031, "Export and import").</summary>
public sealed partial class FlowsViewModel
{
    private readonly IFlowBundleFormat? _flowFormat;
    private readonly IImportInputReader? _files;

    /// <summary>Gets a value indicating whether flows can be exported and imported.</summary>
    public bool CanTransfer => _flowFormat is not null && _files is not null;

    /// <summary>Builds the menu of the flow list's Import and export button.</summary>
    /// <returns>Import flows, Export flow and Export all flows.</returns>
    public IReadOnlyList<FlowMenuItem> BuildTransferMenu() =>
    [
        new(Strings.FlowsImport, () => ImportFlowsCommand.Execute(null), CanTransfer && IsIdle),
        new(Strings.FlowsExport, () => ExportFlowCommand.Execute(null), CanTransfer && CanRename()),
        new(Strings.FlowsExportAll, () => ExportAllFlowsCommand.Execute(null), CanTransfer && IsIdle && Flows.Count > 0),
    ];

    [RelayCommand(CanExecute = nameof(CanRename))]
    private Task ExportFlowAsync() => ExportAsync([Canvas.Definition], Canvas.Definition.Name);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ExportAllFlowsAsync() =>
        ExportAsync([.. Flows.Select(f => f.Id == _selectedFlow?.Id ? Canvas.Definition : _definitions[f.Id])], Strings.FlowsTitle);

    // The open flow is exported as edited; the flows it calls as saved.
    private async Task ExportAsync(IReadOnlyList<FlowDefinition> roots, string name)
    {
        if (_flowFormat is null || roots.Count == 0)
        {
            return;
        }

        var bundle = FlowTransfer.Export(roots, [.. _definitions.Values], Canvas.Requests);
        var file = ExportPackager.SafeFileName(name, "flows") + _flowFormat.FileExtension;
        if (await _dialogs.SaveFileAsync(file, Encoding.UTF8.GetBytes(_flowFormat.Write(bundle))))
        {
            _console.AppendSystem(ConsoleLevel.Info, Strings.FlowsExported(bundle.Flows.Count, file));
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ImportFlowsAsync()
    {
        if (_flowFormat is null || _files is null || !await ConfirmLeaveAsync()
            || await _dialogs.PickFileAsync(Strings.FlowsImportTitle) is not { } path)
        {
            return;
        }

        FlowBundle bundle;
        try
        {
            bundle = _flowFormat.Read((await _files.ReadFileAsync(path, CancellationToken.None)).Single.Text);
        }
        catch (ImportException ex)
        {
            await _dialogs.ConfirmAsync(Strings.FlowsImportTitle, Strings.FlowsImportFailed(ex.Message));
            return;
        }

        var workspace = _definitions.Values.ToList();
        var collision = FlowCollision.Rename;
        if (FlowTransfer.Collisions(bundle, workspace) is { Count: > 0 } colliding)
        {
            var choice = await _dialogs.ChooseAsync(
                Strings.FlowsImportTitle,
                Strings.FlowsImportCollisions(string.Join(", ", colliding)),
                [Strings.FlowsImportRename, Strings.FlowsImportReplace, Strings.FlowsImportSkip]);
            if (choice < 0)
            {
                return;
            }

            collision = (FlowCollision)choice;
        }

        var plan = FlowTransfer.Plan(bundle, workspace, Canvas.Requests, collision);
        var saved = new List<FlowDefinition>();
        foreach (var flow in plan.Flows)
        {
            if (!await TrySaveAsync(flow))
            {
                break;
            }

            saved.Add(flow);
        }

        await RefreshAsync();
        if (saved.Count > 0 && Flows.FirstOrDefault(f => f.Id == saved[0].Id) is { } first)
        {
            Show(first);
        }

        var lines = new List<string> { Strings.FlowsImported(saved.Count, string.Join(", ", saved.Select(f => f.Name))) };
        lines.AddRange(plan.Notes.Select(NoteText));
        lines.AddRange(bundle.Warnings);
        foreach (var line in lines.Skip(1))
        {
            _console.AppendSystem(ConsoleLevel.Warn, line);
        }

        await _dialogs.ConfirmAsync(Strings.FlowsImportTitle, string.Join("\n", lines));
    }

    private static string NoteText(FlowImportNote note) => note.Kind switch
    {
        FlowImportNoteKind.Renamed => Strings.FlowsImportRenamed(note.Flow, note.Detail),
        FlowImportNoteKind.Replaced => Strings.FlowsImportReplaced(note.Flow, note.Detail),
        FlowImportNoteKind.Skipped => Strings.FlowsImportSkipped(note.Flow),
        FlowImportNoteKind.Rejected => Strings.FlowsImportRejected(note.Flow, FlowLimits.MaxNodes, FlowLimits.MaxEdges),
        FlowImportNoteKind.Duplicate => Strings.FlowsImportDuplicate(note.Flow),
        FlowImportNoteKind.RequestRemapped => Strings.FlowsImportRequestRemapped(note.Flow, note.Detail),
        FlowImportNoteKind.RequestMissing => Strings.FlowsImportRequestMissing(note.Flow, note.Detail),
        FlowImportNoteKind.FlowMissing => Strings.FlowsImportFlowMissing(note.Flow, note.Detail),
        _ => Strings.FlowsImportInvalid(note.Flow, note.Detail),
    };
}
