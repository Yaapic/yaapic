using System.Globalization;
using System.Text;
using Yaapic.Core.Grpc.Schema;
using Yaapic.Localization;

namespace Yaapic.Core.Grpc.Proto;

/// <summary>Parses one <c>.proto</c> file (proto2 or proto3) into a <see cref="ProtoFileDef"/>.</summary>
public static class ProtoParser
{
    private const int MaxFieldNumber = 536_870_911;

    private static readonly Dictionary<string, ProtoFieldType> Scalars = new(StringComparer.Ordinal)
    {
        ["double"] = ProtoFieldType.Double,
        ["float"] = ProtoFieldType.Float,
        ["int32"] = ProtoFieldType.Int32,
        ["int64"] = ProtoFieldType.Int64,
        ["uint32"] = ProtoFieldType.UInt32,
        ["uint64"] = ProtoFieldType.UInt64,
        ["sint32"] = ProtoFieldType.SInt32,
        ["sint64"] = ProtoFieldType.SInt64,
        ["fixed32"] = ProtoFieldType.Fixed32,
        ["fixed64"] = ProtoFieldType.Fixed64,
        ["sfixed32"] = ProtoFieldType.SFixed32,
        ["sfixed64"] = ProtoFieldType.SFixed64,
        ["bool"] = ProtoFieldType.Bool,
        ["string"] = ProtoFieldType.String,
        ["bytes"] = ProtoFieldType.Bytes,
    };

    /// <summary>Parses <paramref name="text"/>.</summary>
    /// <param name="text">The file content.</param>
    /// <param name="fileName">The file name, used in errors and as <see cref="ProtoFileDef.Name"/>.</param>
    /// <returns>The file and the warnings.</returns>
    /// <exception cref="ProtoParseException">The text is not a supported <c>.proto</c> file.</exception>
    public static ProtoParseResult Parse(string text, string fileName) =>
        new State(ProtoTokenizer.Tokenize(text, fileName), fileName).ParseFile();

    private sealed class State(IReadOnlyList<ProtoToken> tokens, string fileName)
    {
        private readonly List<string> _warnings = [];
        private int _pos;
        private string _syntax = "proto2";

        private ProtoToken Current => tokens[_pos];

        public ProtoParseResult ParseFile()
        {
            var package = string.Empty;
            var deps = new List<string>();
            var messages = new List<ProtoMessageDef>();
            var enums = new List<ProtoEnumDef>();
            var services = new List<ProtoServiceDef>();

            while (Current.Kind != ProtoTokenKind.End)
            {
                var t = Current;
                if (IsSymbol(";"))
                {
                    _pos++;
                }
                else if (IsWord("syntax"))
                {
                    _pos++;
                    ExpectSymbol("=");
                    var value = ExpectString();
                    if (value is not ("proto2" or "proto3"))
                    {
                        throw Error(t, Strings.ProtoUnsupportedSyntax(value));
                    }

                    _syntax = value;
                    ExpectSymbol(";");
                }
                else if (IsWord("edition"))
                {
                    throw Error(t, Strings.ProtoEditionsUnsupported);
                }
                else if (IsWord("package"))
                {
                    _pos++;
                    package = ExpectIdentifier();
                    ExpectSymbol(";");
                }
                else if (IsWord("import"))
                {
                    _pos++;
                    if (IsWord("public") || IsWord("weak"))
                    {
                        _pos++;
                    }

                    var path = ExpectString();
                    while (Current.Kind == ProtoTokenKind.String)
                    {
                        path += tokens[_pos++].Text;
                    }

                    deps.Add(path);
                    ExpectSymbol(";");
                }
                else if (IsWord("option"))
                {
                    SkipStatement();
                }
                else if (IsWord("message"))
                {
                    _pos++;
                    messages.Add(ParseMessage());
                }
                else if (IsWord("enum"))
                {
                    _pos++;
                    enums.Add(ParseEnum());
                }
                else if (IsWord("service"))
                {
                    _pos++;
                    services.Add(ParseService());
                }
                else if (IsWord("extend"))
                {
                    SkipBlock("extend", true);
                }
                else
                {
                    throw Unexpected();
                }
            }

            return new(new ProtoFileDef(fileName, package, _syntax, deps, messages, enums, services), _warnings);
        }

