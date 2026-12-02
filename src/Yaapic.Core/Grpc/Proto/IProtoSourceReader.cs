namespace Yaapic.Core.Grpc.Proto;

/// <summary>A <c>.proto</c> file found by an <see cref="IProtoSourceReader"/>.</summary>
/// <param name="ResolvedPath">The canonical path or identifier of the file, used as its identity.</param>
/// <param name="Text">The file content.</param>
public sealed record ProtoSource(string ResolvedPath, string Text);

/// <summary>Reads <c>.proto</c> files, so that Core never touches the disk.</summary>
public interface IProtoSourceReader
{
    /// <summary>Reads a file, trying each search directory in order.</summary>
    /// <param name="path">The file path or import name.</param>
    /// <param name="searchDirectories">The directories to try, in order; empty means use <paramref name="path"/> as given.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The source, or null when not found.</returns>
    Task<ProtoSource?> ReadAsync(string path, IReadOnlyList<string> searchDirectories, CancellationToken ct);
}
