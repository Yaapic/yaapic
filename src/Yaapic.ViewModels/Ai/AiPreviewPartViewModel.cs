using CommunityToolkit.Mvvm.ComponentModel;
using Yaapic.Core.Ai;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Ai;

/// <summary>One context part of the outbound preview, with the tick box that includes it.</summary>
public sealed partial class AiPreviewPartViewModel : ObservableObject
{
    private readonly Action _changed;

    [ObservableProperty]
    private bool _isIncluded;

    internal AiPreviewPartViewModel(AiContextPart part, bool included, Action changed)
    {
        Title = part.Title;
        Text = part.Text;
        RedactionText = Strings.AiPreviewRedactions(part.Redactions);
        _isIncluded = included;
        _changed = changed;
    }

    /// <summary>Gets the part title.</summary>
    public string Title { get; }

    /// <summary>Gets the redacted text that would be sent.</summary>
    public string Text { get; }

    /// <summary>Gets "{0} values hidden".</summary>
    public string RedactionText { get; }

    partial void OnIsIncludedChanged(bool value) => _changed();
}
