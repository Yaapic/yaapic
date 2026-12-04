namespace Yaapic.Domain.Flows;

/// <summary>An input a flow declares for its callers.</summary>
/// <param name="Name">The input name, which is also the flow variable it sets.</param>
/// <param name="Default">The default value, or <see langword="null"/> when the input is required.</param>
public sealed record FlowInput(string Name, string? Default)
{
    /// <summary>Gets a value telling whether callers must map this input.</summary>
    public bool IsRequired => Default is null;
}