        private ProtoMessageDef ParseMessage()
        {
            var name = ExpectIdentifier();
            ExpectSymbol("{");
            var fields = new List<ProtoFieldDef>();
            var nested = new List<ProtoMessageDef>();
            var enums = new List<ProtoEnumDef>();
            var oneofs = new List<string>();
            var synthetic = new List<int>();

            while (!IsSymbol("}"))
            {
                if (Current.Kind == ProtoTokenKind.End)
                {
                    throw Unexpected();
                }

                if (IsSymbol(";"))
                {
                    _pos++;
                }
                else if (IsWord("message"))
                {
                    _pos++;
                    nested.Add(ParseMessage());
                }
                else if (IsWord("enum"))
                {
                    _pos++;
                    enums.Add(ParseEnum());
                }
                else if (IsWord("option") || IsWord("reserved") || IsWord("extensions"))
                {
                    SkipStatement();
                }
                else if (IsWord("extend"))
                {
                    SkipBlock("extend", true);
                }
                else if (IsWord("oneof"))
                {
                    _pos++;
                    oneofs.Add(ExpectIdentifier());
                    ParseOneofBody(fields, oneofs.Count - 1);
                }
                else if (IsWord("map") && tokens[_pos + 1] is { Kind: ProtoTokenKind.Symbol, Text: "<" })
                {
                    ParseMap(fields, nested);
                }
                else if (ParseField(true, null) is { } field)
                {
                    if (field.Proto3Optional)
                    {
                        synthetic.Add(fields.Count);
                    }

                    fields.Add(field);
                }
            }

            _pos++;
            foreach (var index in synthetic)
            {
                fields[index] = fields[index] with { OneofIndex = oneofs.Count };
                oneofs.Add("_" + fields[index].Name);
            }

            return new(name, fields, nested, enums, oneofs, false);
        }

        private void ParseOneofBody(List<ProtoFieldDef> fields, int oneof)
        {
            ExpectSymbol("{");
            while (!IsSymbol("}"))
            {
                if (Current.Kind == ProtoTokenKind.End)
                {
                    throw Unexpected();
                }

                if (IsSymbol(";"))
                {
                    _pos++;
                }
                else if (IsWord("option"))
                {
                    SkipStatement();
                }
                else if (ParseField(false, oneof) is { } f)
                {
                    fields.Add(f);
                }
            }

            _pos++;
        }

        /// <summary>Parses a field; null when it was skipped (group).</summary>
        private ProtoFieldDef? ParseField(bool allowLabel, int? oneof)
        {
            var repeated = false;
            var optional = false;
            if (allowLabel && Current.Kind == ProtoTokenKind.Identifier
                && Current.Text is "optional" or "repeated" or "required"
                && tokens[_pos + 1].Kind == ProtoTokenKind.Identifier)
            {
                repeated = Current.Text == "repeated";
                optional = Current.Text == "optional" && _syntax == "proto3";
                _pos++;
            }

            var typeName = ExpectIdentifier();
            if (typeName == "group")
            {
                SkipBlock("group", false);
                return null;
            }

            var name = ExpectIdentifier();
            ExpectSymbol("=");
            var number = ExpectFieldNumber();
            var (json, packed) = ParseFieldOptions();
            ExpectSymbol(";");
            return Scalars.TryGetValue(typeName, out var scalar)
                ? new(name, number, repeated, scalar, null, oneof, json, packed, optional)
                : new(name, number, repeated, null, typeName, oneof, json, packed, optional);
        }

        private void ParseMap(List<ProtoFieldDef> fields, List<ProtoMessageDef> nested)
        {
            _pos += 2;
            var keyName = ExpectIdentifier();
            ExpectSymbol(",");
            var valueName = ExpectIdentifier();
            ExpectSymbol(">");
            var name = ExpectIdentifier();
            ExpectSymbol("=");
            var number = ExpectFieldNumber();
            var (json, packed) = ParseFieldOptions();
            ExpectSymbol(";");

            var entry = EntryName(name);
            nested.Add(new(entry, [MapPart("key", 1, keyName), MapPart("value", 2, valueName)], [], [], [], true));
            fields.Add(new(name, number, true, null, entry, null, json, packed, false));
        }

        private static ProtoFieldDef MapPart(string name, int number, string type) =>
            Scalars.TryGetValue(type, out var scalar)
                ? new(name, number, false, scalar, null, null, null, null, false)
                : new(name, number, false, null, type, null, null, null, false);

