using Yaapic.Core.Grpc.Schema;

namespace Yaapic.Core.Grpc.Proto;

/// <summary>The outcome of parsing one <c>.proto</c> file.</summary>
/// <param name="File">The parsed, unresolved file.</param>
/// <param name="Warnings">What was skipped (<c>extend</c>, <c>group</c>), one message each.</param>
public sealed record ProtoParseResult(ProtoFileDef File, IReadOnlyList<string> Warnings);
