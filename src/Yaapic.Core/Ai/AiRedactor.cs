using System.Text.RegularExpressions;
using Yaapic.Core.Secrets;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Ai;

/// <summary>Removes credentials from everything the assistant may send and counts what it removed (ADR 0036).</summary>
/// <param name="secrets">The vault redactor, applied to every text.</param>
public sealed partial class AiRedactor(ISecretRedactor secrets)
{
    /// <summary>The text that replaces a redacted value.</summary>
    public const string Mask = "<redacted>";

    private static readonly string[] SensitiveFragments =
        ["token", "secret", "password", "passwd", "api-key", "apikey", "api_key", "session", "signature"];

    [GeneratedRegex(@"eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]*")]
    private static partial Regex Jwt();

    [GeneratedRegex(@"(?<=Bearer\s+)[A-Za-z0-9._~+/=-]{8,}")]
    private static partial Regex Bearer();

    [GeneratedRegex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----.*?-----END [A-Z ]*PRIVATE KEY-----", RegexOptions.Singleline)]
    private static partial Regex Pem();

    [GeneratedRegex(@"\{\{[^{}]*\}\}")]
    private static partial Regex Template();

    [GeneratedRegex(@"^\s*\{\{[^{}]+\}\}\s*$")]
    private static partial Regex PureTemplate();

    /// <summary>Tells whether a header, query parameter or form field name carries a secret.</summary>
    /// <param name="name">The name.</param>
    /// <returns><see langword="true"/> when the value must be masked.</returns>
    public static bool IsSensitiveName(string name)
    {
        if (name.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Proxy-Authorization", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Cookie", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var fragment in SensitiveFragments)
        {
            if (name.Contains(fragment, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Tells whether a value is exactly one <c>{{name}}</c> template reference.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> for a lone template reference.</returns>
    public static bool IsPureTemplate(string value) => PureTemplate().IsMatch(value);

    /// <summary>Redacts a key/value entry: sensitive names lose their value, then the value is scrubbed as text.</summary>
    /// <param name="e">The entry.</param>
    /// <param name="count">The running redaction count.</param>
    /// <returns>The redacted entry.</returns>
    public KeyValueEntry RedactPair(KeyValueEntry e, ref int count)
    {
        if (IsSensitiveName(e.Key) && !IsPureTemplate(e.Value) && e.Value.Length > 0)
        {
            count++;
            return e with { Value = Mask };
        }

        return e with { Value = RedactText(e.Value, ref count) };
    }

    /// <summary>Masks the secret fields of an authentication, keeping templates, usernames, key names and URLs.</summary>
    /// <param name="auth">The authentication.</param>
    /// <param name="count">The running redaction count.</param>
    /// <returns>The redacted authentication.</returns>
    public RequestAuth RedactAuth(RequestAuth auth, ref int count)
    {
        var result = auth with { Password = Field(auth.Password, ref count), Token = Field(auth.Token, ref count), Value = Field(auth.Value, ref count) };
        if (auth.OAuth2 is { } o)
        {
            result = result with
            {
                OAuth2 = o with { ClientSecret = Field(o.ClientSecret, ref count), Password = Field(o.Password, ref count) },
            };
        }

        if (auth.Jwt is { } j)
        {
            result = result with { Jwt = j with { Secret = Field(j.Secret, ref count), PrivateKey = Field(j.PrivateKey, ref count) } };
        }

        if (auth.AwsV4 is { } a)
        {
            result = result with
            {
                AwsV4 = a with { SecretAccessKey = Field(a.SecretAccessKey, ref count), SessionToken = Field(a.SessionToken, ref count) },
            };
        }

        return result;
    }

    /// <summary>Scrubs vault values, JWTs, bearer tokens and PEM private keys out of a text; templates are left alone.</summary>
    /// <param name="text">The text.</param>
    /// <param name="count">The running redaction count.</param>
    /// <returns>The scrubbed text.</returns>
    public string RedactText(string text, ref int count)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var scrubbed = secrets.Redact(text);
        if (!ReferenceEquals(scrubbed, text))
        {
            count += Occurrences(scrubbed, SecretMask.Value) - Occurrences(text, SecretMask.Value);
        }

        var n = 0;
        scrubbed = Replace(Jwt(), scrubbed, ref n);
        scrubbed = Replace(Bearer(), scrubbed, ref n);
        scrubbed = Replace(Pem(), scrubbed, ref n);
        count += n;
        return scrubbed;
    }

    private static string Field(string value, ref int count)
    {
        if (value.Length == 0 || IsPureTemplate(value))
        {
            return value;
        }

        count++;
        return Mask;
    }

    private static string Replace(Regex regex, string text, ref int count)
    {
        var spans = Template().Matches(text);
        var n = 0;
        var result = regex.Replace(text, m =>
        {
            foreach (Match t in spans)
            {
                if (m.Index >= t.Index && m.Index < t.Index + t.Length)
                {
                    return m.Value;
                }
            }

            n++;
            return Mask;
        });
        count += n;
        return result;
    }

    private static int Occurrences(string text, string value)
    {
        var n = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
        {
            n++;
        }

        return n;
    }
}
