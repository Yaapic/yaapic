namespace Yaapic.Domain.Http;

/// <summary>How a request authenticates.</summary>
public enum AuthKind
{
    /// <summary>No authentication.</summary>
    None,

    /// <summary>HTTP Basic with a username and password.</summary>
    Basic,

    /// <summary>A bearer token in the Authorization header.</summary>
    Bearer,

    /// <summary>A named API key sent in a header or the query string.</summary>
    ApiKey,

    /// <summary>OAuth 2.0 with an automatically obtained access token.</summary>
    OAuth2,

    /// <summary>A signed JSON Web Token.</summary>
    Jwt,

    /// <summary>HTTP Digest challenge-response.</summary>
    Digest,

    /// <summary>AWS Signature Version 4.</summary>
    AwsV4,

    /// <summary>Signed by a plugin authentication method.</summary>
    Plugin,
}
