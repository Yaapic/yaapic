using System.Globalization;
using System.Text;
using System.Text.Json;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.Core.Realtime;

/// <summary>What connectors throw when a connect fails.</summary>
public sealed class RealtimeConnectException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="RealtimeConnectException"/> class.</summary>
    /// <param name="message">The message.</param>
    /// <param name="httpStatus">The HTTP status of the refused handshake, if any.</param>
    /// <param name="bodyExcerpt">The start of the response body, if any.</param>
    public RealtimeConnectException(string message, int? httpStatus = null, string? bodyExcerpt = null)
        : base(message)
    {
        HttpStatus = httpStatus;
        BodyExcerpt = bodyExcerpt;
    }

    /// <summary>Gets the HTTP status of the refused handshake.</summary>
    public int? HttpStatus { get; }

    /// <summary>Gets the start of the response body.</summary>
    public string? BodyExcerpt { get; }
}

/// <summary>The outcome of <see cref="PayloadCodec.Encode"/>: a text, bytes, or an error.</summary>
/// <param name="Text">The text to send.</param>
/// <param name="Binary">The bytes to send.</param>
/// <param name="Error">The error, when the payload is invalid.</param>
public sealed record PayloadEncodeResult(string? Text, byte[]? Binary, string? Error);

/// <summary>Encodes composer payloads and renders received ones (ADR 0024).</summary>
public static class PayloadCodec
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>Encodes what the user typed.</summary>
    /// <param name="text">The typed text.</param>
    /// <param name="format">The composer format.</param>
    /// <returns>The text or bytes to send, or the error.</returns>
    public static PayloadEncodeResult Encode(string text, MessageFormat format)
    {
        ArgumentNullException.ThrowIfNull(text);
        switch (format)
        {
            case MessageFormat.Json:
                try
                {
                    using var doc = JsonDocument.Parse(text);
                    return new PayloadEncodeResult(text, null, null);
                }
                catch (JsonException e)
                {
                    return new PayloadEncodeResult(null, null, Strings.PayloadInvalidJson(e.Message));
                }

            case MessageFormat.Base64:
                var bytes = new byte[text.Length];
                return Convert.TryFromBase64String(text.Trim(), bytes, out var written)
                    ? new PayloadEncodeResult(null, bytes[..written], null)
                    : new PayloadEncodeResult(null, null, Strings.PayloadInvalidBase64);

            default:
                return new PayloadEncodeResult(text, null, null);
        }
    }

    /// <summary>Indents JSON.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The indented JSON when <paramref name="text"/> parses, else <paramref name="text"/>.</returns>
    public static string Pretty(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        try
        {
            using var doc = JsonDocument.Parse(text);
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                doc.RootElement.WriteTo(writer);
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (JsonException)
        {
            return text;
        }
    }

    /// <summary>Renders bytes as a hex dump, 16 per line: offset, hex pairs, ASCII.</summary>
    /// <param name="data">The bytes.</param>
    /// <param name="maxBytes">The number of bytes to show at most.</param>
    /// <returns>The dump, lines separated by a line feed.</returns>
    public static string HexDump(ReadOnlySpan<byte> data, int maxBytes = 4096)
    {
        var shown = data[..Math.Min(data.Length, maxBytes)];
        var sb = new StringBuilder();
        for (var offset = 0; offset < shown.Length; offset += 16)
        {
            var line = shown[offset..Math.Min(shown.Length, offset + 16)];
            if (offset > 0)
            {
                sb.Append('\n');
            }

            sb.Append(offset.ToString("x8", CultureInfo.InvariantCulture)).Append("  ");
            for (var i = 0; i < 16; i++)
            {
                sb.Append(i < line.Length ? line[i].ToString("x2", CultureInfo.InvariantCulture) : "  ").Append(' ');
            }

            sb.Append(' ');
            foreach (var b in line)
            {
                sb.Append(b is >= 0x20 and < 0x7F ? (char)b : '.');
            }
        }

        return sb.ToString();
    }

    /// <summary>Decodes UTF-8 strictly.</summary>
    /// <param name="data">The bytes.</param>
    /// <param name="text">The decoded text, empty on failure.</param>
    /// <returns>Whether the bytes are valid UTF-8.</returns>
    public static bool TryDecodeUtf8(ReadOnlySpan<byte> data, out string text)
    {
        try
        {
            text = StrictUtf8.GetString(data);
            return true;
        }
        catch (DecoderFallbackException)
        {
            text = string.Empty;
            return false;
        }
    }
}
