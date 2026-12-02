using Yaapic.Domain.Http;

namespace Yaapic.Core.Realtime.SocketIo;

/// <summary>Builds the Engine.IO WebSocket URL of a Socket.IO server.</summary>
public static class SocketIoUrl
{
    /// <summary>Builds the WebSocket URL with the <c>EIO=4&amp;transport=websocket</c> query.</summary>
    /// <param name="url">The URL typed by the user (<c>http</c>, <c>https</c>, <c>ws</c> or <c>wss</c>).</param>
    /// <param name="path">The Engine.IO path option; empty means <c>/socket.io/</c>.</param>
    /// <param name="query">Extra query entries; disabled ones are skipped.</param>
    /// <returns>The WebSocket URL.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The scheme is not one of the four supported ones.</exception>
    public static Uri Build(Uri url, string path, IReadOnlyList<KeyValueEntry> query)
    {
        var scheme = url.Scheme switch
        {
            "http" or "ws" => "ws",
            "https" or "wss" => "wss",
            _ => throw new ArgumentOutOfRangeException(nameof(url)),
        };

        var p = path.Trim('/');
        var parts = new List<string>();
        if (url.Query.Length > 1)
        {
            parts.Add(url.Query[1..]);
        }

        parts.AddRange(query.Where(e => e.Enabled && e.Key.Length > 0)
            .Select(e => $"{Uri.EscapeDataString(e.Key)}={Uri.EscapeDataString(e.Value)}"));
        parts.Add("EIO=4&transport=websocket");

        return new UriBuilder(url)
        {
            Scheme = scheme,
            Port = url.IsDefaultPort ? -1 : url.Port,
            Path = p.Length == 0 ? "/socket.io/" : $"/{p}/",
            Query = string.Join('&', parts),
            Fragment = string.Empty,
        }.Uri;
    }
}
