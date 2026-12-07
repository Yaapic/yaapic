using System.Globalization;
using System.Text;
using System.Xml;
using Yaapic.Core.Export;
using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;

namespace Yaapic.Core.Flows;

/// <summary>Writes a <see cref="FlowRunResult"/> as JUnit XML for CI tools (ADR 0032).</summary>
public static class FlowReportJUnit
{
    /// <summary>Writes the report as UTF-8 XML without a BOM, two-space indentation and <c>\n</c> line ends.</summary>
    /// <param name="result">The flow run result.</param>
    /// <returns>The XML bytes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    public static byte[] Write(FlowRunResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var stamp = result.StartedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        var steps = result.Steps.Where(static s => s.Tests.Count > 0 || s.Error is not null).ToList();

        using var stream = new MemoryStream();
        var settings = new XmlWriterSettings
        {
            Indent = true,
            IndentChars = "  ",
            NewLineChars = "\n",
            Encoding = new UTF8Encoding(false),
        };
        using (var w = XmlWriter.Create(stream, settings))
        {
            w.WriteStartDocument();
            w.WriteStartElement("testsuites");
            w.WriteAttributeString("name", RunReportJUnit.Clean(result.FlowName));
            w.WriteAttributeString("tests", RunReportJUnit.Num(steps.Sum(static s => Count(s))));
            w.WriteAttributeString("failures", RunReportJUnit.Num(steps.Sum(static s => s.Tests.Count(static t => !t.Passed))));
            w.WriteAttributeString("errors", RunReportJUnit.Num(steps.Count(static s => s.Error is not null)));
            w.WriteAttributeString("time", RunReportJUnit.Seconds(result.Duration));
            var byIndex = result.Steps.ToDictionary(static s => s.Index);
            foreach (var s in steps) WriteSuite(w, s, stamp, byIndex);
            w.WriteEndElement();
            w.WriteEndDocument();
        }

        return stream.ToArray();
    }

    /// <summary>Builds the suggested file name: <c>{slug}-{yyyyMMdd-HHmmss}.xml</c> (UTC start).</summary>
    /// <param name="result">The flow run result.</param>
    /// <returns>The file name.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    public static string SuggestedFileName(FlowRunResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var stamp = result.StartedAt.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return $"{ExportPackager.SafeFileName(result.FlowName, "flow")}-{stamp}.xml";
    }

    private static int Count(FlowStepResult s) => s.Tests.Count + (s.Error is null ? 0 : 1);

    private static void WriteSuite(XmlWriter w, FlowStepResult s, string stamp, Dictionary<int, FlowStepResult> byIndex)
    {
        var path = new List<string>();
        for (var p = s.ParentIndex; p is { } i && byIndex.TryGetValue(i, out var parent); p = parent.ParentIndex) path.Insert(0, parent.NodeName);
        path.Add(s.NodeName);
        var className = RunReportJUnit.Clean($"{s.Index} / {string.Join(" / ", path)}");
        w.WriteStartElement("testsuite");
        w.WriteAttributeString("name", className);
        w.WriteAttributeString("tests", RunReportJUnit.Num(Count(s)));
        w.WriteAttributeString("failures", RunReportJUnit.Num(s.Tests.Count(static t => !t.Passed)));
        w.WriteAttributeString("errors", RunReportJUnit.Num(s.Error is null ? 0 : 1));
        w.WriteAttributeString("time", RunReportJUnit.Seconds(s.Duration));
        w.WriteAttributeString("timestamp", stamp);
        w.WriteStartElement("properties");
        RunReportJUnit.Property(w, "kind", FlowNodeKinds.ToFileName(s.Kind));
        if (s.ParentIndex is { } pi && byIndex.TryGetValue(pi, out var enclosing) && enclosing.CalledFlowName is { } flowName)
            RunReportJUnit.Property(w, "flow", flowName);
        if (s.Request is { } q)
        {
            RunReportJUnit.Property(w, "method", q.Method.ToString().ToUpperInvariant());
            RunReportJUnit.Property(w, "url", q.Url);
            if (q.StatusCode is { } code) RunReportJUnit.Property(w, "status", RunReportJUnit.Num(code));
        }

        w.WriteEndElement();
        foreach (var t in s.Tests)
        {
            w.WriteStartElement("testcase");
            w.WriteAttributeString("name", RunReportJUnit.Clean(t.Name));
            w.WriteAttributeString("classname", className);
            w.WriteAttributeString("time", RunReportJUnit.Seconds(t.Duration));
            if (!t.Passed)
            {
                w.WriteStartElement("failure");
                w.WriteAttributeString("message", RunReportJUnit.Clean(t.Message ?? "failed"));
                w.WriteEndElement();
            }

            w.WriteEndElement();
        }

        if (s.Error is not null)
        {
            w.WriteStartElement("testcase");
            w.WriteAttributeString("name", "step");
            w.WriteAttributeString("classname", className);
            w.WriteAttributeString("time", RunReportJUnit.Seconds(s.Duration));
            w.WriteStartElement("error");
            w.WriteAttributeString("message", RunReportJUnit.Clean(s.Error));
            w.WriteEndElement();
            w.WriteEndElement();
        }

        w.WriteEndElement();
    }
}
