using System.Text;
using System.Text.Json;
using System.Xml;
using Yaapic.Core.Flows;
using Yaapic.Core.Runner;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using TestResult = Yaapic.Domain.Scripting.TestResult;

namespace Yaapic.Core.Tests.Flows;

public class FlowReportTests
{
    private static readonly Guid FlowId = Guid.Parse("00000000-0000-0000-0000-0000000000f1");

    private static Guid Id(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static FlowRunResult Sample(string name = "My flow", params string[] variables)
    {
        var req = new RunRequestResult(Id(100), "Get", "", HttpMethodKind.Get, "{{base}}/a", RunRequestOutcome.Passed, 200,
            TimeSpan.FromMilliseconds(40), 12, [], [], null);
        var steps = new[]
        {
            new FlowStepResult(0, Id(1), "Get", FlowNodeKind.Request, FlowStepOutcome.Passed, "out", TimeSpan.FromMilliseconds(40), req,
                [new TestResult("ok", true, null, TimeSpan.Zero, "x"), new TestResult("fast", true, null, TimeSpan.Zero, "x")], [], null),
            new FlowStepResult(1, Id(2), "Check", FlowNodeKind.Assert, FlowStepOutcome.Failed, null, TimeSpan.FromMilliseconds(5), null,
                [new TestResult("is 2", false, "got 3", TimeSpan.Zero, "x")], [], null),
            new FlowStepResult(2, Id(3), "Cond", FlowNodeKind.Condition, FlowStepOutcome.Passed, "true", TimeSpan.Zero, null, [], [], null),
        };
        return new FlowRunResult(FlowId, name, new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
            TimeSpan.FromMilliseconds(50), RunStatus.Completed, null, steps, variables);
    }

    private static string Text(byte[] b) => Encoding.UTF8.GetString(b);

    private static string Kinds(string text) => text
        .Replace("KIND0", FlowNodeKinds.ToFileName(FlowNodeKind.Request))
        .Replace("KIND1", FlowNodeKinds.ToFileName(FlowNodeKind.Assert))
        .Replace("KIND2", FlowNodeKinds.ToFileName(FlowNodeKind.Condition))
        .ReplaceLineEndings("\n");

    [Fact]
    public void Json_matches_the_expected_text_and_parses()
    {
        var bytes = FlowReportJson.Write(Sample());
        const string expected = """
            {
              "schema": "yaapic-flow-run/1",
              "flow": {
                "id": "00000000-0000-0000-0000-0000000000f1",
                "name": "My flow"
              },
              "startedAt": "2026-01-02T03:04:05.000Z",
              "durationMs": 50,
              "status": "completed",
              "error": null,
              "summary": {
                "steps": 3,
                "requestsSent": 1,
                "stepsFailed": 1,
                "stepsInError": 0,
                "testsPassed": 2,
                "testsFailed": 1
              },
              "variables": [],
              "steps": [
                {
                  "index": 0,
                  "nodeId": "00000000-0000-0000-0000-000000000001",
                  "name": "Get",
                  "kind": "KIND0",
                  "outcome": "passed",
                  "port": "out",
                  "durationMs": 40,
                  "request": {
                    "method": "GET",
                    "url": "{{base}}/a",
                    "status": 200,
                    "sizeBytes": 12
                  },
                  "tests": [
                    {
                      "name": "ok",
                      "passed": true,
                      "message": null
                    },
                    {
                      "name": "fast",
                      "passed": true,
                      "message": null
                    }
                  ],
                  "error": null
                },
                {
                  "index": 1,
                  "nodeId": "00000000-0000-0000-0000-000000000002",
                  "name": "Check",
                  "kind": "KIND1",
                  "outcome": "failed",
                  "port": null,
                  "durationMs": 5,
                  "request": null,
                  "tests": [
                    {
                      "name": "is 2",
                      "passed": false,
                      "message": "got 3"
                    }
                  ],
                  "error": null
                },
                {
                  "index": 2,
                  "nodeId": "00000000-0000-0000-0000-000000000003",
                  "name": "Cond",
                  "kind": "KIND2",
                  "outcome": "passed",
                  "port": "true",
                  "durationMs": 0,
                  "request": null,
                  "tests": [],
                  "error": null
                }
              ]
            }
            """;
        Assert.Equal(Kinds(expected), Text(bytes));
        using var doc = JsonDocument.Parse(bytes);
        Assert.Equal("yaapic-flow-run/1", doc.RootElement.GetProperty("schema").GetString());
    }

    [Fact]
    public void Json_writes_variable_names_only()
    {
        var text = Text(FlowReportJson.Write(Sample("f", "token")));
        Assert.Equal(1, text.Split("\"token\"").Length - 1);
        using var doc = JsonDocument.Parse(text);
        Assert.Equal("token", doc.RootElement.GetProperty("variables")[0].GetString());
    }

    [Fact]
    public void JUnit_matches_the_expected_text_and_skips_empty_steps()
    {
        var bytes = FlowReportJUnit.Write(Sample());
        const string expected = """
            <?xml version="1.0" encoding="utf-8"?>
            <testsuites name="My flow" tests="3" failures="1" errors="0" time="0.050">
              <testsuite name="0 / Get" tests="2" failures="0" errors="0" time="0.040" timestamp="2026-01-02T03:04:05Z">
                <properties>
                  <property name="kind" value="KIND0" />
                  <property name="method" value="GET" />
                  <property name="url" value="{{base}}/a" />
                  <property name="status" value="200" />
                </properties>
                <testcase name="ok" classname="0 / Get" time="0.000" />
                <testcase name="fast" classname="0 / Get" time="0.000" />
              </testsuite>
              <testsuite name="1 / Check" tests="1" failures="1" errors="0" time="0.005" timestamp="2026-01-02T03:04:05Z">
                <properties>
                  <property name="kind" value="KIND1" />
                </properties>
                <testcase name="is 2" classname="1 / Check" time="0.000">
                  <failure message="got 3" />
                </testcase>
              </testsuite>
            </testsuites>
            """;
        Assert.Equal(Kinds(expected), Text(bytes));
        using var reader = XmlReader.Create(new MemoryStream(bytes));
        while (reader.Read())
        {
        }
    }

    [Fact]
    public void JUnit_writes_a_step_error_as_an_error_testcase()
    {
        var step = new FlowStepResult(0, Id(1), "Boom", FlowNodeKind.Script, FlowStepOutcome.Error, null, TimeSpan.Zero, null, [], [], "bad");
        var text = Text(FlowReportJUnit.Write(Sample() with { Steps = [step] }));
        Assert.Contains("<testcase name=\"step\"", text);
        Assert.Contains("<error message=\"bad\" />", text);
        Assert.Contains("errors=\"1\"", text);
    }

    [Fact]
    public void Suggested_file_names_use_the_slug_and_a_fallback()
    {
        Assert.Equal("my-flow-20260102-030405.json", FlowReportJson.SuggestedFileName(Sample()));
        Assert.Equal("my-flow-20260102-030405.xml", FlowReportJUnit.SuggestedFileName(Sample()));
        Assert.Equal("flow-20260102-030405.json", FlowReportJson.SuggestedFileName(Sample("???")));
        Assert.Equal("flow-20260102-030405.xml", FlowReportJUnit.SuggestedFileName(Sample("")));
    }

    private static FlowRunResult Nested()
    {
        var inner = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
        var deep = Guid.Parse("00000000-0000-0000-0000-0000000000a2");
        var steps = new[]
        {
            new FlowStepResult(0, Id(1), "Outer", FlowNodeKind.Flow, FlowStepOutcome.Passed, "out", TimeSpan.Zero, null, [], [], null)
                { CalledFlowId = inner, CalledFlowName = "Inner" },
            new FlowStepResult(1, Id(2), "Mid", FlowNodeKind.Flow, FlowStepOutcome.Passed, "out", TimeSpan.Zero, null, [], [], null)
                { ParentIndex = 0, Depth = 1, CalledFlowId = deep, CalledFlowName = "Deep" },
            new FlowStepResult(2, Id(3), "Leaf", FlowNodeKind.Assert, FlowStepOutcome.Passed, null, TimeSpan.Zero, null,
                [new TestResult("ok", true, null, TimeSpan.Zero, "x")], [], null) { ParentIndex = 1, Depth = 2 },
            new FlowStepResult(3, Id(4), "Direct", FlowNodeKind.Assert, FlowStepOutcome.Passed, null, TimeSpan.Zero, null,
                [new TestResult("ok", true, null, TimeSpan.Zero, "x")], [], null) { ParentIndex = 0, Depth = 1 },
        };
        return Sample() with { Steps = steps };
    }

    [Fact]
    public void Json_writes_parent_and_sub_flow_on_nested_steps_only()
    {
        var bytes = FlowReportJson.Write(Nested());
        using var doc = JsonDocument.Parse(bytes);
        var s = doc.RootElement.GetProperty("steps");
        Assert.False(s[0].TryGetProperty("parent", out _));
        Assert.Equal("00000000-0000-0000-0000-0000000000a1", s[0].GetProperty("subFlow").GetProperty("id").GetString());
        Assert.Equal("Inner", s[0].GetProperty("subFlow").GetProperty("name").GetString());
        Assert.Equal(0, s[1].GetProperty("parent").GetInt32());
        Assert.Equal("Deep", s[1].GetProperty("subFlow").GetProperty("name").GetString());
        Assert.Equal(1, s[2].GetProperty("parent").GetInt32());
        Assert.False(s[2].TryGetProperty("subFlow", out _));
        var text = Text(bytes).ReplaceLineEndings("\n");
        Assert.Contains("\"index\": 1,\n      \"parent\": 0,\n", text);
        Assert.Contains("\"kind\": \"flow\",\n      \"subFlow\": {\n        \"id\": \"00000000-0000-0000-0000-0000000000a2\",\n        \"name\": \"Deep\"\n      },\n      \"outcome\"", text);
    }

    [Fact]
    public void JUnit_names_nested_suites_with_their_path_and_flow_property()
    {
        var text = Text(FlowReportJUnit.Write(Nested())).ReplaceLineEndings("\n");
        Assert.Contains("<testsuite name=\"2 / Outer / Mid / Leaf\"", text);
        Assert.Contains("<testsuite name=\"3 / Outer / Direct\"", text);
        Assert.Contains("<property name=\"flow\" value=\"Deep\" />", text);
        Assert.Contains("<property name=\"flow\" value=\"Inner\" />", text);
        using var reader = XmlReader.Create(new MemoryStream(FlowReportJUnit.Write(Nested())));
        while (reader.Read())
        {
        }
    }
}
