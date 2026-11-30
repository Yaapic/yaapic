namespace Yaapic.Core.GraphQl;

/// <summary>A reference to a type, possibly wrapped in list and non-null modifiers.</summary>
/// <param name="Kind">The kind: <c>SCALAR</c>, <c>OBJECT</c>, <c>LIST</c>, <c>NON_NULL</c>...</param>
/// <param name="Name">The type name; null for <c>LIST</c> and <c>NON_NULL</c> wrappers.</param>
/// <param name="OfType">The wrapped type, or null.</param>
public sealed record GraphQlTypeRef(string Kind, string? Name, GraphQlTypeRef? OfType)
{
    /// <summary>Renders the reference in GraphQL syntax, for example <c>[User!]!</c>.</summary>
    /// <returns>The display text.</returns>
    public string Display() => Kind switch
    {
        "NON_NULL" => (OfType?.Display() ?? "") + "!",
        "LIST" => "[" + (OfType?.Display() ?? "") + "]",
        _ => Name ?? "",
    };

    /// <summary>Gets the innermost named type, without any wrapper.</summary>
    /// <returns>The type name.</returns>
    public string NamedType() => Name ?? OfType?.NamedType() ?? "";
}

/// <summary>An argument or an input object field.</summary>
/// <param name="Name">The name.</param>
/// <param name="Description">The description, or null.</param>
/// <param name="Type">The type.</param>
/// <param name="DefaultValue">The default value as GraphQL text, or null.</param>
public sealed record GraphQlInputValue(string Name, string? Description, GraphQlTypeRef Type, string? DefaultValue);

/// <summary>An enum value.</summary>
/// <param name="Name">The name.</param>
/// <param name="Description">The description, or null.</param>
/// <param name="IsDeprecated">Whether the value is deprecated.</param>
public sealed record GraphQlEnumValue(string Name, string? Description, bool IsDeprecated);

/// <summary>An object or interface field.</summary>
/// <param name="Name">The name.</param>
/// <param name="Description">The description, or null.</param>
/// <param name="Args">The arguments.</param>
/// <param name="Type">The result type.</param>
/// <param name="IsDeprecated">Whether the field is deprecated.</param>
/// <param name="DeprecationReason">The deprecation reason, or null.</param>
public sealed record GraphQlField(
    string Name,
    string? Description,
    IReadOnlyList<GraphQlInputValue> Args,
    GraphQlTypeRef Type,
    bool IsDeprecated,
    string? DeprecationReason);

/// <summary>A named type of the schema.</summary>
/// <param name="Kind">The kind: <c>OBJECT</c>, <c>INPUT_OBJECT</c>, <c>ENUM</c>, <c>INTERFACE</c>, <c>UNION</c>, <c>SCALAR</c>.</param>
/// <param name="Name">The name.</param>
/// <param name="Description">The description, or null.</param>
/// <param name="Fields">The fields (objects and interfaces).</param>
/// <param name="InputFields">The input fields (input objects).</param>
/// <param name="EnumValues">The values (enums).</param>
/// <param name="Interfaces">The names of the implemented interfaces.</param>
/// <param name="PossibleTypes">The names of the implementing or member types (interfaces and unions).</param>
public sealed record GraphQlType(
    string Kind,
    string Name,
    string? Description,
    IReadOnlyList<GraphQlField> Fields,
    IReadOnlyList<GraphQlInputValue> InputFields,
    IReadOnlyList<GraphQlEnumValue> EnumValues,
    IReadOnlyList<string> Interfaces,
    IReadOnlyList<string> PossibleTypes);

/// <summary>A GraphQL schema read from an introspection result.</summary>
/// <param name="QueryType">The query root type name, or null.</param>
/// <param name="MutationType">The mutation root type name, or null.</param>
/// <param name="SubscriptionType">The subscription root type name, or null.</param>
/// <param name="Types">The types, sorted by name, without introspection types.</param>
public sealed record GraphQlSchema(
    string? QueryType,
    string? MutationType,
    string? SubscriptionType,
    IReadOnlyList<GraphQlType> Types)
{
    /// <summary>Finds a type by name.</summary>
    /// <param name="name">The type name.</param>
    /// <returns>The type, or null when unknown.</returns>
    public GraphQlType? Find(string name) => Types.FirstOrDefault(t => t.Name == name);
}

/// <summary>The outcome of <see cref="GraphQlSchemaReader.Read"/>.</summary>
/// <param name="Schema">The schema, or null on failure.</param>
/// <param name="Error">The error text, or null on success.</param>
public sealed record GraphQlSchemaReadResult(GraphQlSchema? Schema, string? Error);
