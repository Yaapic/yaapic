using System.Text;
using Yaapic.Core.Realtime;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;

namespace Yaapic.Core.Ai;

/// <summary>Turns requests, responses, tests, scripts and folders into redacted, minimal text parts (ADR 0036).</summary>
/// <param name="redactor">The redactor applied to every text.</param>
public sealed class AiContextBuilder(AiRedactor redactor)
{
    /// <summary>Renders the saved definition of a request, with its <c>{{templates}}</c> kept.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The part.</returns>
    public AiContextPart ForRequest(HttpRequestDefinition request)
    {
        var n = 0;
        var sb = new StringBuilder();
        sb.Append("Name: ").AppendLine(redactor.RedactText(request.Name, ref n));
        sb.Append("Protocol: ").AppendLine(request.Protocol.ToString());
        sb.Append("Method: ").AppendLine(request.Method.ToString().ToUpperInvariant());
        sb.Append("URL: ").AppendLine(redactor.RedactText(request.Url, ref n));
        AppendPairs(sb, "Query:", request.QueryParams, ref n);
        AppendPairs(sb, "Headers:", request.Headers, ref n);
        AppendAuth(sb, request.Auth, ref n);
        AppendBody(sb, request.Body, ref n);
        AppendProtocolOptions(sb, request, ref n);
        AppendScript(sb, "Pre-request script", request.Scripts.PreRequest, ref n);
        AppendScript(sb, "Post-response script", request.Scripts.PostResponse, ref n);
        sb.AppendLine("Settings:");
        sb.Append("  timeout: ").Append(request.Settings.TimeoutSeconds).AppendLine(" s");
        sb.Append("  redirects: ").AppendLine(request.Settings.FollowRedirects ? "follow" : "do not follow");
        sb.Append("  http version: ").AppendLine(request.Settings.HttpVersion.ToString());
        return Part(AiContextKind.Request, Strings.AiContextRequestTitle(request.Name), sb, n);
    }

    /// <summary>Renders a response: status, timing, headers and a body excerpt.</summary>
    /// <param name="response">The response.</param>
    /// <param name="excerptBytes">The maximum number of body bytes sent; 0 sends no body.</param>
    /// <returns>The part.</returns>
    public AiContextPart ForResponse(HttpResponseData response, int excerptBytes)
    {
        var n = 0;
        var sb = new StringBuilder();
        sb.Append("Status: ").Append(response.StatusCode).Append(' ').AppendLine(response.ReasonPhrase);
        sb.Append("Time: ").Append((long)response.Duration.TotalMilliseconds).AppendLine(" ms");
        AppendPairs(sb, "Headers:", response.Headers, ref n);
        if (excerptBytes > 0 && response.Body.Length > 0)
        {
            sb.AppendLine("Body:");
            sb.AppendLine(redactor.RedactText(Excerpt(response.Body, excerptBytes), ref n));
        }

        return Part(AiContextKind.Response, Strings.AiContextResponseTitle, sb, n);
    }

    /// <summary>Renders a send failure.</summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The part.</returns>
    public AiContextPart ForFailure(SendFailure failure)
    {
        var n = 0;
        var sb = new StringBuilder();
        sb.Append("Kind: ").AppendLine(failure.Kind.ToString());
        sb.Append("Message: ").AppendLine(redactor.RedactText(failure.Message, ref n));
        return Part(AiContextKind.Failure, Strings.AiContextFailureTitle, sb, n);
    }

    /// <summary>Renders test results as <c>PASS</c> / <c>FAIL name: message</c> lines.</summary>
    /// <param name="results">The results.</param>
    /// <returns>The part.</returns>
    public AiContextPart ForTests(IReadOnlyList<TestResult> results)
    {
        var n = 0;
        var sb = new StringBuilder();
        foreach (var r in results)
        {
            sb.Append(r.Passed ? "PASS " : "FAIL ").Append(redactor.RedactText(r.Name, ref n));
            if (!string.IsNullOrEmpty(r.Message))
            {
                sb.Append(": ").Append(redactor.RedactText(r.Message, ref n));
            }

            sb.AppendLine();
        }

        return Part(AiContextKind.Tests, Strings.AiContextTestsTitle, sb, n);
    }

