namespace Yaapic.Domain.Http;

/// <summary>The authentication of a request; only the members matching <paramref name="Kind"/> are used.</summary>
/// <param name="Kind">The authentication kind.</param>
/// <param name="Username">The Basic username.</param>
/// <param name="Password">The Basic password.</param>
/// <param name="Token">The bearer token.</param>
/// <param name="Key">The API key name.</param>
/// <param name="Value">The API key value.</param>
/// <param name="Location">Where the API key is sent.</param>
public sealed record RequestAuth(
    AuthKind Kind,
    string Username,
    string Password,
    string Token,
    string Key,
    string Value,
    ApiKeyLocation Location)
{
    /// <summary>The OAuth 2.0 settings, used when <c>Kind</c> is <see cref="AuthKind.OAuth2"/>.</summary>
    public OAuth2Settings? OAuth2 { get; init; }

    /// <summary>The JWT settings, used when <c>Kind</c> is <see cref="AuthKind.Jwt"/>.</summary>
    public JwtSettings? Jwt { get; init; }

    /// <summary>The AWS Signature v4 settings, used when <c>Kind</c> is <see cref="AuthKind.AwsV4"/>.</summary>
    public AwsV4Settings? AwsV4 { get; init; }

    /// <summary>The plugin authentication settings, used when <c>Kind</c> is <see cref="AuthKind.Plugin"/>.</summary>
    public PluginAuthSettings? Plugin { get; init; }

    /// <summary>No authentication: every string is empty.</summary>
    public static RequestAuth None { get; } = new(AuthKind.None, "", "", "", "", "", ApiKeyLocation.Header);
}
