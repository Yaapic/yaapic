using Yaapic.Core.Variables;

namespace Yaapic.ViewModels.Requests;

/// <summary>A variable used by a request field and how it resolves.</summary>
/// <param name="Name">The variable name.</param>
/// <param name="IsResolved">Whether the variable is defined in any scope.</param>
/// <param name="Value">The stored value; <see langword="null"/> when unresolved or dynamic (it changes per send).</param>
/// <param name="Scope">The scope the value comes from; <see langword="null"/> when unresolved.</param>
/// <param name="IsSecret">Whether the value comes from a secret row; views must mask it.</param>
/// <param name="Origin">Where a flow variable comes from (for example "Set by 'Login'"); <see langword="null"/> for the scope variables.</param>
/// <param name="Reason">Why an unresolved flow variable has no value here (for example "set by a later block"); <see langword="null"/> for the generic message.</param>
public sealed record VariableHint(string Name, bool IsResolved, string? Value, VariableScopeKind? Scope, bool IsSecret = false, string? Origin = null, string? Reason = null);
