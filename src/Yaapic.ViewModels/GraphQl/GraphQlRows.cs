using Yaapic.Core.GraphQl;

namespace Yaapic.ViewModels.GraphQl;

/// <summary>A type of the schema, as listed in the explorer.</summary>
public sealed class GraphQlTypeRowViewModel
{
    internal GraphQlTypeRowViewModel(GraphQlType type)
    {
        Type = type;
    }

    internal GraphQlType Type { get; }

    /// <summary>Gets the type name.</summary>
    public string Name => Type.Name;

    /// <summary>Gets the type kind, for example <c>OBJECT</c> or <c>ENUM</c>.</summary>
    public string KindText => Type.Kind;

    /// <summary>Gets the type description, or an empty text.</summary>
    public string Description => Type.Description ?? "";
}

/// <summary>A field, input field or enum value of the selected type.</summary>
public sealed class GraphQlFieldRowViewModel
{
    internal GraphQlFieldRowViewModel(string name, string argsText, GraphQlTypeRef? type, string? description, bool isDeprecated, string? deprecationReason)
    {
        Name = name;
        ArgsText = argsText;
        TypeText = type?.Display() ?? "";
        NamedType = type?.NamedType() ?? "";
        Description = description ?? "";
        IsDeprecated = isDeprecated;
        DeprecationReason = deprecationReason ?? "";
    }

    /// <summary>Gets the field name.</summary>
    public string Name { get; }

    /// <summary>Gets the arguments in GraphQL syntax, for example <c>(id: ID!, first: Int = 10)</c>; empty without arguments.</summary>
    public string ArgsText { get; }

    /// <summary>Gets the type in GraphQL syntax, for example <c>[User!]!</c>; empty for an enum value.</summary>
    public string TypeText { get; }

    /// <summary>Gets the name of the type without list and non-null wrappers.</summary>
    public string NamedType { get; }

    /// <summary>Gets the description, or an empty text.</summary>
    public string Description { get; }

    /// <summary>Gets a value indicating whether the field is deprecated.</summary>
    public bool IsDeprecated { get; }

    /// <summary>Gets the deprecation reason, or an empty text.</summary>
    public string DeprecationReason { get; }
}
