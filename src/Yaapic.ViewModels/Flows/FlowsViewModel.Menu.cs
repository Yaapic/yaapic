using Yaapic.Core.Flows.Canvas;
using Yaapic.Domain.Flows;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

/// <summary>The section keyboard shortcuts and the canvas context menu (ADR 0031).</summary>
public sealed partial class FlowsViewModel
{
    /// <summary>Handles the section shortcuts: Ctrl+S saves, F5 or Ctrl+Enter runs, Shift+F5 stops. Canvas keys are <see cref="FlowCanvasViewModel.KeyDown"/>.</summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The held modifier keys.</param>
    /// <returns><see langword="true"/> when the key is a section shortcut and a flow is open, even if the command is currently unavailable.</returns>
    public bool HandleShortcut(FlowKey key, FlowModifiers modifiers)
    {
        var control = modifiers.HasFlag(FlowModifiers.Control);
        var shift = modifiers.HasFlag(FlowModifiers.Shift);
        if (!HasFlow)
        {
            return false;
        }

        switch (key)
        {
            case FlowKey.S when control:
                Invoke(SaveCommand);
                return true;
            case FlowKey.Left when modifiers.HasFlag(FlowModifiers.Alt):
                Invoke(BackCommand);
                return true;
            case FlowKey.F5 when shift:
                Invoke(StopCommand);
                return true;
            case FlowKey.F5 when !control:
            case FlowKey.Enter when control:
                Invoke(RunCommand);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Builds the context menu of a canvas position: what the position points at is selected first.</summary>
    /// <param name="x">The horizontal position, in screen pixels.</param>
    /// <param name="y">The vertical position, in screen pixels.</param>
    /// <returns>The entries, ready for the view to draw.</returns>
    public IReadOnlyList<FlowMenuItem> BuildContextMenu(double x, double y)
    {
        var editable = !Canvas.IsReadOnly;
        switch (Canvas.TargetAt(x, y))
        {
            case FlowContextTarget.Edge:
                return [new FlowMenuItem(Strings.CommonDelete, () => Canvas.DeleteSelectionCommand.Execute(null), editable, "Delete")];
            case FlowContextTarget.Node:
                var nodes = Canvas.SelectedNodeIds.Select(id => Canvas.Definition.FindNode(id)).OfType<FlowNode>().ToList();
                var copyable = editable && nodes.Any(n => n.Kind != FlowNodeKind.Start);
                List<FlowMenuItem> items =
                [
                    new(Strings.CommonRename, () => Canvas.KeyDown(FlowKey.F2, FlowModifiers.None), Canvas.SelectedNode is not null, "F2"),
                    new(Strings.CommonCut, () => Canvas.Cut(), copyable, "Ctrl+X"),
                    new(Strings.CommonCopy, () => Canvas.Copy(), copyable, "Ctrl+C"),
                    new(Strings.CommonPaste, () => Canvas.Paste(null), Canvas.CanPaste, "Ctrl+V"),
                    new(Strings.CommonDuplicate, Canvas.DuplicateSelection, copyable),
                    new(Strings.CommonDelete, () => Canvas.DeleteSelectionCommand.Execute(null), copyable, "Delete"),
                ];
                if (nodes.Count > 1)
                {
                    items.AddRange([FlowMenuItem.Separator, new(Strings.FlowsArrange, Children: ArrangeItems())]);
                }

                if (nodes is [{ RequestId: not null }])
                {
                    items.AddRange([FlowMenuItem.Separator, new(Strings.FlowsInspectorOpenRequest, () => Inspector.OpenRequestCommand.Execute(null))]);
                }
                else if (nodes is [{ FlowId: not null }] && Inspector.OpenFlowCommand.CanExecute(null))
                {
                    items.AddRange([FlowMenuItem.Separator, new(Strings.FlowsInspectorOpenFlow, () => Inspector.OpenFlowCommand.Execute(null))]);
                }

                return items;
            default:
                return
                [
                    new(Strings.FlowsAddNodeHere, Children:
                        [.. Enum.GetValues<FlowNodeKind>().Where(k => k != FlowNodeKind.Start)
                            .Select(k => new FlowMenuItem(FlowTexts.KindName(k), () => Canvas.AddNodeAt(k, x, y), editable))]),
                    new(Strings.CommonPaste, () => Canvas.Paste(new FlowPoint(x, y)), Canvas.CanPaste, "Ctrl+V"),
                    new(Strings.FlowsFit, () => Canvas.FitCommand.Execute(null), true, "Ctrl+0"),
                    new(Strings.FlowsTidy, () => Canvas.Tidy(), editable),
                ];
        }
    }

    /// <summary>Builds the menu of the toolbar's Arrange button: the alignments of the selection, then Tidy for the whole flow.</summary>
    /// <returns>Align left, Align top, Distribute horizontally, Distribute vertically, a separator and Tidy layout.</returns>
    public IReadOnlyList<FlowMenuItem> BuildArrangeMenu() =>
        [.. ArrangeItems(), FlowMenuItem.Separator, new(Strings.FlowsTidy, () => Canvas.Tidy(), !Canvas.IsReadOnly)];

    private List<FlowMenuItem> ArrangeItems() =>
    [
        ArrangeItem(Strings.FlowsAlignLeft, FlowArrangement.AlignLeft),
        ArrangeItem(Strings.FlowsAlignTop, FlowArrangement.AlignTop),
        ArrangeItem(Strings.FlowsDistributeHorizontally, FlowArrangement.DistributeHorizontally),
        ArrangeItem(Strings.FlowsDistributeVertically, FlowArrangement.DistributeVertically),
    ];

    private FlowMenuItem ArrangeItem(string text, FlowArrangement arrangement) =>
        new(text, () => Canvas.Arrange(arrangement), Canvas.CanArrange(arrangement));

    /// <summary>Builds the context menu of the flow list. The flow it opens on is selected first (see <see cref="SelectAsync"/>), so the entries act on it.</summary>
    /// <returns>New, Rename, Duplicate and Delete, then the entries of <see cref="BuildTransferMenu"/>.</returns>
    public IReadOnlyList<FlowMenuItem> BuildFlowListMenu() =>
    [
        new(Strings.FlowsNew, () => NewFlowCommand.Execute(null), NewFlowCommand.CanExecute(null)),
        new(Strings.CommonRename, () => RenameCommand.Execute(null), RenameCommand.CanExecute(null), "F2"),
        new(Strings.CommonDuplicate, () => DuplicateCommand.Execute(null), DuplicateCommand.CanExecute(null)),
        new(Strings.CommonDelete, () => DeleteCommand.Execute(null), DeleteCommand.CanExecute(null), "Delete"),
        FlowMenuItem.Separator,
        .. BuildTransferMenu(),
    ];

    /// <summary>Builds the node-kind menu shown when a connection is released on empty canvas: choosing a kind creates the node there, connected.</summary>
    /// <param name="x">The horizontal position, in screen pixels.</param>
    /// <param name="y">The vertical position, in screen pixels.</param>
    /// <returns>One entry per node kind but <c>start</c>.</returns>
    public IReadOnlyList<FlowMenuItem> BuildDropMenu(double x, double y) =>
        [.. Enum.GetValues<FlowNodeKind>().Where(k => k != FlowNodeKind.Start)
            .Select(k => new FlowMenuItem(FlowTexts.KindName(k), () => Canvas.AddConnectedNodeAt(k, x, y), !Canvas.IsReadOnly))];

    private static void Invoke(System.Windows.Input.ICommand command)
    {
        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
    }
}
