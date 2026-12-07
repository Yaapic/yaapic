namespace Yaapic.Domain.Flows;

/// <summary>How the checks of a condition node combine.</summary>
public enum FlowMatch
{
    /// <summary>Every enabled check must hold.</summary>
    All,

    /// <summary>One enabled check is enough.</summary>
    Any,
}
