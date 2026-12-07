using System.Text;
using VYaml.Parser;
using VYaml.Serialization;
using Yaapic.Core.Storage;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Scripting;

namespace Yaapic.Infrastructure.Storage;

/// <summary>Reads and writes flow files in the format described in <c>docs/file-format.md</c>.</summary>
public static class FlowYamlSerializer
{
    private const int CurrentVersion = 1;

    // Node-level keys (indent 2) that VYaml writes as null for the kinds that do not use them.
    private static readonly string[] NullNodeKeys =
        ["\n  request: null", "\n  script: null", "\n  match: null", "\n  checks: null", "\n  forEach: null", "\n  delayMs: null", "\n  assignments: null", "\n  flow: null", "\n  inputs: null", "\n  outputs: null", "\n  default: null"];

    /// <summary>Serializes a flow to YAML with <c>\n</c> line endings and a single trailing newline.</summary>
    /// <param name="flow">The flow to serialize.</param>
    /// <returns>The YAML document.</returns>
    public static string Serialize(FlowDefinition flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        var dto = new FlowFileDto
        {
            Version = CurrentVersion,
            Id = flow.Id.ToString("D"),
            Name = flow.Name,
            Variables = [.. flow.Variables.Select(v => KeyValueMapper.ToDto(v, false))],
            Inputs = flow.Inputs.Count == 0 ? null : [.. flow.Inputs.Select(i => new FlowInputFileDto { Name = i.Name, Default = i.Default })],
            Outputs = flow.Outputs.Count == 0 ? null : [.. flow.Outputs.Select(o => new FlowOutputFileDto { Name = o.Name })],
            Nodes = [.. flow.Nodes.Select(ToDto)],
            Edges = [.. flow.Edges.Select(e => new FlowEdgeFileDto
            {
                Id = e.Id.ToString("D"),
                From = e.From.ToString("D"),
                Port = e.Port,
                To = e.To.ToString("D"),
            })],
        };
        var yaml = YamlSerializer.SerializeToString(dto, ScriptSourceFormatter.Options).Replace("\r\n", "\n");
        yaml = KeyValueMapper.StripNullSecret(yaml).Replace("\ninputs: null", "").Replace("\noutputs: null", "");
        foreach (var key in NullNodeKeys)
        {
            yaml = yaml.Replace(key, "");
        }

        return yaml.TrimEnd('\n') + "\n";
    }

    /// <summary>Parses a flow file.</summary>
    /// <param name="yaml">The YAML document.</param>
    /// <param name="fileName">The file name used in warnings.</param>
    /// <returns>The flow and the warnings (one per skipped node).</returns>
    /// <exception cref="StorageException">The document is malformed, has an unsupported version or invalid values.</exception>
    public static (FlowDefinition Flow, IReadOnlyList<string> Warnings) Deserialize(string yaml, string fileName)
    {
        ArgumentNullException.ThrowIfNull(yaml);
        FlowFileDto? dto;
        try
        {
            dto = YamlSerializer.Deserialize<FlowFileDto>(Encoding.UTF8.GetBytes(yaml), ScriptSourceFormatter.Options);
        }
        catch (Exception ex) when (ex is YamlSerializerException or YamlParserException or YamlTokenizerException)
        {
            throw new StorageException($"Invalid flow file: {ex.Message}", ex);
        }

        if (dto is null)
        {
            throw new StorageException("Invalid flow file: empty document");
        }

        if (dto.Version != CurrentVersion)
        {
            throw new StorageException($"Unsupported flow file version: {dto.Version}");
        }

        var warnings = new List<string>();
        var nodes = new List<FlowNode>();
        var skipped = new HashSet<Guid>();
        foreach (var n in dto.Nodes ?? [])
        {
            var id = ParseId(n.Id, "flow node");
            if (FlowNodeKinds.TryParse(n.Kind ?? "", out var kind))
            {
                nodes.Add(FromDto(n, id, kind));
            }
            else
            {
                skipped.Add(id);
                warnings.Add($"{fileName}: node '{n.Name}' has an unknown kind '{n.Kind}' and was skipped.");
            }
        }

        var edges = (dto.Edges ?? [])
            .Select(e => new FlowEdge(ParseId(e.Id, "flow edge"), ParseId(e.From, "flow edge"), e.Port ?? "", ParseId(e.To, "flow edge")))
            .Where(e => !skipped.Contains(e.From) && !skipped.Contains(e.To))
            .ToList();
        var flow = new FlowDefinition(
            ParseId(dto.Id, "flow"),
            string.IsNullOrWhiteSpace(dto.Name) ? "Untitled" : dto.Name,
            [.. (dto.Variables ?? []).Select(v => KeyValueMapper.FromDto(v, false))],
            nodes,
            edges)
        {
            Inputs = [.. (dto.Inputs ?? []).Select(i => new FlowInput(i.Name ?? "", i.Default))],
            Outputs = [.. (dto.Outputs ?? []).Select(o => new FlowOutput(o.Name ?? ""))],
        };
        return (flow, warnings);
    }

