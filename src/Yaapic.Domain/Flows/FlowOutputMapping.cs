namespace Yaapic.Domain.Flows;

/// <summary>Copies an output of the called flow into a variable of the calling flow.</summary>
/// <param name="Output">The output name of the called flow.</param>
/// <param name="Variable">The variable of the calling flow to set.</param>
public sealed record FlowOutputMapping(string Output, string Variable);
