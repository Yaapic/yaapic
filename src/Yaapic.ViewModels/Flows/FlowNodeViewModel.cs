using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Yaapic.Core.Flows.Canvas;
using Yaapic.Domain.Flows;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

/// <summary>A node of the flow canvas, ready to draw (canvas units).</summary>
public sealed partial class FlowNodeViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    private string _title = "";

    [ObservableProperty]
    private string _summary = "";

    [ObservableProperty]
    private double _x;

    [ObservableProperty]
    private double _y;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private FlowConnectHint _connectHint;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RunStateText))]
    private FlowNodeRunState _runState;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RunCountText))]
    private int _runCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToolTipText))]
    private bool _hasError;

    [ObservableProperty]
    private bool _hasWarning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToolTipText))]
    private string _issueText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToolTipText))]
    private string _runDetail = "";

    /// <summary>Initializes a new instance of the <see cref="FlowNodeViewModel"/> class.</summary>
    /// <param name="id">The node id.</param>
    /// <param name="kind">The node kind, which fixes the size and the ports.</param>
    public FlowNodeViewModel(Guid id, FlowNodeKind kind)
    {
        Id = id;
        Kind = kind;
        Height = FlowGeometry.NodeHeight(kind);
        var outputs = FlowPorts.OutputsOf(kind);
        var ports = new List<FlowPortViewModel>();
        if (FlowPorts.HasInput(kind))
        {
            ports.Add(new FlowPortViewModel(FlowPorts.In, "", 0, FlowGeometry.InputPortY, false));
        }

        for (var i = 0; i < outputs.Count; i++)
        {
            var label = outputs is [FlowPorts.Out] ? "" : FlowTexts.PortLabel(outputs[i]);
            var y = FlowGeometry.HeaderHeight + FlowGeometry.PortRowHeight / 2 + FlowGeometry.PortRowHeight * i;
            ports.Add(new FlowPortViewModel(outputs[i], label, FlowGeometry.NodeWidth, y, true));
        }

        Ports = ports;
    }

    /// <summary>Gets the node id.</summary>
    public Guid Id { get; }

    /// <summary>Gets the node kind.</summary>
    public FlowNodeKind Kind { get; }

    /// <summary>Gets the width, in canvas units.</summary>
    public double Width => FlowGeometry.NodeWidth;

    /// <summary>Gets the height, in canvas units.</summary>
    public double Height { get; }

    /// <summary>Gets the input port (when the kind has one) then the output ports.</summary>
    public IReadOnlyList<FlowPortViewModel> Ports { get; }

    /// <summary>Gets the run state as text (empty when there is none), for the automation status.</summary>
    public string RunStateText => RunState switch
    {
        FlowNodeRunState.Running => Strings.FlowsRunRunning,
        FlowNodeRunState.Passed => Strings.RunnerOutcomePassed,
        FlowNodeRunState.Failed => Strings.RunnerOutcomeFailed,
        FlowNodeRunState.Error => Strings.RunnerOutcomeError,
        FlowNodeRunState.Skipped => Strings.RunnerOutcomeSkipped,
        FlowNodeRunState.NotReached => Strings.FlowsRunNotReached,
        _ => "",
    };

    /// <summary>Gets the tooltip: the validation issues of the node, then the outcome of its last step.</summary>
    public string ToolTipText => string.Join("\n", new[] { IssueText, RunDetail }.Where(t => t.Length > 0));

    /// <summary>Gets the run count text, empty unless the node ran more than once.</summary>
    public string RunCountText => RunCount > 1 ? "×" + RunCount.ToString(CultureInfo.CurrentCulture) : "";

    /// <summary>Gets the accessible name, "{kind}: {name}".</summary>
    public string AccessibleName => Strings.FlowsNodeName(FlowTexts.KindName(Kind), Title);
}