    private static FlowNodeFileDto ToDto(FlowNode n)
    {
        var dto = new FlowNodeFileDto
        {
            Id = n.Id.ToString("D"),
            Kind = FlowNodeKinds.ToFileName(n.Kind),
            Name = n.Name,
            X = n.X,
            Y = n.Y,
        };
        switch (n.Kind)
        {
            case FlowNodeKind.Request:
                dto.Request = (n.RequestId ?? Guid.Empty).ToString("D");
                break;
            case FlowNodeKind.Script:
                var script = n.Script ?? ScriptBlock.Empty;
                dto.Script = new FlowScriptFileDto { Language = script.Language.ToText(), Source = new ScriptSourceText(script.Source) };
                break;
            case FlowNodeKind.Condition:
                dto.Match = n.Match == FlowMatch.Any ? "any" : "all";
                dto.Checks = [.. n.Checks.Select(ToDto)];
                break;
            case FlowNodeKind.Assert:
                dto.Checks = [.. n.Checks.Select(ToDto)];
                break;
            case FlowNodeKind.ForEach:
                var f = n.ForEach ?? new FlowForEach(FlowValueSources.Body, "");
                dto.ForEach = new FlowForEachFileDto { Source = f.Source, Name = f.Name, ItemVariable = f.ItemVariable, MaxItems = f.MaxItems };
                break;
            case FlowNodeKind.Delay:
                dto.DelayMs = n.DelayMs;
                break;
            case FlowNodeKind.SetVariable:
                dto.Assignments = [.. n.Assignments.Select(a => new FlowAssignmentFileDto { Variable = a.Variable, Source = a.Source, Name = a.Name })];
                break;
            case FlowNodeKind.Flow:
                dto.Flow = (n.FlowId ?? Guid.Empty).ToString("D");
                dto.Inputs = n.Inputs.Count == 0 ? null : [.. n.Inputs.Select(a => new FlowAssignmentFileDto { Variable = a.Variable, Source = a.Source, Name = a.Name })];
                dto.Outputs = n.Outputs.Count == 0 ? null : [.. n.Outputs.Select(o => new FlowOutputMappingFileDto { Output = o.Output, Variable = o.Variable })];
                break;
        }

        return dto;
    }

    private static FlowCheckFileDto ToDto(FlowCheck c) => new()
    {
        Source = c.Source,
        Name = c.Name,
        Operator = c.Operator,
        Value = c.Value,
        Enabled = c.Enabled,
        Label = c.Label,
    };

    private static FlowNode FromDto(FlowNodeFileDto n, Guid id, FlowNodeKind kind)
    {
        var node = new FlowNode(id, kind, n.Name ?? "", n.X, n.Y);
        return kind switch
        {
            FlowNodeKind.Request => node with { RequestId = Guid.TryParseExact(n.Request, "D", out var r) && r != Guid.Empty ? r : null },
            FlowNodeKind.Script => node with
            {
                Script = n.Script is null
                    ? ScriptBlock.Empty
                    : new ScriptBlock(
                        ScriptLanguageExtensions.TryParse(n.Script.Language, out var lang) ? lang : ScriptLanguage.JavaScript,
                        n.Script.Source?.Value ?? ""),
            },
            FlowNodeKind.Condition => node with
            {
                Match = string.Equals(n.Match, "any", StringComparison.OrdinalIgnoreCase) ? FlowMatch.Any : FlowMatch.All,
                Checks = [.. (n.Checks ?? []).Select(FromDto)],
            },
            FlowNodeKind.Assert => node with { Checks = [.. (n.Checks ?? []).Select(FromDto)] },
            FlowNodeKind.ForEach => node with
            {
                ForEach = new FlowForEach(
                    n.ForEach?.Source ?? FlowValueSources.Body,
                    n.ForEach?.Name ?? "",
                    n.ForEach?.ItemVariable ?? "item",
                    n.ForEach?.MaxItems ?? FlowLimits.DefaultForEachItems),
            },
            FlowNodeKind.Delay => node with { DelayMs = n.DelayMs ?? 0 },
            FlowNodeKind.SetVariable => node with
            {
                Assignments = [.. (n.Assignments ?? []).Select(a => new FlowAssignment(a.Variable ?? "", a.Source ?? "", a.Name ?? ""))],
            },
            FlowNodeKind.Flow => node with
            {
                FlowId = Guid.TryParseExact(n.Flow, "D", out var f) && f != Guid.Empty ? f : null,
                Inputs = [.. (n.Inputs ?? []).Select(a => new FlowAssignment(a.Variable ?? "", a.Source ?? "", a.Name ?? ""))],
                Outputs = [.. (n.Outputs ?? []).Select(o => new FlowOutputMapping(o.Output ?? "", o.Variable ?? ""))],
            },
            _ => node,
        };
    }

    private static FlowCheck FromDto(FlowCheckFileDto c) =>
        new(c.Source ?? "", c.Name ?? "", c.Operator ?? "", c.Value ?? "", c.Enabled ?? true, c.Label ?? "");

    private static Guid ParseId(string? text, string what) =>
        Guid.TryParseExact(text, "D", out var id) ? id : throw new StorageException($"Invalid {what} id: '{text}'");
}
