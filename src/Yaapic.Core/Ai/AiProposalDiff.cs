using System.Text;
using System.Text.RegularExpressions;
using Yaapic.Core.Diff;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;

namespace Yaapic.Core.Ai;

/// <summary>One field a request proposal changes.</summary>
/// <param name="Field">The localised field name.</param>
/// <param name="Before">The current text of the field.</param>
/// <param name="After">The proposed text of the field.</param>
/// <param name="Lines">The line diff; empty when a side is too large to diff (the view then shows <paramref name="Before"/> and <paramref name="After"/>).</param>
public sealed record AiFieldChange(string Field, string Before, string After, IReadOnlyList<DiffLine> Lines);

/// <summary>Shows what a proposal changes and produces the new definition or text, so applying never does more than the review showed (ADR 0035).</summary>
public static partial class AiProposalDiff
{
    /// <summary>Lists the fields a request proposal changes; unchanged fields are omitted.</summary>
    /// <param name="current">The active request.</param>
    /// <param name="p">The proposal.</param>
    /// <returns>The changed fields, in display order.</returns>
    public static IReadOnlyList<AiFieldChange> ForRequest(HttpRequestDefinition current, RequestProposal p)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(p);
        var next = ApplyRequest(current, p);
        var changes = new List<AiFieldChange>();
        Add(changes, Strings.AiProposalFieldMethod, Method(current), Method(next));
        Add(changes, Strings.AiProposalFieldUrl, current.Url, next.Url);
        Add(changes, Strings.AiProposalFieldQuery, Pairs(current.QueryParams), Pairs(next.QueryParams));
        Add(changes, Strings.AiProposalFieldHeaders, Pairs(current.Headers), Pairs(next.Headers));
        Add(changes, Strings.AiProposalFieldBody, Body(current.Body), Body(next.Body));
        Add(changes, Strings.AiProposalFieldAuth, Auth(current.Auth), Auth(next.Auth));
        Add(changes, Strings.AiProposalFieldPre, Script(current.Scripts.PreRequest), Script(next.Scripts.PreRequest));
        Add(changes, Strings.AiProposalFieldPost, Script(current.Scripts.PostResponse), Script(next.Scripts.PostResponse));
        return changes;
    }

    /// <summary>Gets whether a proposal can be applied to a request: only HTTP requests accept it.</summary>
    /// <param name="current">The active request.</param>
    /// <returns><see langword="true"/> for an HTTP request.</returns>
    public static bool CanApplyTo(HttpRequestDefinition current)
    {
        ArgumentNullException.ThrowIfNull(current);
        return current.Protocol == RequestProtocol.Http;
    }

    /// <summary>Applies a request proposal: method, URL, parameters, headers, body, authentication and the scripts it sets are replaced.</summary>
    /// <param name="current">The active request.</param>
    /// <param name="p">The proposal.</param>
    /// <returns>The new definition; identifier, protocol, settings and options are kept, and so is the name unless it is empty.</returns>
    public static HttpRequestDefinition ApplyRequest(HttpRequestDefinition current, RequestProposal p)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(p);
        var r = p.Request;
        var auth = r.Auth with
        {
            OAuth2 = r.Auth.OAuth2 ?? current.Auth.OAuth2,
            Jwt = r.Auth.Jwt ?? current.Auth.Jwt,
            AwsV4 = r.Auth.AwsV4 ?? current.Auth.AwsV4,
            Plugin = r.Auth.Plugin ?? current.Auth.Plugin,
        };
        var scripts = current.Scripts;
        if (!r.Scripts.PreRequest.IsEmpty)
        {
            scripts = scripts.With(ScriptPhase.PreRequest, r.Scripts.PreRequest);
        }

        if (!r.Scripts.PostResponse.IsEmpty)
        {
            scripts = scripts.With(ScriptPhase.PostResponse, r.Scripts.PostResponse);
        }

        return current with
        {
            Name = string.IsNullOrWhiteSpace(current.Name) ? r.Name : current.Name,
            Method = r.Method,
            Url = r.Url,
            QueryParams = r.QueryParams,
            Headers = r.Headers,
            Body = r.Body,
            Auth = auth,
            Scripts = scripts,
        };
    }

    /// <summary>Computes the line diff of two texts.</summary>
    /// <param name="before">The current text.</param>
    /// <param name="after">The proposed text.</param>
    /// <returns>The diff lines; empty when the texts are too large to diff.</returns>
    public static IReadOnlyList<DiffLine> ForText(string before, string after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var a = LineDiff.SplitLines(before);
        var b = LineDiff.SplitLines(after);
        return (long)a.Count + b.Count > LineDiff.MaxTotalLines ? [] : LineDiff.Compute(a, b);
    }

    /// <summary>Appends a script to an existing one.</summary>
    /// <param name="current">The current script.</param>
    /// <param name="code">The code to add.</param>
    /// <returns>The current script without trailing whitespace, a blank line and the code; just the code when the current script is blank.</returns>
    public static string AppendScript(string current, string code)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(code);
        return string.IsNullOrWhiteSpace(current) ? code : current.TrimEnd() + "\n\n" + code;
    }

    /// <summary>Finds the <c>{{name}}</c> references that no known variable satisfies; <c>{{$dynamic}}</c> values are ignored.</summary>
    /// <param name="text">The text to scan.</param>
    /// <param name="known">The names of the variables in scope.</param>
    /// <returns>The distinct missing names, in order of appearance.</returns>
    public static IReadOnlyList<string> UnknownVariables(string text, IEnumerable<string> known)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(known);
        var set = known.ToHashSet(StringComparer.Ordinal);
        var result = new List<string>();
        foreach (Match m in VariableRegex().Matches(text))
        {
            var name = m.Groups[1].Value.Trim();
            if (name.Length > 0 && name[0] != '$' && !set.Contains(name) && !result.Contains(name))
            {
                result.Add(name);
            }
        }

        return result;
    }

    [GeneratedRegex(@"\{\{([^{}]+)\}\}")]
    private static partial Regex VariableRegex();

    private static void Add(List<AiFieldChange> changes, string field, string before, string after)
    {
        if (before != after)
        {
            changes.Add(new AiFieldChange(field, before, after, ForText(before, after)));
        }
    }

    private static string Method(HttpRequestDefinition r) => r.Method.ToString().ToUpperInvariant();

    private static string Script(ScriptBlock s) => s.IsEmpty ? "" : $"({s.Language})\n{s.Source}";

    private static string Pairs(IReadOnlyList<KeyValueEntry> pairs)
    {
        var sb = new StringBuilder();
        foreach (var p in pairs)
        {
            sb.Append(p.Enabled ? "" : "# ").Append(p.Key).Append(": ").AppendLine(p.Value);
        }

        return sb.ToString().TrimEnd();
    }

    private static string Body(RequestBody body)
    {
        var sb = new StringBuilder();
        sb.Append(body.Kind);
        switch (body.Kind)
        {
            case BodyKind.Raw:
                sb.Append(" (").Append(body.ContentType).Append(")\n").Append(body.Text);
                break;
            case BodyKind.GraphQl:
                sb.Append('\n').Append(body.Text);
                if (body.GraphQlVariables.Length > 0)
                {
                    sb.Append("\nVariables: ").Append(body.GraphQlVariables);
                }

                if (body.GraphQlOperationName.Length > 0)
                {
                    sb.Append("\nOperation: ").Append(body.GraphQlOperationName);
                }

                break;
            case BodyKind.UrlEncoded or BodyKind.FormData:
                foreach (var f in body.Fields)
                {
                    sb.Append('\n').Append(f.Enabled ? "" : "# ").Append(f.Key).Append(": ").Append(f.Value);
                }

                break;
            case BodyKind.Binary:
                sb.Append('\n').Append(body.FilePath);
                break;
        }

        return sb.ToString().TrimEnd();
    }

    private static string Auth(RequestAuth a)
    {
        var sb = new StringBuilder();
        sb.Append(a.Kind);
        AddLine(sb, "username", a.Username);
        AddLine(sb, "password", a.Password);
        AddLine(sb, "token", a.Token);
        AddLine(sb, "key", a.Key);
        AddLine(sb, "value", a.Value);
        if (a.Kind == AuthKind.ApiKey)
        {
            AddLine(sb, "location", a.Location.ToString());
        }

        AddLine(sb, "oauth2", a.Kind == AuthKind.OAuth2 ? a.OAuth2?.ToString() : null);
        AddLine(sb, "jwt", a.Kind == AuthKind.Jwt ? a.Jwt?.ToString() : null);
        AddLine(sb, "aws", a.Kind == AuthKind.AwsV4 ? a.AwsV4?.ToString() : null);
        AddLine(sb, "plugin", a.Kind == AuthKind.Plugin ? a.Plugin?.ToString() : null);
        return sb.ToString();
    }

    private static void AddLine(StringBuilder sb, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            sb.Append('\n').Append(name).Append(": ").Append(value);
        }
    }
}
