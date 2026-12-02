using Yaapic.Core.Grpc.Schema;

namespace Yaapic.Core.Grpc.Proto;

/// <summary>The outcome of <see cref="ProtoSchemaLoader.LoadAsync"/>.</summary>
/// <param name="Schema">The resolved schema, or null when there are errors.</param>
/// <param name="Errors">Load, parse and resolution errors.</param>
/// <param name="Warnings">What the parser skipped.</param>
public sealed record ProtoLoadResult(ProtoSchema? Schema, IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings);
