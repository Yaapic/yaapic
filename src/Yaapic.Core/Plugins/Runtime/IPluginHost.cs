namespace Yaapic.Core.Plugins.Runtime;

/// <summary>What a plugin script may ask of the application during a call; called on the engine thread and may block.</summary>
/// <remarks>Every member throws <see cref="PluginHostException"/> for a refusal or a bad argument.</remarks>
public interface IPluginHost
{
    /// <summary>Sends an HTTP request (authentication methods only, to approved hosts).</summary>
    /// <param name="request">The request.</param>
    /// <returns>The response.</returns>
    PluginHttpResponse Send(PluginHttpRequest request);

    /// <summary>Hashes a text.</summary>
    /// <param name="algorithm">The algorithm name, for example <c>sha256</c>.</param>
    /// <param name="text">The UTF-8 text.</param>
    /// <returns>The lower-case hex digest.</returns>
    string Hash(string algorithm, string text);

    /// <summary>Computes an HMAC.</summary>
    /// <param name="algorithm">The algorithm name.</param>
    /// <param name="key">The UTF-8 key.</param>
    /// <param name="data">The UTF-8 data.</param>
    /// <param name="base64">Whether to return Base64 instead of lower-case hex.</param>
    /// <returns>The encoded MAC.</returns>
    string Hmac(string algorithm, string key, string data, bool base64);

    /// <summary>Encodes a text as Base64.</summary>
    /// <param name="text">The UTF-8 text.</param>
    /// <returns>The Base64 text.</returns>
    string Base64Encode(string text);

    /// <summary>Decodes Base64 to a text.</summary>
    /// <param name="text">The Base64 text.</param>
    /// <returns>The UTF-8 text.</returns>
    string Base64Decode(string text);

    /// <summary>Creates a UUID.</summary>
    /// <returns>A new UUID in canonical form.</returns>
    string NewUuid();

    /// <summary>Gets the current time.</summary>
    /// <returns>Milliseconds since the Unix epoch.</returns>
    long NowMilliseconds();
}
