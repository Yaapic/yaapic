namespace Yaapic.Domain.Flows;

/// <summary>The settings of a for-each node.</summary>
/// <param name="Source">The value source of the array.</param>
/// <param name="Name">The header name, JSON path, variable name or template.</param>
/// <param name="ItemVariable">The flow variable that receives each item.</param>
/// <param name="MaxItems">The most items iterated.</param>
public sealed record FlowForEach(string Source, string Name, string ItemVariable = "item", int MaxItems = FlowLimits.DefaultForEachItems);
