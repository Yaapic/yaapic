using System.Security.Cryptography;
using System.Text;

namespace Yaapic.Core.Plugins.Packages;

/// <summary>Computes the hash that binds an approval to the exact files of a plugin.</summary>
public static class PluginContentHash
{
    /// <summary>Computes the SHA-256 of the files, independent of their order.</summary>
    /// <param name="files">The plugin files.</param>
    /// <returns>The lower-case hexadecimal hash.</returns>
    public static string Compute(IEnumerable<PluginFile> files)
    {
        var sorted = files.OrderBy(f => f.Path, StringComparer.Ordinal);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var newline = "\n"u8;
        foreach (var file in sorted)
        {
            hash.AppendData(Encoding.UTF8.GetBytes(file.Path));
            hash.AppendData(newline);
            hash.AppendData(Encoding.UTF8.GetBytes(file.Content.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            hash.AppendData(newline);
            hash.AppendData(file.Content.Span);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
