using System.Text;
using Yaapic.Core.Variables;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Http;

/// <summary>Turns a <see cref="HttpRequestDefinition"/> into a <see cref="ResolvedRequest"/>.</summary>
public static class RequestResolver
{
    /// <summary>Resolves variables, appends the query string and decides the body and its content type.</summary>
    /// <param name="request">The request definition.</param>
    /// <param name="source">The variable source.</param>
    /// <returns>The ready-to-send request.</returns>
    public static ResolvedRequest Resolve(HttpRequestDefinition request, IVariableSource source)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(source);

        List<string> unresolved = [];
        string Sub(string? text)
        {
            var r = VariableResolver.Resolve(text, source);
            foreach (var name in r.Unresolved)
            {
                if (!unresolved.Contains(name))
                {
                    unresolved.Add(name);
                }
            }

            return r.Text;
        }

        List<KeyValueEntry> Entries(IReadOnlyList<KeyValueEntry> list) =>
            [.. list.Where(e => e.Enabled)
                .Select(e => new KeyValueEntry(Sub(e.Key), Sub(e.Value)))
                .Where(e => e.Key.Length > 0)];

        var url = Sub(request.Url).Trim();
        if (url.Length > 0 && !url.Contains("://", StringComparison.Ordinal))
        {
            url = "http://" + url;
        }

        var query = Entries(request.QueryParams);
        var headers = Entries(request.Headers);
        var body = request.Method.AllowsBody() && request.Body.Kind != BodyKind.None ? request.Body : null;

        string? bodyText = null;
        string? contentType = null;
        string? filePath = null;
        string? bodyError = null;
        List<ResolvedPart>? parts = null;
        switch (body?.Kind)
        {
            case BodyKind.GraphQl:
                var built = GraphQlBody.Build(Sub(body.Text), Sub(body.GraphQlVariables), Sub(body.GraphQlOperationName));
                bodyText = built.Json;
                bodyError = built.Error;
                contentType = "application/json";
                break;
            case BodyKind.Raw:
                bodyText = Sub(body.Text);
                contentType = body.ContentType switch
                {
                    RawContentType.Json => "application/json",
                    RawContentType.Xml => "application/xml",
                    RawContentType.Html => "text/html; charset=utf-8",
                    RawContentType.JavaScript => "application/javascript",
                    _ => "text/plain; charset=utf-8",
                };
                break;
            case BodyKind.UrlEncoded:
                bodyText = string.Join('&', ResolveFields(body.Fields, Sub)
                    .Select(f => $"{Uri.EscapeDataString(f.Key)}={Uri.EscapeDataString(f.Value)}"));
                contentType = "application/x-www-form-urlencoded";
                break;
            case BodyKind.FormData:
                parts = [.. ResolveFields(body.Fields, Sub).Select(f => f.IsFile
                    ? new ResolvedPart(f.Key, null, f.Value)
                    : new ResolvedPart(f.Key, f.Value, null))];
                break;
            case BodyKind.Binary:
                var path = Sub(body.FilePath);
                if (path.Length > 0)
                {
                    filePath = path;
                }

                contentType = "application/octet-stream";
                break;
        }

        ApplyAuth(request.Auth, Sub, headers, query);

        if (query.Count > 0)
        {
            url = AppendQuery(url, query);
        }

