using System.Text.Json;
using System.Text.Json.Serialization;
using Yaapic.Core.Scripting;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;

namespace Yaapic.Core.Ai;

internal sealed class AiPairDto
{
    public string? Name { get; set; }

    public string? Value { get; set; }
}

internal sealed class AiBodyDto
{
    public string? Kind { get; set; }

    public string? Text { get; set; }

    public List<AiPairDto?>? Fields { get; set; }
}

internal sealed class AiAuthDto
{
    public string? Kind { get; set; }

    public string? Username { get; set; }

    public string? Password { get; set; }

    public string? Token { get; set; }

    public string? Key { get; set; }

    public string? Value { get; set; }

    public string? Location { get; set; }
}

internal sealed class AiRequestDto
{
    public string? Name { get; set; }

    public string? Method { get; set; }

    public string? Url { get; set; }

    public List<AiPairDto?>? Query { get; set; }

    public List<AiPairDto?>? Headers { get; set; }

    public AiBodyDto? Body { get; set; }

    public AiAuthDto? Auth { get; set; }

    public string? PreRequestScript { get; set; }

    public string? PostResponseScript { get; set; }
}

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(AiRequestDto))]
internal sealed partial class AiProposalJsonContext : JsonSerializerContext;

/// <summary>Splits a completed assistant answer into text, code and proposals.</summary>
public static class AiProposalParser
{
    private sealed class ReadError(string message) : Exception(message);

    /// <summary>Parses an answer.</summary>
    /// <param name="answer">The answer text.</param>
    /// <param name="scriptLanguage">The script language of the active request.</param>
    /// <param name="defaultPhase">The phase a proposed script is meant for.</param>
    /// <returns>The segments, in answer order.</returns>
    public static IReadOnlyList<AiAnswerSegment> Parse(string answer, ScriptLanguage scriptLanguage, ScriptPhase defaultPhase)
    {
        ArgumentNullException.ThrowIfNull(answer);
        var lines = answer.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var result = new List<AiAnswerSegment>();
        var text = new List<string>();
        var seen = new HashSet<string>();
        var i = 0;
        while (i < lines.Length)
        {
            if (!TryOpen(lines[i], out var fence, out var info))
            {
                text.Add(lines[i++]);
                continue;
            }

            var end = i + 1;
            while (end < lines.Length && !IsClose(lines[end], fence))
            {
                end++;
            }

            if (end == lines.Length)
            {
                // Stopped answer: the unterminated fence is plain text.
                text.AddRange(lines[i..]);
                break;
            }

            FlushText(text, result);
            var code = string.Join('\n', lines[(i + 1)..end]);
            result.Add(Block(info, code, scriptLanguage, defaultPhase, seen));
            i = end + 1;
        }

        FlushText(text, result);
        return result;
    }

    private static void FlushText(List<string> text, List<AiAnswerSegment> result)
    {
        var joined = string.Join('\n', text).Trim('\n');
        text.Clear();
        if (!string.IsNullOrWhiteSpace(joined))
        {
            result.Add(new AiTextSegment(joined));
        }
    }

    private static bool TryOpen(string line, out string fence, out string info)
    {
        fence = info = "";
        var t = line.TrimStart(' ');
        if (line.Length - t.Length > 3 || t.Length < 3 || (t[0] != '`' && t[0] != '~'))
        {
            return false;
        }

        var n = 0;
        while (n < t.Length && t[n] == t[0])
        {
            n++;
        }

        if (n < 3)
        {
            return false;
        }

        fence = new string(t[0], n);
        var rest = t[n..].Trim();
        info = rest.Split([' ', '\t'], 2)[0];
        return true;
    }

    private static bool IsClose(string line, string fence)
    {
        var t = line.Trim();
        return t.Length >= fence.Length && t.All(c => c == fence[0]);
    }

    private static AiAnswerSegment Block(string info, string code, ScriptLanguage scriptLanguage, ScriptPhase phase, HashSet<string> seen)
    {
        var lang = info.ToLowerInvariant();
        switch (lang)
        {
            case "yaapic-request":
                if (seen.Contains("request"))
                {
                    return new AiCodeSegment(info, code);
                }

                try
                {
                    var proposal = ReadRequest(code, scriptLanguage);
                    seen.Add("request");
                    return new AiProposalSegment(proposal);
                }
                catch (ReadError e)
                {
                    return new AiInvalidProposalSegment(code, Strings.AiProposalInvalid(e.Message));
                }

            case "javascript" or "js" or "lua":
                var blockLanguage = lang == "lua" ? ScriptLanguage.Lua : ScriptLanguage.JavaScript;
                if (blockLanguage != scriptLanguage)
                {
                    return new AiCodeSegment(info, code) { Note = Strings.AiProposalWrongLanguage(Name(blockLanguage), Name(scriptLanguage)) };
                }

                if (!seen.Add("script"))
                {
                    return new AiCodeSegment(info, code);
                }

                var (converted, warnings) = Convert(code, scriptLanguage);
                return new AiProposalSegment(new ScriptProposal(scriptLanguage, phase, converted, warnings));

            case "markdown" or "md":
                return seen.Add("doc") ? new AiProposalSegment(new DocumentationProposal(code)) : new AiCodeSegment(info, code);

            default:
                return new AiCodeSegment(info, code);
        }
    }

