namespace Yaapic.Core.Ai;

/// <summary>The kinds of provider failure.</summary>
public enum AiErrorKind
{
    /// <summary>The key is missing or wrong (401).</summary>
    Unauthorized,

    /// <summary>The key may not do this (403).</summary>
    Forbidden,

    /// <summary>The model does not exist (404).</summary>
    ModelNotFound,

    /// <summary>Too many requests (429).</summary>
    RateLimited,

    /// <summary>The provider is overloaded (529 or 503).</summary>
    Overloaded,

    /// <summary>The request is too large (413).</summary>
    RequestTooLarge,

    /// <summary>The provider rejected the request (400).</summary>
    BadRequest,

    /// <summary>The provider failed (5xx).</summary>
    ServerError,

    /// <summary>The connection failed.</summary>
    Network,

    /// <summary>A time limit expired.</summary>
    Timeout,

    /// <summary>The answer could not be understood.</summary>
    InvalidResponse,
}

/// <summary>A failure reported by an AI provider.</summary>
public sealed class AiProviderException : Exception
{
    /// <summary>Initializes a new instance.</summary>
    /// <param name="kind">The failure kind.</param>
    /// <param name="message">The message.</param>
    /// <param name="httpStatus">The HTTP status, when there was one.</param>
    /// <param name="retryAfter">The suggested wait before retrying, when known.</param>
    public AiProviderException(AiErrorKind kind, string message, int? httpStatus = null, TimeSpan? retryAfter = null)
        : base(message)
    {
        Kind = kind;
        HttpStatus = httpStatus;
        RetryAfter = retryAfter;
    }

    /// <summary>Gets the failure kind.</summary>
    public AiErrorKind Kind { get; }

    /// <summary>Gets the HTTP status, when there was one.</summary>
    public int? HttpStatus { get; }

    /// <summary>Gets the suggested wait before retrying, when known.</summary>
    public TimeSpan? RetryAfter { get; }

    /// <summary>Gets a value indicating whether trying again later may succeed.</summary>
    public bool IsRetryable => Kind is AiErrorKind.RateLimited or AiErrorKind.Overloaded or AiErrorKind.ServerError
        or AiErrorKind.Network or AiErrorKind.Timeout;
}
