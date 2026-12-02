namespace Yaapic.Core.Grpc.Schema;

/// <summary>An unresolved <c>.proto</c> file, as built by the parser or the descriptor decoder.</summary>
/// <param name="Name">File name.</param>
/// <param name="Package">Package, empty when none.</param>
/// <param name="Syntax"><c>proto2</c> or <c>proto3</c>.</param>
/// <param name="Dependencies">Imported file names.</param>
/// <param name="Messages">Top-level messages.</param>
/// <param name="Enums">Top-level enums.</param>
/// <param name="Services">Services.</param>
public sealed record ProtoFileDef(
    string Name,
    string Package,
    string Syntax,
    IReadOnlyList<string> Dependencies,
    IReadOnlyList<ProtoMessageDef> Messages,
    IReadOnlyList<ProtoEnumDef> Enums,
    IReadOnlyList<ProtoServiceDef> Services);

/// <summary>An unresolved message.</summary>
/// <param name="Name">Simple name.</param>
/// <param name="Fields">Fields.</param>
/// <param name="Nested">Nested messages.</param>
/// <param name="Enums">Nested enums.</param>
/// <param name="Oneofs">Oneof names; fields refer to them by index.</param>
/// <param name="IsMapEntry">True for the synthetic entry message of a map field.</param>
public sealed record ProtoMessageDef(
    string Name,
    IReadOnlyList<ProtoFieldDef> Fields,
    IReadOnlyList<ProtoMessageDef> Nested,
    IReadOnlyList<ProtoEnumDef> Enums,
    IReadOnlyList<string> Oneofs,
    bool IsMapEntry);

/// <summary>An unresolved field.</summary>
/// <param name="Name">Proto name.</param>
/// <param name="Number">Field number.</param>
/// <param name="Repeated">Whether the field is repeated.</param>
/// <param name="Type">Scalar type; null when <paramref name="TypeName"/> may be a message or an enum.</param>
/// <param name="TypeName">Referenced message or enum name, as written.</param>
/// <param name="OneofIndex">Index in the message's oneofs.</param>
/// <param name="JsonName">Explicit JSON name, if any.</param>
/// <param name="Packed">Explicit packed option, if any.</param>
/// <param name="Proto3Optional">Whether the field is a proto3 <c>optional</c>.</param>
public sealed record ProtoFieldDef(
    string Name,
    int Number,
    bool Repeated,
    ProtoFieldType? Type,
    string? TypeName,
    int? OneofIndex,
    string? JsonName,
    bool? Packed,
    bool Proto3Optional);

/// <summary>An unresolved enum.</summary>
/// <param name="Name">Simple name.</param>
/// <param name="Values">Name and number of each value.</param>
public sealed record ProtoEnumDef(string Name, IReadOnlyList<(string Name, int Number)> Values);

/// <summary>An unresolved service.</summary>
/// <param name="Name">Simple name.</param>
/// <param name="Methods">Methods.</param>
public sealed record ProtoServiceDef(string Name, IReadOnlyList<ProtoMethodDef> Methods);

/// <summary>An unresolved method.</summary>
/// <param name="Name">Method name.</param>
/// <param name="InputType">Request type name, as written.</param>
/// <param name="OutputType">Response type name, as written.</param>
/// <param name="ClientStreaming">Whether the client streams.</param>
/// <param name="ServerStreaming">Whether the server streams.</param>
public sealed record ProtoMethodDef(
    string Name,
    string InputType,
    string OutputType,
    bool ClientStreaming,
    bool ServerStreaming);
