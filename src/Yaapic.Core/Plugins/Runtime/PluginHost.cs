using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Yaapic.Core.Http;
using Yaapic.Core.Plugins.Permissions;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.Core.Plugins.Runtime;

/// <summary>The application side of one plugin call: hashing, encoding, the clock and gated HTTP (ADR 0033, ADR 0034).</summary>
/// <remarks>One instance serves one call: it counts the HTTP calls and knows the deadline.</remarks>
public sealed class PluginHost : IPluginHost
{
    private readonly string _pluginId;
    private readonly PluginCallKind _kind;
    private readonly PluginNetworkPolicy _policy;
    private readonly PluginLimits _limits;
    private readonly IHttpTransport _transport;
    private readonly TimeProvider _time;
    private readonly CancellationToken _ct;
    private readonly Action<string>? _denied;
    private readonly DateTimeOffset _deadline;
    private int _httpCalls;

    /// <summary>Initializes a new instance of the <see cref="PluginHost"/> class.</summary>
    /// <param name="pluginId">The plugin id.</param>
    /// <param name="kind">The kind of call.</param>
    /// <param name="policy">The network policy.</param>
    /// <param name="limits">The limits of the call.</param>
    /// <param name="transport">The transport used by <see cref="Send"/>.</param>
    /// <param name="time">The clock.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <param name="denied">Called with the reason when the network policy denies a URL.</param>
    public PluginHost(
        string pluginId,
        PluginCallKind kind,
        PluginNetworkPolicy policy,
        PluginLimits limits,
        IHttpTransport transport,
        TimeProvider time,
        CancellationToken ct,
        Action<string>? denied = null)
    {
        _pluginId = pluginId;
        _kind = kind;
        _policy = policy;
        _limits = limits;
        _transport = transport;
        _time = time;
        _ct = ct;
        _denied = denied;
        _deadline = time.GetUtcNow() + limits.Timeout;
    }

    /// <inheritdoc/>
    public PluginHttpResponse Send(PluginHttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_kind != PluginCallKind.Auth)
        {
            throw new PluginHostException(Strings.PluginHostAuthOnly);
        }

        if (++_httpCalls > _limits.MaxHttpCalls)
        {
            throw new PluginHostException(Strings.PluginHostTooManyCalls(_limits.MaxHttpCalls));
        }

        var decision = _policy.Check(request.Url);
        if (!decision.IsAllowed)
        {
            _denied?.Invoke(Strings.PluginHostDeniedLog(_pluginId, decision.Reason));
            throw new PluginHostException(decision.Reason!);
        }

        var method = ParseMethod(request.Method);
        var headers = request.Headers;
        string? contentType = null;
        if (request.Body is not null)
        {
            contentType = headers.FirstOrDefault(h => string.Equals(h.Key, "Content-Type", StringComparison.OrdinalIgnoreCase))?.Value
                ?? "text/plain";
            headers = [.. headers.Where(h => !string.Equals(h.Key, "Content-Type", StringComparison.OrdinalIgnoreCase))];
        }

        var remaining = _deadline - _time.GetUtcNow();
        var seconds = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds));
        var resolved = new ResolvedRequest(method, request.Url, headers, request.Body, contentType, [], FollowRedirects: false, TimeoutSeconds: seconds);

        var result = _transport.SendAsync(resolved, _ct).GetAwaiter().GetResult();
        if (result.Response is not { } response)
        {
            throw new PluginHostException(Strings.PluginHostRequestFailed(request.Url, result.Failure?.Message));
        }

        var truncated = response.Body.Length > PluginLimits.MaxHttpBodyBytes;
        var length = truncated ? PluginLimits.MaxHttpBodyBytes : response.Body.Length;
        return new PluginHttpResponse(response.StatusCode, response.Headers, Encoding.UTF8.GetString(response.Body, 0, length), truncated);
    }

    /// <inheritdoc/>
    public string Hash(string algorithm, string text)
    {
        var data = Encoding.UTF8.GetBytes(text);
        var digest = Normalise(algorithm) switch
        {
            "sha256" => SHA256.HashData(data),
            "sha512" => SHA512.HashData(data),
            _ => throw new PluginHostException(Strings.PluginHostUnknownHash(algorithm)),
        };
        return Convert.ToHexStringLower(digest);
    }

    /// <inheritdoc/>
    public string Hmac(string algorithm, string key, string data, bool base64)
    {
        var k = Encoding.UTF8.GetBytes(key);
        var d = Encoding.UTF8.GetBytes(data);
        var mac = Normalise(algorithm) switch
        {
            "sha1" => HMACSHA1.HashData(k, d),
            "sha256" => HMACSHA256.HashData(k, d),
            "sha512" => HMACSHA512.HashData(k, d),
            _ => throw new PluginHostException(Strings.PluginHostUnknownHash(algorithm)),
        };
        return base64 ? Convert.ToBase64String(mac) : Convert.ToHexStringLower(mac);
    }

    /// <inheritdoc/>
    public string Base64Encode(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    /// <inheritdoc/>
    public string Base64Decode(string text)
    {
        try
        {
            return new UTF8Encoding(false, true).GetString(Convert.FromBase64String(text));
        }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            throw new PluginHostException(Strings.PluginHostBadBase64);
        }
    }

    /// <inheritdoc/>
    public string NewUuid() => Guid.NewGuid().ToString("D", CultureInfo.InvariantCulture);

    /// <inheritdoc/>
    public long NowMilliseconds() => _time.GetUtcNow().ToUnixTimeMilliseconds();

    private static string Normalise(string algorithm) => algorithm.Trim().ToLowerInvariant();

    private static HttpMethodKind ParseMethod(string method) => method.ToUpperInvariant() switch
    {
        "GET" => HttpMethodKind.Get,
        "POST" => HttpMethodKind.Post,
        "PUT" => HttpMethodKind.Put,
        "PATCH" => HttpMethodKind.Patch,
        "DELETE" => HttpMethodKind.Delete,
        "HEAD" => HttpMethodKind.Head,
        "OPTIONS" => HttpMethodKind.Options,
        _ => throw new PluginHostException(Strings.PluginHostBadMethod(method)),
    };
}