        /// <summary>The protoc map entry name: <c>foo_bar</c> gives <c>FooBarEntry</c>.</summary>
        private static string EntryName(string field)
        {
            var sb = new StringBuilder();
            var upper = true;
            foreach (var c in field)
            {
                if (c == '_')
                {
                    upper = true;
                }
                else
                {
                    sb.Append(upper ? char.ToUpperInvariant(c) : c);
                    upper = false;
                }
            }

            return sb.Append("Entry").ToString();
        }

        private (string? Json, bool? Packed) ParseFieldOptions()
        {
            string? json = null;
            bool? packed = null;
            if (!IsSymbol("["))
            {
                return (json, packed);
            }

            _pos++;
            while (true)
            {
                var nameToken = Current;
                var plain = nameToken.Kind == ProtoTokenKind.Identifier && tokens[_pos + 1] is { Kind: ProtoTokenKind.Symbol, Text: "=" };
                while (!IsSymbol("="))
                {
                    if (Current.Kind == ProtoTokenKind.End || IsSymbol(";"))
                    {
                        throw Unexpected("=");
                    }

                    _pos++;
                }

                _pos++;
                var valueToken = Current;
                SkipValue(",", "]");
                if (plain && nameToken.Text == "json_name" && valueToken.Kind == ProtoTokenKind.String)
                {
                    json = valueToken.Text;
                }
                else if (plain && nameToken.Text == "packed" && valueToken.Kind == ProtoTokenKind.Identifier)
                {
                    packed = valueToken.Text == "true";
                }

                if (IsSymbol(","))
                {
                    _pos++;
                    continue;
                }

                ExpectSymbol("]");
                return (json, packed);
            }
        }

        private ProtoEnumDef ParseEnum()
        {
            var name = ExpectIdentifier();
            ExpectSymbol("{");
            var values = new List<(string Name, int Number)>();
            while (!IsSymbol("}"))
            {
                if (Current.Kind == ProtoTokenKind.End)
                {
                    throw Unexpected();
                }

                if (IsSymbol(";"))
                {
                    _pos++;
                }
                else if (IsWord("option") || IsWord("reserved"))
                {
                    SkipStatement();
                }
                else
                {
                    var valueName = ExpectIdentifier();
                    ExpectSymbol("=");
                    var negative = IsSymbol("-");
                    if (negative || IsSymbol("+"))
                    {
                        _pos++;
                    }

                    var number = ParseInteger(Current, int.MaxValue + 1L) ?? throw Unexpected(Strings.ProtoNumberWord);
                    _pos++;
                    values.Add((valueName, (int)(negative ? -number : number)));
                    if (IsSymbol("["))
                    {
                        _pos++;
                        SkipValue("]");
                        _pos++;
                    }

                    ExpectSymbol(";");
                }
            }

            _pos++;
            return new(name, values);
        }

        private ProtoServiceDef ParseService()
        {
            var name = ExpectIdentifier();
            ExpectSymbol("{");
            var methods = new List<ProtoMethodDef>();
            while (!IsSymbol("}"))
            {
                if (Current.Kind == ProtoTokenKind.End)
                {
                    throw Unexpected();
                }

                if (IsSymbol(";"))
                {
                    _pos++;
                }
                else if (IsWord("option"))
                {
                    SkipStatement();
                }
                else if (IsWord("rpc"))
                {
                    _pos++;
                    var method = ExpectIdentifier();
                    ExpectSymbol("(");
                    var (input, clientStream) = ParseRpcType();
                    ExpectSymbol(")");
                    if (!IsWord("returns"))
                    {
                        throw Unexpected("returns");
                    }

                    _pos++;
                    ExpectSymbol("(");
                    var (output, serverStream) = ParseRpcType();
                    ExpectSymbol(")");
                    methods.Add(new(method, input, output, clientStream, serverStream));
                    if (IsSymbol("{"))
                    {
                        SkipBraces();
                    }
                    else
                    {
                        ExpectSymbol(";");
                    }
                }
                else
                {
                    throw Unexpected();
                }
            }

            _pos++;
            return new(name, methods);
        }

        private (string Type, bool Stream) ParseRpcType()
        {
            var stream = IsWord("stream") && tokens[_pos + 1].Kind == ProtoTokenKind.Identifier;
            if (stream)
            {
                _pos++;
            }

            return (ExpectIdentifier(), stream);
        }

