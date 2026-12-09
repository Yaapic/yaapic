using Yaapic.Domain.Flows;

namespace Yaapic.Core.Flows;

/// <summary>A saved request a flow of a bundle points to: its id, with its path as a hint for the workspace that imports it.</summary>
/// <param name="Id">The request id.</param>
/// <param name="Path">"Collection/Folder/Request" in the exporting workspace.</param>
public sealed record FlowRequestReference(Guid Id, string Path);

/// <summary>Flows exported together, with the requests they point to (ADR 0031, "Export and import").</summary>
/// <param name="Flows">The flows: the exported ones, then the flows they call.</param>
/// <param name="Requests">The saved requests the flows point to.</param>
public sealed record FlowBundle(IReadOnlyList<FlowDefinition> Flows, IReadOnlyList<FlowRequestReference> Requests)
{
    /// <summary>Gets the warnings raised while reading the bundle (one per skipped node).</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>Reads and writes the flow export file.</summary>
public interface IFlowBundleFormat
{
    /// <summary>Gets the extension of the file, with the leading dot.</summary>
    string FileExtension { get; }

    /// <summary>Writes a bundle.</summary>
    /// <param name="bundle">The bundle.</param>
    /// <returns>The file text.</returns>
    string Write(FlowBundle bundle);

    /// <summary>Reads a bundle (or a single workspace flow file).</summary>
    /// <param name="text">The file text.</param>
    /// <returns>The bundle.</returns>
    /// <exception cref="Import.ImportException">The text is not a flow export, has an unsupported version or invalid values.</exception>
    FlowBundle Read(string text);
}
