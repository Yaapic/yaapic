using System.Globalization;
using Yaapic.Core.Realtime;
using Yaapic.Core.Responses;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Protocols;

/// <summary>One row of the message log.</summary>
public sealed class MessageRowViewModel
{
    private const int PreviewLength = 200;

    /// <summary>Initializes a new instance of the <see cref="MessageRowViewModel"/> class.</summary>
    /// <param name="message">The message shown.</param>
    public MessageRowViewModel(SessionMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        Message = message;
        Time = message.At.ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        Preview = message.Text is { } text
            ? (text.Length > PreviewLength ? text[..PreviewLength] : text).Replace("\r\n", " ", StringComparison.Ordinal).Replace('\n', ' ').Replace('\r', ' ')
            : Strings.MessageBinary(message.Size);
        SizeText = ResponseText.FormatSize(message.Size);
    }

    /// <summary>Gets the message.</summary>
    public SessionMessage Message { get; }

    /// <summary>Gets the local time of the message, "HH:mm:ss.fff".</summary>
    public string Time { get; }

    /// <summary>Gets the direction of the message.</summary>
    public MessageDirection Direction => Message.Direction;

    /// <summary>Gets the label of the message.</summary>
    public string Label => Message.Label;

    /// <summary>Gets the one-line preview of the payload.</summary>
    public string Preview { get; }

    /// <inheritdoc/>
    /// <remarks>The text screen readers announce for the row (the list item takes its name from it).</remarks>
    public override string ToString() => $"{Time} {Preview}";

    /// <summary>Gets the display text of the original payload size.</summary>
    public string SizeText { get; }

    /// <summary>Gets whether the payload was cut to the log's limit.</summary>
    public bool IsTruncated => Message.Truncated;
}
