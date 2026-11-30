namespace Yaapic.Core.Grpc.Proto;

/// <summary>A <c>.proto</c> file cannot be tokenized or parsed.</summary>
/// <param name="file">The file name.</param>
/// <param name="line">The 1-based line.</param>
/// <param name="column">The 1-based column.</param>
/// <param name="message">What is wrong.</param>
public sealed class ProtoParseException(string file, int line, int column, string message)
    : Exception($"{file}:{line}:{column}: {message}")
{
    /// <summary>The file name.</summary>
    public string File { get; } = file;

    /// <summary>The 1-based line.</summary>
    public int Line { get; } = line;

    /// <summary>The 1-based column.</summary>
    public int Column { get; } = column;
}
