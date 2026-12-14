using Yaapic.Domain.Http;

namespace Yaapic.Infrastructure.Storage;

/// <summary>Maps <see cref="PluginAuthSettings"/> to and from the <c>auth.plugin</c> section of a request file.</summary>
internal static class PluginAuthMapper
{
    /// <summary>Maps settings to their DTO.</summary>
    /// <param name="settings">The settings, or <see langword="null"/>.</param>
    /// <returns>The DTO.</returns>
    public static PluginAuthDto ToDto(PluginAuthSettings? settings)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var f in settings?.Fields ?? [])
        {
            fields[f.Key] = f.Value;
        }

        return new PluginAuthDto { Id = settings?.PluginId ?? "", Method = settings?.MethodId ?? "", Fields = fields };
    }

    /// <summary>Maps a DTO to settings.</summary>
    /// <param name="dto">The DTO, or <see langword="null"/>.</param>
    /// <returns>The settings, or <see langword="null"/> when the section or its id or method is missing.</returns>
    public static PluginAuthSettings? FromDto(PluginAuthDto? dto) =>
        dto is { Id: { Length: > 0 } id, Method: { Length: > 0 } method }
            ? new PluginAuthSettings(id, method, [.. (dto.Fields ?? []).Select(p => new KeyValueEntry(p.Key, p.Value ?? ""))])
            : null;
}
