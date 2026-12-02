using Yaapic.Domain.Http;

namespace Yaapic.Core.Grpc.Calls;

/// <summary>One request metadata entry; exactly one of <paramref name="Text"/> and <paramref name="Binary"/> is set.</summary>
/// <param name="Key">The lower-case key.</param>
/// <param name="Text">The ASCII value of a normal key.</param>
/// <param name="Binary">The decoded value of a <c>-bin</c> key.</param>
public sealed record GrpcMetadataEntry(string Key, string? Text, byte[]? Binary);

/// <summary>Maps request headers to gRPC call metadata.</summary>
public static class GrpcMetadata
{
    /// <summary>Converts the enabled headers to metadata.</summary>
    /// <param name="headers">The request headers.</param>
    /// <param name="skipped">The keys that were not turned into metadata (reserved keys, invalid base64).</param>
    /// <returns>The metadata entries.</returns>
    public static IReadOnlyList<GrpcMetadataEntry> From(IReadOnlyList<KeyValueEntry> headers, out IReadOnlyList<string> skipped)
    {
        ArgumentNullException.ThrowIfNull(headers);
        List<GrpcMetadataEntry> entries = [];
        List<string> skippedKeys = [];
        foreach (var header in headers.Where(h => h.Enabled))
        {
            var key = header.Key.Trim().ToLowerInvariant();
            if (key.Length == 0 || key is "content-type" or "te" or "user-agent" || key.StartsWith("grpc-", StringComparison.Ordinal)
                || key[0] == ':')
            {
                skippedKeys.Add(key.Length == 0 ? header.Key : key);
            }
            else if (key.EndsWith("-bin", StringComparison.Ordinal))
            {
                try
                {
                    entries.Add(new(key, null, Convert.FromBase64String(header.Value.Trim())));
                }
                catch (FormatException)
                {
                    skippedKeys.Add(key);
                }
            }
            else
            {
                entries.Add(new(key, header.Value, null));
            }
        }

        skipped = skippedKeys;
        return entries;
    }
}
