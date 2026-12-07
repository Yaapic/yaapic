using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Yaapic.Core.Export;
using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;

namespace Yaapic.Core.Flows;

/// <summary>Writes a <see cref="FlowRunResult"/> as a deterministic JSON report (ADR 0032).</summary>
public static class FlowReportJson
{
    /// <summary>Writes the report as UTF-8 JSON without a BOM, two-space indentation and <c>\n</c> line ends.</summary>
    /// <param name="result">The flow run result.</param>
    /// <returns>The JSON bytes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    public static byte[] Write(FlowRunResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true,
            IndentSize = 2,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            WriteRoot(w, result);
        }

        return stream.ToArray();
    }

    /// <summary>Builds the suggested file name: <c>{slug}-{yyyyMMdd-HHmmss}.json</c> (UTC start).</summary>
    /// <param name="result">The flow run result.</param>
    /// <returns>The file name.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    public static string SuggestedFileName(FlowRunResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var stamp = result.StartedAt.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return $"{ExportPackager.SafeFileName(result.FlowName, "flow")}-{stamp}.json";
    }

    private static void WriteRoot(Utf8JsonWriter w, FlowRunResult r)
    {
        var s = FlowRunSummary.From(r);
        w.WriteStartObject();
        w.WriteString("schema", "yaapic-flow-run/1");
        w.WriteStartObject("flow");
        w.WriteString("id", r.FlowId.ToString("D", CultureInfo.InvariantCulture));
        w.WriteString("name", r.FlowName);
        w.WriteEndObject();
        w.WriteString("startedAt", RunReportJson.Time(r.StartedAt));
        w.WriteNumber("durationMs", RunReportJson.Ms(r.Duration));
        w.WriteString("status", RunReportJson.Camel(r.Status.ToString()));
        RunReportJson.Str(w, "error", r.Error);
        w.WriteStartObject("summary");
        w.WriteNumber("steps", s.Steps);
        w.WriteNumber("requestsSent", s.RequestsSent);
        w.WriteNumber("stepsFailed", s.StepsFailed);
        w.WriteNumber("stepsInError", s.StepsInError);
        w.WriteNumber("testsPassed", s.TestsPassed);
        w.WriteNumber("testsFailed", s.TestsFailed);
        w.WriteEndObject();
        w.WriteStartArray("variables");
        foreach (var name in r.VariableNames) w.WriteStringValue(name);
        w.WriteEndArray();
        w.WriteStartArray("steps");
        foreach (var step in r.Steps) WriteStep(w, step);
        w.WriteEndArray();
        w.WriteEndObject();
    }

    private static void WriteStep(Utf8JsonWriter w, FlowStepResult s)
    {
        w.WriteStartObject();
        w.WriteNumber("index", s.Index);
        if (s.ParentIndex is { } parent) w.WriteNumber("parent", parent);
        w.WriteString("nodeId", s.NodeId.ToString("D", CultureInfo.InvariantCulture));
        w.WriteString("name", s.NodeName);
        w.WriteString("kind", FlowNodeKinds.ToFileName(s.Kind));
        if (s.CalledFlowId is { } called)
        {
            w.WriteStartObject("subFlow");
            w.WriteString("id", called.ToString("D", CultureInfo.InvariantCulture));
            RunReportJson.Str(w, "name", s.CalledFlowName);
            w.WriteEndObject();
        }

        w.WriteString("outcome", RunReportJson.Camel(s.Outcome.ToString()));
        RunReportJson.Str(w, "port", s.Port);
        w.WriteNumber("durationMs", RunReportJson.Ms(s.Duration));
        if (s.Request is { } q)
        {
            w.WriteStartObject("request");
            w.WriteString("method", q.Method.ToString().ToUpperInvariant());
            w.WriteString("url", q.Url);
            if (q.StatusCode is { } code) w.WriteNumber("status", code);
            else w.WriteNull("status");
            w.WriteNumber("sizeBytes", q.SizeBytes);
            w.WriteEndObject();
        }
        else
        {
            w.WriteNull("request");
        }

        w.WriteStartArray("tests");
        foreach (var t in s.Tests)
        {
            w.WriteStartObject();
            w.WriteString("name", t.Name);
            w.WriteBoolean("passed", t.Passed);
            RunReportJson.Str(w, "message", t.Message);
            w.WriteEndObject();
        }

        w.WriteEndArray();
        RunReportJson.Str(w, "error", s.Error);
        w.WriteEndObject();
    }
}
