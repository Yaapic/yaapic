using CommunityToolkit.Mvvm.ComponentModel;
using Yaapic.Domain.Flows;

namespace Yaapic.ViewModels.Flows;

/// <summary>A flow in the list of the Flows section.</summary>
public sealed partial class FlowListItemViewModel : ObservableObject
{
    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private bool _isDirty;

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

    /// <summary>Gets the flow name, which list items expose as their accessible name.</summary>
    /// <returns>The flow name.</returns>
    public override string ToString() => Name;
}