    /// <summary>Renders the script of one phase.</summary>
    /// <param name="script">The script block.</param>
    /// <param name="phase">The phase it belongs to.</param>
    /// <returns>The part.</returns>
    public AiContextPart ForScript(ScriptBlock script, ScriptPhase phase)
    {
        var n = 0;
        var sb = new StringBuilder();
        AppendScript(sb, phase == ScriptPhase.PreRequest ? "Pre-request script" : "Post-response script", script, ref n);
        return Part(AiContextKind.Script, Strings.AiContextScriptTitle, sb, n);
    }

    /// <summary>Renders a folder: name, description and one <c>METHOD URL name</c> line per child, no bodies.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="children">Its requests.</param>
    /// <returns>The part.</returns>
    public AiContextPart ForFolder(FolderDefinition folder, IReadOnlyList<HttpRequestDefinition> children)
    {
        var n = 0;
        var sb = new StringBuilder();
        sb.Append("Name: ").AppendLine(redactor.RedactText(folder.Name, ref n));
        sb.Append("Description: ").AppendLine(redactor.RedactText(folder.Description, ref n));
        sb.AppendLine("Requests:");
        foreach (var c in children)
        {
            sb.Append(c.Method.ToString().ToUpperInvariant()).Append(' ')
                .Append(redactor.RedactText(c.Url, ref n)).Append(' ')
                .AppendLine(redactor.RedactText(c.Name, ref n));
        }

        return Part(AiContextKind.Folder, Strings.AiContextFolderTitle(folder.Name), sb, n);
    }

    /// <summary>Renders variable names, sorted and distinct, never values.</summary>
    /// <param name="names">The names.</param>
    /// <returns>The part.</returns>
    public AiContextPart ForVariables(IEnumerable<string> names)
    {
        var sb = new StringBuilder();
        foreach (var name in names.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            sb.AppendLine(name);
        }

        return Part(AiContextKind.Variables, Strings.AiContextVariablesTitle, sb, 0);
    }

    /// <summary>Renders text typed by the user, redacted.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The part.</returns>
    public AiContextPart ForUserText(string text)
    {
        var n = 0;
        var redacted = redactor.RedactText(text, ref n);
        return new(AiContextKind.UserText, Strings.AiContextUserTextTitle, redacted, n);
    }

    // Paths come from any OS, so cut at both separators (Path.GetFileName only knows the host's).
    private static string FileName(string path) => path[(path.LastIndexOfAny(['/', '\\']) + 1)..];

    private static AiContextPart Part(AiContextKind kind, string title, StringBuilder sb, int redactions) =>
        new(kind, title, sb.ToString().TrimEnd(), redactions);

    private static string Excerpt(byte[] body, int excerptBytes)
    {
        var truncated = body.Length > excerptBytes;
        var max = truncated ? excerptBytes : body.Length;
        // A cut may split a multi-byte character: back off up to 3 bytes to the previous boundary.
        for (var cut = max; cut >= Math.Max(0, max - 3); cut--)
        {
            if (PayloadCodec.TryDecodeUtf8(body.AsSpan(0, cut), out var text))
            {
                return truncated ? $"{text}\n[truncated, {body.Length} bytes total]" : text;
            }

            if (!truncated)
            {
                break;
            }
        }

        return $"[binary body, {body.Length} bytes]";
    }

    private void AppendPairs(StringBuilder sb, string title, IReadOnlyList<KeyValueEntry> pairs, ref int n)
    {
        if (pairs.Count == 0)
        {
            return;
        }

        sb.AppendLine(title);
        foreach (var p in pairs)
        {
            var r = redactor.RedactPair(p, ref n);
            sb.Append(p.Enabled ? "" : "# ").Append(r.Key).Append(": ").AppendLine(r.Value);
        }
    }

