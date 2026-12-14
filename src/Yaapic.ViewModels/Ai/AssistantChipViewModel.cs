using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Ai;

namespace Yaapic.ViewModels.Ai;

/// <summary>A context part the next message attaches, removable for that message only.</summary>
public sealed class AssistantChipViewModel
{
    /// <summary>Initializes a new instance.</summary>
    /// <param name="part">The part.</param>
    /// <param name="remove">Called when the user removes the chip.</param>
    public AssistantChipViewModel(AiContextPart part, Action<AssistantChipViewModel> remove)
    {
        Part = part;
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    /// <summary>Gets the part.</summary>
    public AiContextPart Part { get; }

    /// <summary>Gets the chip title.</summary>
    public string Title => Part.Title;

    /// <summary>Gets the command removing the part from the next message.</summary>
    public IRelayCommand RemoveCommand { get; }
}
