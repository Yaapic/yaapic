using Yaapic.Domain.Http;

namespace Yaapic.Core.Realtime;

/// <summary>What a connector needs to reach a protocol request's server.</summary>
/// <param name="Url">The final, absolute URL with the scheme the protocol expects.</param>
/// <param name="Headers">The enabled headers, authentication included.</param>
/// <param name="ConnectTimeout">The connection timeout.</param>
/// <param name="Unresolved">The distinct unresolved variable names.</param>
public sealed record ProtocolTarget(
    Uri Url,
    IReadOnlyList<KeyValueEntry> Headers,
    TimeSpan ConnectTimeout,
    IReadOnlyList<string> Unresolved);

/// <summary>The outcome of resolving a <see cref="ProtocolTarget"/>.</summary>
/// <param name="Target">The target, or null on failure.</param>
/// <param name="Error">The user-facing failure message, or null on success.</param>
public sealed record ProtocolTargetResult(ProtocolTarget? Target, string? Error)
{
    /// <summary>Creates a successful result.</summary>
    /// <param name="target">The target.</param>
    /// <returns>The result.</returns>
    public static ProtocolTargetResult Ok(ProtocolTarget target) => new(target, null);

    /// <summary>Creates a failed result.</summary>
    /// <param name="error">The user-facing message.</param>
    /// <returns>The result.</returns>
    public static ProtocolTargetResult Failed(string error) => new(null, error);
}
