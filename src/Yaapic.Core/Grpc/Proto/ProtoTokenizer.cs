using System.Globalization;
using System.Text;
using Yaapic.Localization;

namespace Yaapic.Core.Grpc.Proto;

/// <summary>Splits <c>.proto</c> text into tokens.</summary>
public static class ProtoTokenizer
{
    /// <summary>The largest accepted input, in characters.</summary>
    public const int MaxLength = 4 * 1024 * 1024;

    private const string Symbols = "=;{}[](),<>:-+";

    /// <summary>Tokenizes <paramref name="text"/>; the last token is always <see cref="ProtoTokenKind.End"/>.</summary>
    /// <param name="text">The file content.</param>
    /// <param name="fileName">The file name, used in errors.</param>
    /// <returns>The tokens.</returns>
    /// <exception cref="ProtoParseException">The text is too large or has an invalid character, string, number or comment.</exception>
    public static IReadOnlyList<ProtoToken> Tokenize(string text, string fileName)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > MaxLength)
        {
            throw new ProtoParseException(fileName, 1, 1, Strings.ProtoFileTooLarge);
        }

        var tokens = new List<ProtoToken>();
        var line = 1;
        var lineStart = 0;
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            var column = i - lineStart + 1;
            if (c == '\n')
            {
                line++;
                lineStart = ++i;
            }
            else if (char.IsWhiteSpace(c))
            {
                i++;
            }
            else if (c == '/' && Peek(text, i + 1) == '/')
            {
                while (i < text.Length && text[i] != '\n')
                {
                    i++;
                }
            }
            else if (c == '/' && Peek(text, i + 1) == '*')
            {
                var end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    throw new ProtoParseException(fileName, line, column, Strings.ProtoUnterminatedComment);
                }

                for (var k = i; k < end; k++)
                {
                    if (text[k] == '\n')
                    {
                        line++;
                        lineStart = k + 1;
                    }
                }

                i = end + 2;
            }
            else if (IsIdentStart(c) || (c == '.' && IsIdentStart(Peek(text, i + 1))))
            {
                var start = i++;
                while (i < text.Length && (IsIdentStart(text[i]) || char.IsAsciiDigit(text[i]) || text[i] == '.'))
                {
                    i++;
                }

                tokens.Add(new(ProtoTokenKind.Identifier, text[start..i], line, column));
            }
            else if (char.IsAsciiDigit(c) || (c == '.' && char.IsAsciiDigit(Peek(text, i + 1))))
            {
                var start = i;
                var kind = ScanNumber(text, ref i);
                var literal = text[start..i];
                if (IsIdentStart(Peek(text, i)) || Peek(text, i) == '.' || !IsValidNumber(literal, kind))
                {
                    throw new ProtoParseException(fileName, line, column, Strings.ProtoInvalidNumber(literal));
                }

                tokens.Add(new(kind, literal, line, column));
            }
            else if (c is '"' or '\'')
            {
                var start = i++;
                var sb = new StringBuilder();
                while (true)
                {
                    if (i >= text.Length || text[i] == '\n')
                    {
                        throw new ProtoParseException(fileName, line, column, Strings.ProtoUnterminatedString);
                    }

                    if (text[i] == c)
                    {
                        i++;
                        break;
                    }

                    if (text[i] == '\\')
                    {
                        var escapeAt = i;
                        sb.Append(ReadEscape(text, ref i)
                            ?? throw new ProtoParseException(fileName, line, escapeAt - lineStart + 1, Strings.ProtoInvalidEscape(text.Substring(escapeAt, Math.Min(2, text.Length - escapeAt)))));
                    }
                    else
                    {
                        sb.Append(text[i++]);
                    }
                }

                tokens.Add(new(ProtoTokenKind.String, sb.ToString(), line, column));
            }
            else if (Symbols.Contains(c, StringComparison.Ordinal))
            {
                tokens.Add(new(ProtoTokenKind.Symbol, c.ToString(), line, column));
                i++;
            }
            else
            {
                throw new ProtoParseException(fileName, line, column, Strings.ProtoUnexpectedCharacter(c));
            }
        }

        tokens.Add(new(ProtoTokenKind.End, string.Empty, line, text.Length - lineStart + 1));
        return tokens;
    }

    private static char Peek(string text, int i) => i < text.Length ? text[i] : '\0';

    private static bool IsIdentStart(char c) => char.IsAsciiLetter(c) || c == '_';

    private static ProtoTokenKind ScanNumber(string text, ref int i)
    {
        if (text[i] == '0' && Peek(text, i + 1) is 'x' or 'X')
        {
            i += 2;
            SkipWhile(text, ref i, char.IsAsciiHexDigit);
            return ProtoTokenKind.Integer;
        }

        var isFloat = false;
        SkipWhile(text, ref i, char.IsAsciiDigit);
        if (Peek(text, i) == '.')
        {
            isFloat = true;
            i++;
            SkipWhile(text, ref i, char.IsAsciiDigit);
        }

        if (Peek(text, i) is 'e' or 'E')
        {
            isFloat = true;
            i++;
            if (Peek(text, i) is '+' or '-')
            {
                i++;
            }

            SkipWhile(text, ref i, char.IsAsciiDigit);
        }

        return isFloat ? ProtoTokenKind.Float : ProtoTokenKind.Integer;
    }

    private static void SkipWhile(string text, ref int i, Func<char, bool> predicate)
    {
        while (i < text.Length && predicate(text[i]))
        {
            i++;
        }
    }

    private static bool IsValidNumber(string literal, ProtoTokenKind kind)
    {
        if (kind == ProtoTokenKind.Float)
        {
            return double.TryParse(literal, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
        }

        if (literal.Length > 1 && literal[0] == '0')
        {
            return literal.Length > 2 && literal[1] is 'x' or 'X' || literal.All(ch => ch is >= '0' and <= '7');
        }

        return true;
    }

    /// <summary>Decodes the escape at <paramref name="i"/> (a backslash); null when it is invalid.</summary>
    private static string? ReadEscape(string text, ref int i)
    {
        i++;
        var e = Peek(text, i++);
        switch (e)
        {
            case 'n': return "\n";
            case 't': return "\t";
            case 'r': return "\r";
            case 'a': return "\a";
            case 'b': return "\b";
            case 'f': return "\f";
            case 'v': return "\v";
            case '\\' or '\'' or '"' or '?': return e.ToString();
            case 'x' or 'X': return ReadDigits(text, ref i, 1, 2, 16, char.IsAsciiHexDigit);
            case 'u': return ReadDigits(text, ref i, 4, 4, 16, char.IsAsciiHexDigit);
            case >= '0' and <= '7':
                i--;
                return ReadDigits(text, ref i, 1, 3, 8, ch => ch is >= '0' and <= '7');
            default: return null;
        }
    }

    private static string? ReadDigits(string text, ref int i, int min, int max, int radix, Func<char, bool> isDigit)
    {
        var start = i;
        while (i < text.Length && i - start < max && isDigit(text[i]))
        {
            i++;
        }

        return i - start < min ? null : ((char)Convert.ToInt32(text.Substring(start, i - start), radix)).ToString();
    }
}