    private void AppendAuth(StringBuilder sb, RequestAuth auth, ref int n)
    {
        sb.Append("Auth: ").AppendLine(auth.Kind.ToString());
        if (auth.Kind == AuthKind.None)
        {
            return;
        }

        var a = redactor.RedactAuth(auth, ref n);
        Line(sb, "username", a.Username);
        Line(sb, "password", a.Password);
        Line(sb, "token", a.Token);
        Line(sb, "key", a.Key);
        Line(sb, "value", a.Value);
        if (a.Kind == AuthKind.ApiKey)
        {
            Line(sb, "location", a.Location.ToString());
        }

        if (a.OAuth2 is { } o)
        {
            Line(sb, "client secret", o.ClientSecret);
            Line(sb, "oauth password", o.Password);
        }

        if (a.Jwt is { } j)
        {
            Line(sb, "jwt secret", j.Secret);
            Line(sb, "jwt private key", j.PrivateKey);
        }

        if (a.AwsV4 is { } w)
        {
            Line(sb, "aws secret access key", w.SecretAccessKey);
            Line(sb, "aws session token", w.SessionToken);
        }
    }

    private static void Line(StringBuilder sb, string name, string value)
    {
        if (value.Length > 0)
        {
            sb.Append("  ").Append(name).Append(": ").AppendLine(value);
        }
    }

    private void AppendBody(StringBuilder sb, RequestBody body, ref int n)
    {
        sb.Append("Body (").Append(body.Kind).AppendLine("):");
        switch (body.Kind)
        {
            case BodyKind.Raw:
                sb.AppendLine(redactor.RedactText(body.Text, ref n));
                break;
            case BodyKind.GraphQl:
                sb.AppendLine(redactor.RedactText(body.Text, ref n));
                if (body.GraphQlVariables.Length > 0)
                {
                    sb.Append("Variables: ").AppendLine(redactor.RedactText(body.GraphQlVariables, ref n));
                }

                if (body.GraphQlOperationName.Length > 0)
                {
                    sb.Append("Operation: ").AppendLine(body.GraphQlOperationName);
                }

                break;
            case BodyKind.UrlEncoded or BodyKind.FormData:
                foreach (var f in body.Fields)
                {
                    if (f.Kind == FormFieldKind.File)
                    {
                        sb.Append(f.Enabled ? "" : "# ").Append(f.Key).Append(": [file: ").Append(FileName(f.Value)).AppendLine("]");
                        continue;
                    }

                    var r = redactor.RedactPair(new KeyValueEntry(f.Key, f.Value), ref n);
                    sb.Append(f.Enabled ? "" : "# ").Append(r.Key).Append(": ").AppendLine(r.Value);
                }

                break;
            case BodyKind.Binary:
                sb.Append("[file: ").Append(FileName(body.FilePath)).AppendLine("]");
                break;
        }
    }

    private void AppendProtocolOptions(StringBuilder sb, HttpRequestDefinition r, ref int n)
    {
        if (r.WebSocket is { } ws)
        {
            sb.AppendLine("WebSocket:");
            Line(sb, "subprotocols", ws.Subprotocols);
            Line(sb, "message", redactor.RedactText(ws.Message, ref n));
        }

        if (r.SocketIo is { } io)
        {
            sb.AppendLine("Socket.IO:");
            Line(sb, "path", io.Path);
            Line(sb, "namespace", io.Namespace);
            Line(sb, "auth", redactor.RedactText(io.Auth, ref n));
            Line(sb, "event", io.Event);
            Line(sb, "args", redactor.RedactText(io.Args, ref n));
        }

        if (r.Mqtt is { } m)
        {
            sb.AppendLine("MQTT:");
            Line(sb, "client id", m.ClientId);
            Line(sb, "username", m.Username);
            Line(sb, "password", redactor.RedactPair(new KeyValueEntry("password", m.Password), ref n).Value);
            Line(sb, "topic", m.Topic);
            Line(sb, "payload", redactor.RedactText(m.Payload, ref n));
        }

        if (r.Grpc is { } g)
        {
            sb.AppendLine("gRPC:");
            Line(sb, "method", g.Method);
            Line(sb, "message", redactor.RedactText(g.Message, ref n));
        }
    }

    private void AppendScript(StringBuilder sb, string title, ScriptBlock script, ref int n)
    {
        if (script.IsEmpty)
        {
            return;
        }

        sb.Append(title).Append(" (").Append(script.Language).AppendLine("):");
        sb.AppendLine(redactor.RedactText(script.Source, ref n));
    }
}