    private static string Name(ScriptLanguage language) => language == ScriptLanguage.Lua ? "Lua" : "JavaScript";

    private static (string Code, List<string> Warnings) Convert(string code, ScriptLanguage language)
    {
        if (language != ScriptLanguage.JavaScript || !code.Contains("pm.", StringComparison.Ordinal))
        {
            return (code, []);
        }

        var r = ScriptConverter.Convert(code, ScriptDialect.Postman, language);
        return (r.Text, [.. r.Findings.Select(f => f.Member.Length == 0 ? f.Reason : $"{f.Member}: {f.Reason}")]);
    }

    private static RequestProposal ReadRequest(string json, ScriptLanguage language)
    {
        AiRequestDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(json, AiProposalJsonContext.Default.AiRequestDto);
        }
        catch (JsonException)
        {
            throw new ReadError(Strings.AiProposalBadJson);
        }

        if (dto is null)
        {
            throw new ReadError(Strings.AiProposalBadJson);
        }

        var methodText = dto.Method?.Trim() ?? "";
        HttpMethodKind method;
        switch (methodText.ToUpperInvariant())
        {
            case "GET": method = HttpMethodKind.Get; break;
            case "POST": method = HttpMethodKind.Post; break;
            case "PUT": method = HttpMethodKind.Put; break;
            case "PATCH": method = HttpMethodKind.Patch; break;
            case "DELETE": method = HttpMethodKind.Delete; break;
            case "HEAD": method = HttpMethodKind.Head; break;
            case "OPTIONS": method = HttpMethodKind.Options; break;
            default: throw new ReadError(Strings.AiProposalBadMethod(methodText));
        }

        var url = dto.Url?.Trim() ?? "";
        if (url.Length == 0)
        {
            throw new ReadError(Strings.AiProposalEmptyUrl);
        }

        var notes = new List<string>();
        var (pre, preWarnings) = Convert(dto.PreRequestScript ?? "", language);
        var (post, postWarnings) = Convert(dto.PostResponseScript ?? "", language);
        notes.AddRange(preWarnings);
        notes.AddRange(postWarnings);

        var request = HttpRequestDefinition.Create(string.IsNullOrWhiteSpace(dto.Name) ? url : dto.Name) with
        {
            Method = method,
            Url = url,
            QueryParams = Entries(dto.Query),
            Headers = Entries(dto.Headers),
            Body = ReadBody(dto.Body),
            Auth = ReadAuth(dto.Auth),
            Scripts = new ScriptSet(new(language, pre), new(language, post)),
        };
        return new RequestProposal(request, notes);
    }

    private static List<KeyValueEntry> Entries(List<AiPairDto?>? pairs) =>
        [.. (pairs ?? []).OfType<AiPairDto>().Select(p => new KeyValueEntry(p.Name ?? "", p.Value ?? ""))];

    private static RequestBody ReadBody(AiBodyDto? body)
    {
        var kind = body?.Kind?.Trim() ?? "none";
        var text = body?.Text ?? "";
        var fields = (body?.Fields ?? []).OfType<AiPairDto>().Select(p => new FormField(p.Name ?? "", p.Value ?? "")).ToList();
        return kind.ToLowerInvariant() switch
        {
            "none" => RequestBody.None,
            "json" => RequestBody.Raw(RawContentType.Json, text),
            "text" => RequestBody.Raw(RawContentType.Text, text),
            "xml" => RequestBody.Raw(RawContentType.Xml, text),
            "form" => RequestBody.FormData(fields),
            "urlencoded" => RequestBody.UrlEncoded(fields),
            _ => throw new ReadError(Strings.AiProposalBadBodyKind(kind)),
        };
    }

    private static RequestAuth ReadAuth(AiAuthDto? auth)
    {
        var kind = auth?.Kind?.Trim() ?? "none";
        if (auth is null)
        {
            return RequestAuth.None;
        }

        var none = RequestAuth.None;
        switch (kind.ToLowerInvariant())
        {
            case "none":
                return none;
            case "basic":
                return none with { Kind = AuthKind.Basic, Username = auth.Username ?? "", Password = auth.Password ?? "" };
            case "bearer":
                return none with { Kind = AuthKind.Bearer, Token = auth.Token ?? "" };
            case "apikey":
                var location = auth.Location?.Trim().ToLowerInvariant() switch
                {
                    null or "" or "header" => ApiKeyLocation.Header,
                    "query" => ApiKeyLocation.Query,
                    var other => throw new ReadError(Strings.AiProposalBadLocation(other)),
                };
                return none with { Kind = AuthKind.ApiKey, Key = auth.Key ?? "", Value = auth.Value ?? "", Location = location };
            default:
                throw new ReadError(Strings.AiProposalBadAuthKind(kind));
        }
    }
}
