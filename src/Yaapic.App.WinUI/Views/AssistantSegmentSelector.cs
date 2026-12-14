using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Yaapic.ViewModels.Ai;

namespace Yaapic.App.WinUI.Views;

/// <summary>Picks the template of an assistant message segment, so a code editor is only created for code blocks.</summary>
public sealed partial class AssistantSegmentSelector : DataTemplateSelector
{
    /// <summary>Gets or sets the template of plain text.</summary>
    public DataTemplate? Text { get; set; }

    /// <summary>Gets or sets the template of a code block.</summary>
    public DataTemplate? Code { get; set; }

    /// <summary>Gets or sets the template of a proposal card.</summary>
    public DataTemplate? Proposal { get; set; }

    /// <summary>Gets or sets the template of an unreadable proposal.</summary>
    public DataTemplate? Invalid { get; set; }

    /// <inheritdoc/>
    protected override DataTemplate? SelectTemplateCore(object item) => item is AssistantSegmentViewModel s
        ? s.Kind switch
        {
            AssistantSegmentKind.Code => Code,
            AssistantSegmentKind.Proposal => Proposal,
            AssistantSegmentKind.Invalid => Invalid,
            _ => Text,
        }
        : Text;

    /// <inheritdoc/>
    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) => SelectTemplateCore(item);
}
