using Windows.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Yaapic.ViewModels.Ai;

namespace Yaapic.App.WinUI.Presentation;

/// <summary>Assistant panel helpers used through <c>x:Bind</c> function binding.</summary>
public static class AssistantMap
{
    private const double LineHeight = 20;
    private const double MaxCodeHeight = 360;

    /// <summary>Gets where an entry sits: the user's messages on the right, the others full width.</summary>
    /// <param name="kind">The kind of entry.</param>
    /// <returns>The horizontal alignment.</returns>
    public static HorizontalAlignment Align(AssistantEntryKind kind) =>
        kind == AssistantEntryKind.User ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;

    /// <summary>Gets the fill of an entry: the subtle fill for the user's messages, none for the others.</summary>
    /// <param name="kind">The kind of entry.</param>
    /// <returns>A brush.</returns>
    public static Brush Fill(AssistantEntryKind kind) =>
        kind == AssistantEntryKind.User ? BrushMap.Themed("YaapicSurfaceRaisedBrush") : new SolidColorBrush(Microsoft.UI.Colors.Transparent);

    /// <summary>Gets the text brush of an entry: muted for system lines.</summary>
    /// <param name="kind">The kind of entry.</param>
    /// <returns>A brush.</returns>
    public static Brush Foreground(AssistantEntryKind kind) =>
        BrushMap.Themed(kind == AssistantEntryKind.System ? "YaapicTextSecondaryBrush" : "YaapicTextPrimaryBrush");

    /// <summary>Gets the font style of an entry: italic for system lines.</summary>
    /// <param name="kind">The kind of entry.</param>
    /// <returns>The font style.</returns>
    public static FontStyle Style(AssistantEntryKind kind) => kind == AssistantEntryKind.System ? FontStyle.Italic : FontStyle.Normal;

    /// <summary>Gets the height that shows a whole code block, up to a limit past which it scrolls.</summary>
    /// <param name="text">The code.</param>
    /// <returns>The height in dips.</returns>
    public static double CodeHeight(string text)
    {
        var lines = 1;
        foreach (var c in text)
        {
            if (c == '\n')
            {
                lines++;
            }
        }

        return Math.Min(MaxCodeHeight, lines * LineHeight + 16);
    }

    /// <summary>Gets a value indicating whether the panel can accept input and shows the conversation.</summary>
    /// <param name="ready">Whether the assistant is ready.</param>
    /// <returns>Visible when ready.</returns>
    public static Visibility WhenReady(bool ready) => ready ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Gets the preview parts as an observable list the items control can bind to.</summary>
    /// <param name="parts">The parts.</param>
    /// <returns>A collection.</returns>
    public static System.Collections.ObjectModel.ObservableCollection<AiPreviewPartViewModel> Parts(IReadOnlyList<AiPreviewPartViewModel> parts) => new(parts);

    /// <summary>Gets the segments of a message as an observable list (a read-only list cannot be marshalled in a Native AOT build).</summary>
    /// <param name="segments">The segments.</param>
    /// <returns>A collection.</returns>
    public static System.Collections.ObjectModel.ObservableCollection<AssistantSegmentViewModel> Segments(IReadOnlyList<AssistantSegmentViewModel> segments) => new(segments);

    /// <summary>Gets the changed fields of a request proposal as an observable list.</summary>
    /// <param name="fields">The fields.</param>
    /// <returns>A collection.</returns>
    public static System.Collections.ObjectModel.ObservableCollection<AiFieldChangeViewModel> Fields(IReadOnlyList<AiFieldChangeViewModel> fields) => new(fields);

    /// <summary>Gets the notes of a proposal as an observable list.</summary>
    /// <param name="notes">The notes.</param>
    /// <returns>A collection.</returns>
    public static System.Collections.ObjectModel.ObservableCollection<string> Notes(IReadOnlyList<string> notes) => new(notes);
}