        if (body is not null)
        {
            var user = headers.Find(h => h.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase));
            if (user is not null)
            {
                if (parts is null)
                {
                    contentType = user.Value;
                }

                headers.RemoveAll(h => h.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase));
            }
        }

        return new(request.Method, url, headers, bodyText, contentType, unresolved, parts, filePath,
            request.Settings.FollowRedirects, request.Settings.TimeoutSeconds, ResolveAdvancedAuth(request.Auth, Sub), request.Settings.HttpVersion, bodyError);
    }

    static void ApplyAuth(RequestAuth auth, Func<string?, string> sub, List<KeyValueEntry> headers, List<KeyValueEntry> query)
    {
        void AddHeader(string name, string value)
        {
            if (!headers.Exists(h => h.Key.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                headers.Add(new(name, value));
            }
        }

        switch (auth.Kind)
        {
            case AuthKind.Basic:
                var user = sub(auth.Username);
                var pass = sub(auth.Password);
                if (user.Length > 0 || pass.Length > 0)
                {
                    AddHeader("Authorization", "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{pass}")));
                }

                break;
            case AuthKind.Bearer:
                var token = sub(auth.Token).Trim();
                if (token.Length > 0)
                {
                    AddHeader("Authorization", "Bearer " + token);
                }

                break;
            case AuthKind.ApiKey:
                var key = sub(auth.Key);
                var value = sub(auth.Value);
                if (key.Length == 0)
                {
                    break;
                }

                if (auth.Location == ApiKeyLocation.Header)
                {
                    AddHeader(key, value);
                }
                else
                {
                    query.Add(new(key, value));
                }

                break;
        }
    }

    /// <summary>Substitutes the variables in every text of <paramref name="settings"/>.</summary>
    /// <param name="settings">The OAuth 2.0 settings as edited.</param>
    /// <param name="source">The variable source.</param>
    /// <returns>The settings with variables substituted; unresolved variables stay empty.</returns>
    public static OAuth2Settings ResolveOAuth2(OAuth2Settings settings, IVariableSource source)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(source);
        return ResolveOAuth2(settings, text => VariableResolver.Resolve(text, source).Text);
    }

    static OAuth2Settings ResolveOAuth2(OAuth2Settings o, Func<string?, string> sub) => o with
    {
        TokenUrl = sub(o.TokenUrl),
        AuthorizationUrl = sub(o.AuthorizationUrl),
        ClientId = sub(o.ClientId),
        ClientSecret = sub(o.ClientSecret),
        Scope = sub(o.Scope),
        Audience = sub(o.Audience),
        Username = sub(o.Username),
        Password = sub(o.Password),
        RedirectUri = sub(o.RedirectUri),
        HeaderPrefix = sub(o.HeaderPrefix),
        QueryParameterName = sub(o.QueryParameterName),
    };

    static ResolvedAuth? ResolveAdvancedAuth(RequestAuth auth, Func<string?, string> sub) => auth.Kind switch
    {
        AuthKind.OAuth2 => new ResolvedAuth(auth.Kind, "", "", ResolveOAuth2(auth.OAuth2 ?? OAuth2Settings.Default, sub), null, null),
        AuthKind.Jwt => (auth.Jwt ?? JwtSettings.Default) is var j
            ? new ResolvedAuth(auth.Kind, "", "", null, j with
            {
                Secret = sub(j.Secret),
                PrivateKey = sub(j.PrivateKey),
                Payload = sub(j.Payload),
                ExtraHeaders = sub(j.ExtraHeaders),
                HeaderPrefix = sub(j.HeaderPrefix),
                QueryParameterName = sub(j.QueryParameterName),
            }, null)
            : null,
        AuthKind.Digest => new ResolvedAuth(auth.Kind, sub(auth.Username), sub(auth.Password), null, null, null),
        AuthKind.AwsV4 => (auth.AwsV4 ?? AwsV4Settings.Default) is var a
            ? new ResolvedAuth(auth.Kind, "", "", null, null, new(
                sub(a.AccessKeyId), sub(a.SecretAccessKey), sub(a.SessionToken), sub(a.Region), sub(a.Service)))
            : null,
        AuthKind.Plugin => auth.Plugin is { } p
            ? new ResolvedAuth(auth.Kind, "", "", null, null, null,
                new ResolvedPluginAuth(p.PluginId, p.MethodId, [.. p.Fields.Select(f => new KeyValueEntry(f.Key, sub(f.Value), f.Enabled))]))
            : null,
        _ => null,
    };

    static List<(string Key, string Value, bool IsFile)> ResolveFields(IReadOnlyList<FormField> fields, Func<string?, string> sub) =>
        [.. fields.Where(f => f.Enabled)
            .Select(f => (Key: sub(f.Key), Value: sub(f.Value), IsFile: f.Kind == FormFieldKind.File))
            .Where(f => f.Key.Length > 0)];

    internal static string AppendQuery(string url, IReadOnlyList<KeyValueEntry> query)
    {
        var hash = url.IndexOf('#', StringComparison.Ordinal);
        var fragment = hash >= 0 ? url[hash..] : "";
        var head = hash >= 0 ? url[..hash] : url;
        var pairs = string.Join('&', query.Select(e => $"{Uri.EscapeDataString(e.Key)}={Uri.EscapeDataString(e.Value)}"));
        var sep = !head.Contains('?', StringComparison.Ordinal) ? "?" : head.EndsWith('?') || head.EndsWith('&') ? "" : "&";
        return head + sep + pairs + fragment;
    }
}
