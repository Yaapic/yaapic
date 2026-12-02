namespace Yaapic.Core.Grpc.Schema;

/// <summary>A resolved message type.</summary>
public sealed class ProtoMessage
{
    internal ProtoMessage(string fullName, bool isMapEntry)
    {
        FullName = fullName;
        IsMapEntry = isMapEntry;
    }

    /// <summary>Fully qualified name, without a leading dot.</summary>
    public string FullName { get; }

    /// <summary>Whether this is the synthetic entry message of a map field.</summary>
    public bool IsMapEntry { get; }

    /// <summary>Fields in declaration order.</summary>
    public IReadOnlyList<ProtoField> Fields { get; internal set; } = [];

    /// <summary>Finds a field by number.</summary>
    /// <param name="number">Field number.</param>
    /// <returns>The field, or null.</returns>
    public ProtoField? FieldByNumber(int number) => Fields.FirstOrDefault(f => f.Number == number);

    /// <summary>Finds a field by proto name or JSON name.</summary>
    /// <param name="name">Proto or JSON name.</param>
    /// <returns>The field, or null.</returns>
    public ProtoField? FieldByName(string name) =>
        Fields.FirstOrDefault(f => f.Name == name) ?? Fields.FirstOrDefault(f => f.JsonName == name);
}

/// <summary>A resolved field.</summary>
public sealed class ProtoField
{
    internal ProtoField(string name, string jsonName, int number, ProtoFieldType type, bool repeated, bool packed,
        int? oneofIndex, string? oneofName)
    {
        Name = name;
        JsonName = jsonName;
        Number = number;
        Type = type;
        Repeated = repeated;
        Packed = packed;
        OneofIndex = oneofIndex;
        OneofName = oneofName;
    }

    /// <summary>Proto name.</summary>
    public string Name { get; }

    /// <summary>JSON name.</summary>
    public string JsonName { get; }

    /// <summary>Field number.</summary>
    public int Number { get; }

    /// <summary>Field type.</summary>
    public ProtoFieldType Type { get; }

    /// <summary>Whether the field is repeated (also true for maps).</summary>
    public bool Repeated { get; }

    /// <summary>Whether repeated values use packed encoding.</summary>
    public bool Packed { get; }

    /// <summary>Message type for <c>Message</c> and <c>Group</c> fields.</summary>
    public ProtoMessage? MessageType { get; internal set; }

    /// <summary>Enum type for <c>Enum</c> fields.</summary>
    public ProtoEnum? EnumType { get; internal set; }

    /// <summary>Index of the containing oneof, if any.</summary>
    public int? OneofIndex { get; }

    /// <summary>Name of the containing oneof, if any.</summary>
    public string? OneofName { get; }

    /// <summary>Whether setting the field to its default value is observable (proto2, <c>optional</c> or oneof member).</summary>
    public bool HasPresence { get; internal init; }

    /// <summary>Whether this is a map field.</summary>
    public bool IsMap => Repeated && MessageType is { IsMapEntry: true };

    /// <summary>Key field of the map entry.</summary>
    /// <exception cref="InvalidOperationException">The field is not a map.</exception>
    public ProtoField MapKey => Entry(1);

    /// <summary>Value field of the map entry.</summary>
    /// <exception cref="InvalidOperationException">The field is not a map.</exception>
    public ProtoField MapValue => Entry(2);

    private ProtoField Entry(int number) =>
        IsMap
            ? MessageType!.FieldByNumber(number)
              ?? throw new InvalidOperationException($"Map entry of {Name} has no field {number}.")
            : throw new InvalidOperationException($"{Name} is not a map field.");
}

/// <summary>A resolved enum.</summary>
/// <param name="FullName">Fully qualified name.</param>
/// <param name="Values">Name and number of each value.</param>
public sealed record ProtoEnum(string FullName, IReadOnlyList<(string Name, int Number)> Values);

/// <summary>Streaming shape of a method.</summary>
public enum MethodKind
{
    /// <summary>One request, one response.</summary>
    Unary,
    /// <summary>One request, many responses.</summary>
    ServerStreaming,
    /// <summary>Many requests, one response.</summary>
    ClientStreaming,
    /// <summary>Many requests, many responses.</summary>
    Bidi,
}

/// <summary>A resolved method.</summary>
/// <param name="Name">Method name.</param>
/// <param name="FullName"><c>pkg.Service/Method</c>.</param>
/// <param name="Input">Request message.</param>
/// <param name="Output">Response message.</param>
/// <param name="ClientStreaming">Whether the client streams.</param>
/// <param name="ServerStreaming">Whether the server streams.</param>
public sealed record ProtoMethod(
    string Name,
    string FullName,
    ProtoMessage Input,
    ProtoMessage Output,
    bool ClientStreaming,
    bool ServerStreaming)
{
    /// <summary>Streaming shape.</summary>
    public MethodKind Kind => (ClientStreaming, ServerStreaming) switch
    {
        (false, false) => MethodKind.Unary,
        (false, true) => MethodKind.ServerStreaming,
        (true, false) => MethodKind.ClientStreaming,
        _ => MethodKind.Bidi,
    };
}

/// <summary>A resolved service.</summary>
/// <param name="FullName">Fully qualified name.</param>
/// <param name="Methods">Methods.</param>
public sealed record ProtoService(string FullName, IReadOnlyList<ProtoMethod> Methods);
