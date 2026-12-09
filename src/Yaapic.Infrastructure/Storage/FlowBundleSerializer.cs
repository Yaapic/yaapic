using System.Text;
using VYaml.Annotations;
using VYaml.Parser;
using VYaml.Serialization;
using Yaapic.Core.Flows;
using Yaapic.Core.Import;
using Yaapic.Core.Storage;

namespace Yaapic.Infrastructure.Storage;

/// <summary>
/// Reads and writes the flow export file: a YAML stream whose first document is a header (<c>format</c>, <c>version</c>,
/// <c>requests</c>) and each next document a flow exactly as in <c>flows/*.flow.yaml</c> (ADR 0031, "Export and import").
/// </summary>
public sealed class FlowBundleSerializer : IFlowBundleFormat
{
    /// <summary>The value of the header's <c>format</c> key.</summary>
    public const string Format = "yaapic-flows";

    /// <summary>The header version this build writes and reads.</summary>
    public const int CurrentVersion = 1;

    /// <inheritdoc />
    public string FileExtension => ".flows.yaml";

    /// <inheritdoc />
    public string Write(FlowBundle bundle)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        var header = new FlowBundleHeaderDto
        {
            Format = Format,
            Version = CurrentVersion,
            Requests = [.. bundle.Requests.Select(r => new FlowRequestReferenceDto { Id = r.Id.ToString("D"), Path = r.Path })],
        };
        var sb = new StringBuilder(YamlSerializer.SerializeToString(header).Replace("\r\n", "\n").TrimEnd('\n')).Append('\n');
        foreach (var flow in bundle.Flows)
        {
            sb.Append("---\n").Append(FlowYamlSerializer.Serialize(flow));
        }

        return sb.ToString();
    }

    /// <inheritdoc />
    public FlowBundle Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var documents = Split(text);
        if (documents.Count == 0)
        {
            throw new ImportException("The file is empty.");
        }

        if (documents.Count > FlowTransfer.MaxFlows + 1)
        {
            throw new ImportException($"The file holds more than {FlowTransfer.MaxFlows} flows.");
        }

        var header = Parse(() => YamlSerializer.Deserialize<FlowBundleHeaderDto>(Encoding.UTF8.GetBytes(documents[0])));
        if (header?.Format != Format)
        {
            // A single workspace flow file (flows/*.flow.yaml) imports as a bundle of one flow.
            return documents.Count == 1 && LooksLikeFlow(documents[0])
                ? ReadFlows(documents, [])
                : throw new ImportException("The file is not a Yaapic flow export.");
        }

        if (header.Version > CurrentVersion)
        {
            throw new ImportException($"The file was exported by a newer Yaapic (flow export version {header.Version}); update Yaapic to import it.");
        }

        if (header.Version != CurrentVersion)
        {
            throw new ImportException($"Unsupported flow export version: {header.Version}.");
        }

        var requests = (header.Requests ?? [])
            .Where(r => Guid.TryParseExact(r.Id, "D", out _))
            .Select(r => new FlowRequestReference(Guid.ParseExact(r.Id!, "D"), r.Path ?? ""))
            .ToList();
        return ReadFlows(documents.Skip(1), requests);
    }

    private static FlowBundle ReadFlows(IEnumerable<string> documents, IReadOnlyList<FlowRequestReference> requests)
    {
        var flows = new List<Yaapic.Domain.Flows.FlowDefinition>();
        var warnings = new List<string>();
        var index = 0;
        foreach (var document in documents)
        {
            index++;
            try
            {
                var (flow, flowWarnings) = FlowYamlSerializer.Deserialize(document, $"flow {index}");
                flows.Add(flow);
                warnings.AddRange(flowWarnings);
            }
            catch (StorageException ex)
            {
                throw new ImportException($"Flow {index}: {ex.Message}", ex);
            }
        }

        return new FlowBundle(flows, requests) { Warnings = warnings };
    }

    // Splits a YAML stream on its "---" document markers. A marker at column 0 cannot be scalar content (YAML 1.2, 9.1.2),
    // and every multi-line value of a flow file is an indented block, so the split is exact for the files Yaapic writes.
    private static List<string> Split(string text)
    {
        var documents = new List<string>();
        var current = new StringBuilder();
        foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
        {
            if (line.TrimEnd() == "---")
            {
                Add();
            }
            else
            {
                current.Append(line).Append('\n');
            }
        }

        Add();
        return documents;

        void Add()
        {
            if (current.ToString().Trim().Length > 0)
            {
                documents.Add(current.ToString());
            }

            current.Clear();
        }
    }

    private static bool LooksLikeFlow(string document) =>
        Parse(() => YamlSerializer.Deserialize<FlowFileDto>(Encoding.UTF8.GetBytes(document), ScriptSourceFormatter.Options))?.Nodes is not null;

    private static T Parse<T>(Func<T> parse)
    {
        try
        {
            return parse();
        }
        catch (Exception ex) when (ex is YamlSerializerException or YamlParserException or YamlTokenizerException)
        {
            throw new ImportException($"The file is not valid YAML: {ex.Message}", ex);
        }
    }
}

[YamlObject(NamingConvention.LowerCamelCase)]
internal partial class FlowBundleHeaderDto
{
    public string? Format { get; set; }

    public int Version { get; set; }

    public List<FlowRequestReferenceDto>? Requests { get; set; }
}

[YamlObject(NamingConvention.LowerCamelCase)]
internal partial class FlowRequestReferenceDto
{
    public string? Id { get; set; }

    public string? Path { get; set; }
}

