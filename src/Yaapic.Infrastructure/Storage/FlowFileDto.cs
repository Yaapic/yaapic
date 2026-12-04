using VYaml.Annotations;

namespace Yaapic.Infrastructure.Storage;

[YamlObject(NamingConvention.LowerCamelCase)]
internal partial class FlowFileDto
{
    public int Version { get; set; }

    public string? Id { get; set; }

    public string? Name { get; set; }

    public List<KeyValueDto>? Variables { get; set; }

    public List<FlowInputFileDto>? Inputs { get; set; }

    public List<FlowOutputFileDto>? Outputs { get; set; }

    public List<FlowNodeFileDto>? Nodes { get; set; }

    public List<FlowEdgeFileDto>? Edges { get; set; }
}

[YamlObject(NamingConvention.LowerCamelCase)]
internal partial class FlowNodeFileDto
{
    public string? Id { get; set; }

    public string? Kind { get; set; }

    public string? Name { get; set; }

    public double X { get; set; }

    public double Y { get; set; }

    public string? Request { get; set; }

    public FlowScriptFileDto? Script { get; set; }

    public string? Match { get; set; }

    public List<FlowCheckFileDto>? Checks { get; set; }

    public FlowForEachFileDto? ForEach { get; set; }

    public int? DelayMs { get; set; }

    public List<FlowAssignmentFileDto>? Assignments { get; set; }

    public string? Flow { get; set; }

    public List<FlowAssignmentFileDto>? Inputs { get; set; }

    public List<FlowOutputMappingFileDto>? Outputs { get; set; }
}

[YamlObject(NamingConvention.LowerCamelCase)]
internal partial class FlowInputFileDto
{
    public string? Name { get; set; }

    public string? Default { get; set; }
}

[YamlObject(NamingConvention.LowerCamelCase)]
internal partial class FlowOutputFileDto
{
    public string? Name { get; set; }
}

[YamlObject(NamingConvention.LowerCamelCase)]
internal partial class FlowOutputMappingFileDto
{
    public string? Output { get; set; }

    public string? Variable { get; set; }
}

[YamlObject(NamingConvention.LowerCamelCase)]
internal partial class FlowScriptFileDto
{
    public string? Language { get; set; }

    public ScriptSourceText? Source { get; set; }
}

[YamlObject(NamingConvention.LowerCamelCase)]
internal partial class FlowForEachFileDto
{
    public string? Source { get; set; }

    public string? Name { get; set; }

    public string? ItemVariable { get; set; }

    public int? MaxItems { get; set; }
}

[YamlObject(NamingConvention.LowerCamelCase)]
internal partial class FlowCheckFileDto
{
    public string? Source { get; set; }

    public string? Name { get; set; }

    public string? Operator { get; set; }

    public string? Value { get; set; }

    public bool? Enabled { get; set; }

    public string? Label { get; set; }
}

[YamlObject(NamingConvention.LowerCamelCase)]
internal partial class FlowAssignmentFileDto
{
    public string? Variable { get; set; }

    public string? Source { get; set; }

    public string? Name { get; set; }
}

[YamlObject(NamingConvention.LowerCamelCase)]
internal partial class FlowEdgeFileDto
{
    public string? Id { get; set; }

    public string? From { get; set; }

    public string? Port { get; set; }

    public string? To { get; set; }
}
