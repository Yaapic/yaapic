using CommunityToolkit.Mvvm.ComponentModel;
using Yaapic.Domain.Flows;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Flows;

/// <summary>How the last run of a flow in this session ended.</summary>
public enum FlowListRun
{
    /// <summary>Not run in this session.</summary>
    None,

    /// <summary>Completed with no failed test.</summary>
    Passed,

    /// <summary>Failed, or a test failed.</summary>
    Failed,

    /// <summary>Canceled by the user.</summary>
    Canceled,
}

/// <summary>A flow in the list of the Flows section.</summary>
public sealed partial class FlowListItemViewModel : ObservableObject
{
    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private bool _isDirty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastRun))]
    [NotifyPropertyChangedFor(nameof(LastRunText))]
    private FlowListRun _lastRun;

    /// <summary>Initializes a new instance of the <see cref="FlowListItemViewModel"/> class.</summary>
    /// <param name="flow">The saved flow.</param>
    public FlowListItemViewModel(FlowDefinition flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        Id = flow.Id;
        _name = flow.Name;
    }

    /// <summary>Gets the flow identifier.</summary>
    public Guid Id { get; }

    /// <summary>Gets a value indicating whether the flow was run in this session.</summary>
    public bool HasLastRun => LastRun != FlowListRun.None;

    /// <summary>Gets the text of the last run outcome, the accessible name and tooltip of its glyph.</summary>
    public string LastRunText => LastRun switch
    {
        FlowListRun.Passed => Strings.FlowsLastRunPassed,
        FlowListRun.Failed => Strings.FlowsLastRunFailed,
        FlowListRun.Canceled => Strings.FlowsLastRunCanceled,
        _ => "",
    };

    /// <summary>Gets the flow name, which list items expose as their accessible name.</summary>
    /// <returns>The flow name.</returns>
    public override string ToString() => Name;
}
