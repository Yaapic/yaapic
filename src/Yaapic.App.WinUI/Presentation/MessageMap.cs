using System.Text.Json;
using FluentIcons.Common;
using Microsoft.UI.Xaml.Media;
using Yaapic.Core.Realtime;

namespace Yaapic.App.WinUI.Presentation;

/// <summary>Message log helpers used through <c>x:Bind</c> function binding.</summary>
public static class MessageMap
{
    /// <summary>Gets the icon of a message direction.</summary>
    /// <param name="direction">The direction.</param>
    /// <returns>An arrow up for sent, an arrow down for received, an info dot for system messages.</returns>
    public static Icon DirectionIcon(MessageDirection direction) => direction switch
    {
        MessageDirection.Sent => Icon.ArrowUp,
        MessageDirection.Received => Icon.ArrowDown,
        _ => Icon.Info,
    };

    /// <summary>Gets the brush of a message direction icon.</summary>
    /// <param name="direction">The direction.</param>
    /// <returns>The accent brush for sent, the success brush for received, the muted brush for system messages.</returns>
    public static Brush DirectionBrush(MessageDirection direction) => BrushMap.Themed(direction switch
    {
        MessageDirection.Sent => "YaapicAccentFillBrush",
        MessageDirection.Received => "YaapicSuccessBrush",
        _ => "YaapicTextDisabledBrush",
    });

    /// <summary>Gets the editor language for a message payload: JSON when it parses, else plain text.</summary>
    /// <param name="text">The payload text.</param>
    /// <returns>The language name.</returns>
    public static string Language(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "text";
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return "json";
        }
        catch (JsonException)
        {
            return "text";
        }
    }
}
