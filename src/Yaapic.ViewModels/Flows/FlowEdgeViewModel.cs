using CommunityToolkit.Mvvm.ComponentModel;
using Yaapic.Core.Flows.Canvas;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

/// <summary>An edge of the flow canvas, ready to draw (canvas units).</summary>
/// <param name="id">The edge id.</param>
/// <param name="from">The source node id.</param>
/// <param name="port">The output port of the source node.</param>
/// <param name="to">The target node id.</param>
public sealed partial class FlowEdgeViewModel(Guid id, Guid from, string port, Guid to) : ObservableObject
{
    [ObservableProperty]
    private FlowBezier _curve;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTaken))]
    [NotifyPropertyChangedFor(nameof(RunStateText))]
    private FlowEdgeRunState _runState;

    [ObservableProperty]
    private string _accessibleName = "";

    /// <summary>Gets a value indicating whether the run travelled or is travelling this edge.</summary>
    public bool IsTaken => RunState is FlowEdgeRunState.Active or FlowEdgeRunState.Taken or FlowEdgeRunState.Failed;

    /// <summary>Gets the run state as text (empty when there is none), for the automation status.</summary>
    public string RunStateText => RunState switch
    {
        FlowEdgeRunState.Active => Strings.FlowsRunRunning,
        FlowEdgeRunState.Taken => Strings.FlowsRunTaken,
        FlowEdgeRunState.Failed => Strings.FlowsRunTakenAfterFailure,
        FlowEdgeRunState.NotTaken => Strings.FlowsRunNotTaken,
        _ => "",
    };

    /// <summary>Gets the edge id.</summary>
    public Guid Id { get; } = id;

    /// <summary>Gets the source node id.</summary>
    public Guid From { get; } = from;

    /// <summary>Gets the output port of the source node.</summary>
    public string Port { get; } = port;

    /// <summary>Gets the target node id.</summary>
    public Guid To { get; } = to;
}
