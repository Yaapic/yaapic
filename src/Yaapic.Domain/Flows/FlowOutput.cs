namespace Yaapic.Domain.Flows;

/// <summary>An output a flow declares for its callers.</summary>
/// <param name="Name">The output name, which is also the flow variable it reads.</param>
public sealed record FlowOutput(string Name);
