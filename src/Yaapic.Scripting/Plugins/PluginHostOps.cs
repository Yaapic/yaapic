namespace Yaapic.Scripting.Plugins;

/// <summary>The operation names of the plugin <c>__host</c> bridge (ADR 0033). Request-script operations are not part of it.</summary>
internal static class PluginHostOps
{
    internal const string Info = "plugin.info";
    internal const string Console = "console";
    internal const string ConsolePlain = "console.plain";
    internal const string Hash = "crypto.hash";
    internal const string Hmac = "crypto.hmac";
    internal const string Base64Encode = "base64.encode";
    internal const string Base64Decode = "base64.decode";
    internal const string Uuid = "uuid";
    internal const string TimeNow = "time.now";
    internal const string HttpSend = "http.send";
}
