using System.Globalization;
using System.Text.Json;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;

namespace Yaapic.Scripting.Plugins;

/// <summary>Maps the plugin host operations of the prelude to an <see cref="IPluginHost"/>.</summary>
internal sealed class PluginHostBridge(PluginCall call, RunCollector collector)
{
    /// <summary>Runs one operation.</summary>
    /// <param name="op">One of the <see cref="PluginHostOps"/> constants.</param>
    /// <param name="argsJson">The JSON arguments.</param>
    /// <returns>The JSON envelope <c>{"ok":...}</c> or <c>{"err":"message"}</c>; never throws.</returns>
    public string Invoke(string op, string argsJson)
    {
        try
        {
            return $"{{\"ok\":{Dispatch(op, argsJson)}}}";
        }
        catch (Exception ex)
        {
            // Called from native code: every failure, host refusals included, becomes an err envelope.
            return $"{{\"err\":{Str(ex.Message)}}}";
        }
    }

    private static string Str(string value) => JsonSerializer.Serialize(value, HostJsonContext.Default.String);

    private static string Text(JsonElement args, string name) =>
        args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;

    private string Dispatch(string op, string argsJson)
    {
        var host = call.Host;
        if (op == PluginHostOps.ConsolePlain)
        {
            // "level\ntext": the Lua console has no JSON codec at that point.
            var split = argsJson.IndexOf('\n');
            collector.AddConsole(Enum.TryParse<ConsoleLevel>(split < 0 ? "" : argsJson[..split], true, out var plain) ? plain : ConsoleLevel.Log, split < 0 ? argsJson : argsJson[(split + 1)..]);
            return "null";
        }

        using var doc = JsonDocument.Parse(argsJson);
        var args = doc.RootElement;
        switch (op)
        {
            case PluginHostOps.Info:
                return $"{{\"id\":{Str(call.PluginId)},\"version\":{Str(call.PluginVersion)},\"apiVersion\":1}}";
            case PluginHostOps.Console:
                collector.AddConsole(Enum.TryParse<ConsoleLevel>(Text(args, "level"), true, out var level) ? level : ConsoleLevel.Log, Text(args, "text"));
                return "null";
            case PluginHostOps.Hash:
                return Str(host.Hash(Text(args, "algorithm"), Text(args, "text")));
            case PluginHostOps.Hmac:
                return Str(host.Hmac(Text(args, "algorithm"), Text(args, "key"), Text(args, "data"), args.TryGetProperty("base64", out var b) && b.ValueKind == JsonValueKind.True));
            case PluginHostOps.Base64Encode:
                return Str(host.Base64Encode(Text(args, "text")));
            case PluginHostOps.Base64Decode:
                return Str(host.Base64Decode(Text(args, "text")));
            case PluginHostOps.Uuid:
                return Str(host.NewUuid());
            case PluginHostOps.TimeNow:
                return host.NowMilliseconds().ToString(CultureInfo.InvariantCulture);
            case PluginHostOps.HttpSend:
                return Send(argsJson);
            default:
                throw new InvalidOperationException($"Unknown host operation {op}.");
        }
    }

    private string Send(string argsJson)
    {
        var dto = JsonSerializer.Deserialize(argsJson, PluginJsonContext.Default.PluginHttpRequestJson) ?? throw new JsonException("Missing arguments");
        List<KeyValueEntry> headers = [.. (dto.Headers ?? []).Select(h => new KeyValueEntry(h.Key, h.Value))];
        var response = call.Host.Send(new PluginHttpRequest(dto.Method ?? "GET", dto.Url ?? string.Empty, headers, dto.Body));
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in response.Headers)
        {
            map[header.Key] = map.TryGetValue(header.Key, out var previous) ? previous + ", " + header.Value : header.Value;
        }

        return JsonSerializer.Serialize(new PluginHttpResponseJson(response.Status, map, response.Body, response.Truncated), PluginJsonContext.Default.PluginHttpResponseJson);
    }
}