        /// <summary>Skips the statement at the cursor up to and including its <c>;</c> (braces nest).</summary>
        private void SkipStatement()
        {
            var depth = 0;
            while (true)
            {
                if (Current.Kind == ProtoTokenKind.End)
                {
                    throw Unexpected(";");
                }

                var token = tokens[_pos++];
                if (token.Kind != ProtoTokenKind.Symbol)
                {
                    continue;
                }

                if (token.Text == "{")
                {
                    depth++;
                }
                else if (token.Text == "}")
                {
                    depth--;
                }
                else if (token.Text == ";" && depth <= 0)
                {
                    return;
                }
            }
        }

        /// <summary>Skips an option value up to (not including) one of <paramref name="stops"/> outside braces.</summary>
        private void SkipValue(params string[] stops)
        {
            var depth = 0;
            while (true)
            {
                var token = Current;
                if (token.Kind == ProtoTokenKind.End)
                {
                    throw Unexpected(stops[0]);
                }

                if (token.Kind == ProtoTokenKind.Symbol)
                {
                    if (depth == 0 && stops.Contains(token.Text))
                    {
                        return;
                    }

                    if (token.Text == "{")
                    {
                        depth++;
                    }
                    else if (token.Text == "}")
                    {
                        depth--;
                    }
                }

                _pos++;
            }
        }

        /// <summary>Skips <c>{ ... }</c> at the cursor.</summary>
        private void SkipBraces()
        {
            ExpectSymbol("{");
            var depth = 1;
            while (depth > 0)
            {
                if (Current.Kind == ProtoTokenKind.End)
                {
                    throw Unexpected("}");
                }

                var token = tokens[_pos++];
                if (token.Kind == ProtoTokenKind.Symbol)
                {
                    depth += token.Text == "{" ? 1 : token.Text == "}" ? -1 : 0;
                }
            }
        }

        /// <summary>Skips an <c>extend</c> block or a <c>group</c> field (up to and including its body) and records a warning.</summary>
        private void SkipBlock(string what, bool skipKeyword)
        {
            var line = Current.Line;
            if (skipKeyword)
            {
                _pos++;
            }

            while (!IsSymbol("{"))
            {
                if (Current.Kind == ProtoTokenKind.End || IsSymbol(";"))
                {
                    throw Unexpected("{");
                }

                _pos++;
            }

            SkipBraces();
            _warnings.Add(Strings.ProtoSkipped(fileName, line, what));
        }

        private int ExpectFieldNumber()
        {
            var token = Current;
            var number = ParseInteger(token, MaxFieldNumber);
            if (number is null or < 1)
            {
                throw Error(token, Strings.ProtoInvalidFieldNumber(token.Text));
            }

            _pos++;
            return (int)number.Value;
        }

        private static long? ParseInteger(ProtoToken token, long max)
        {
            if (token.Kind != ProtoTokenKind.Integer)
            {
                return null;
            }

            var s = token.Text;
            long n;
            var ok = s.Length > 2 && s[0] == '0' && s[1] is 'x' or 'X'
                ? long.TryParse(s.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out n)
                : s.Length > 1 && s[0] == '0'
                    ? TryOctal(s, out n)
                    : long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n);
            return ok && n <= max ? n : null;
        }

        private static bool TryOctal(string s, out long value)
        {
            value = 0;
            foreach (var c in s)
            {
                if (value > long.MaxValue / 16)
                {
                    return false;
                }

                value = (value * 8) + (c - '0');
            }

            return true;
        }

        private bool IsSymbol(string text) => Current.Kind == ProtoTokenKind.Symbol && Current.Text == text;

        private bool IsWord(string text) => Current.Kind == ProtoTokenKind.Identifier && Current.Text == text;

        private void ExpectSymbol(string text)
        {
            if (!IsSymbol(text))
            {
                throw Unexpected(text);
            }

            _pos++;
        }

        private string ExpectIdentifier()
        {
            if (Current.Kind != ProtoTokenKind.Identifier)
            {
                throw Unexpected(Strings.ProtoNameWord);
            }

            return tokens[_pos++].Text;
        }

        private string ExpectString()
        {
            if (Current.Kind != ProtoTokenKind.String)
            {
                throw Unexpected(Strings.ProtoStringWord);
            }

            return tokens[_pos++].Text;
        }

        private ProtoParseException Unexpected(string? expected = null)
        {
            var found = Current.Kind == ProtoTokenKind.End ? Strings.ProtoEndOfFile : Current.Text;
            return Error(Current, expected is null ? Strings.ProtoUnexpectedToken(found) : Strings.ProtoExpected(expected, found));
        }

        private ProtoParseException Error(ProtoToken at, string message) => new(fileName, at.Line, at.Column, message);
    }
}
