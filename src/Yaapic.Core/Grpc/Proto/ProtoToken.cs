namespace Yaapic.Core.Grpc.Proto;

/// <summary>A token of a <c>.proto</c> file.</summary>
/// <param name="Kind">The token kind.</param>
/// <param name="Text">The token text (the decoded value for strings).</param>
/// <param name="Line">The 1-based line.</param>
/// <param name="Column">The 1-based column.</param>
public readonly record struct ProtoToken(ProtoTokenKind Kind, string Text, int Line, int Column);
