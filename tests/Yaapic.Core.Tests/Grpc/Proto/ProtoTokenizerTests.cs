using Yaapic.Core.Grpc.Proto;

namespace Yaapic.Core.Tests.Grpc.Proto;

public class ProtoTokenizerTests
{
    private static IReadOnlyList<ProtoToken> Tok(string text) => ProtoTokenizer.Tokenize(text, "a.proto");

    [Fact]
    public void Tokenizes_a_message_with_positions()
    {
        var tokens = Tok("message Foo {\n  int32 id = 1;\n}");

        Assert.Equal(
            [
                new(ProtoTokenKind.Identifier, "message", 1, 1),
                new(ProtoTokenKind.Identifier, "Foo", 1, 9),
                new(ProtoTokenKind.Symbol, "{", 1, 13),
                new(ProtoTokenKind.Identifier, "int32", 2, 3),
                new(ProtoTokenKind.Identifier, "id", 2, 9),
                new(ProtoTokenKind.Symbol, "=", 2, 12),
                new(ProtoTokenKind.Integer, "1", 2, 14),
                new(ProtoTokenKind.Symbol, ";", 2, 15),
                new(ProtoTokenKind.Symbol, "}", 3, 1),
                new(ProtoTokenKind.End, "", 3, 2),
            ],
            tokens);
    }

    [Fact]
    public void Reads_full_and_leading_dot_identifiers()
    {
        var tokens = Tok("google.protobuf.Empty .foo.Bar");

        Assert.Equal("google.protobuf.Empty", tokens[0].Text);
        Assert.Equal(".foo.Bar", tokens[1].Text);
        Assert.Equal(ProtoTokenKind.Identifier, tokens[1].Kind);
    }

    [Theory]
    [InlineData("42", ProtoTokenKind.Integer)]
    [InlineData("0x1F", ProtoTokenKind.Integer)]
    [InlineData("017", ProtoTokenKind.Integer)]
    [InlineData("0", ProtoTokenKind.Integer)]
    [InlineData("1.5", ProtoTokenKind.Float)]
    [InlineData(".5", ProtoTokenKind.Float)]
    [InlineData("1e3", ProtoTokenKind.Float)]
    [InlineData("2.5E-2", ProtoTokenKind.Float)]
    public void Reads_numbers(string text, ProtoTokenKind kind)
    {
        var token = Tok(text)[0];

        Assert.Equal(kind, token.Kind);
        Assert.Equal(text, token.Text);
    }

    [Theory]
    [InlineData("09")]
    [InlineData("0x")]
    [InlineData("12abc")]
    public void Rejects_bad_numbers(string text) =>
        Assert.Throws<ProtoParseException>(() => Tok(text));

    [Theory]
    [InlineData("'a\\nb'", "a\nb")]
    [InlineData("\"a\\tb\"", "a\tb")]
    [InlineData("\"\\r\"", "\r")]
    [InlineData("\"\\\\\"", "\\")]
    [InlineData("'\\''", "'")]
    [InlineData("\"\\\"\"", "\"")]
    [InlineData("\"\\x41\"", "A")]
    [InlineData("\"\\101\"", "A")]
    [InlineData("\"\\u00e9\"", "é")]
    public void Decodes_string_escapes(string literal, string expected)
    {
        var token = Tok(literal)[0];

        Assert.Equal(ProtoTokenKind.String, token.Kind);
        Assert.Equal(expected, token.Text);
    }

    [Fact]
    public void Does_not_merge_adjacent_strings() =>
        Assert.Equal(3, Tok("'a' 'b'").Count);

    [Fact]
    public void Rejects_bad_strings()
    {
        Assert.Throws<ProtoParseException>(() => Tok("\"abc"));
        Assert.Throws<ProtoParseException>(() => Tok("\"a\nb\""));
        Assert.Throws<ProtoParseException>(() => Tok("\"\\q\""));
        Assert.Throws<ProtoParseException>(() => Tok("\"\\u12\""));
    }

    [Fact]
    public void Skips_both_comment_forms()
    {
        var tokens = Tok("// one\na /* two\nlines */ b");

        Assert.Equal(["a", "b", ""], tokens.Select(t => t.Text));
        Assert.Equal(3, tokens[1].Line);
    }

    [Fact]
    public void Rejects_an_unterminated_block_comment()
    {
        var ex = Assert.Throws<ProtoParseException>(() => Tok("a\n  /* open"));

        Assert.Equal((2, 3), (ex.Line, ex.Column));
    }

    [Fact]
    public void Reports_an_invalid_character_with_its_position()
    {
        var ex = Assert.Throws<ProtoParseException>(() => Tok("a;\n  @"));

        Assert.Equal(("a.proto", 2, 3), (ex.File, ex.Line, ex.Column));
        Assert.StartsWith("a.proto:2:3: ", ex.Message);
    }

    [Fact]
    public void Counts_lines_with_crlf()
    {
        var tokens = Tok("a\r\nb\r\n  c");

        Assert.Equal([(1, 1), (2, 1), (3, 3)], tokens.Take(3).Select(t => (t.Line, t.Column)));
    }

    [Fact]
    public void Rejects_oversized_input() =>
        Assert.Throws<ProtoParseException>(() => Tok(new string(' ', ProtoTokenizer.MaxLength + 1)));
}
