using System.Text.Json;
using Yaapic.Core.Flows;
using Yaapic.Core.Variables;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;

namespace Yaapic.Core.Tests.Flows;

public class FlowValueReaderTests
{
    private sealed class Vars(params (string Key, string Value)[] items) : IVariableSource
    {
        public bool TryGet(string name, out string value)
        {
            foreach (var (k, v) in items)
            {
                if (k == name)
                {
                    value = v;
                    return true;
                }
            }

            value = "";
            return false;
        }
    }

    private static readonly Vars NoVars = new();

    private static FlowPayload P(string? body = null, int? status = 200, params KeyValueEntry[] headers) =>
        new(status, headers, body, Guid.NewGuid(), null);

    private static FlowCheck C(string source, string name, string op, string value = "") => new(source, name, op, value);

    private static IReadOnlyList<string> Read(string source, string name, FlowPayload p, IVariableSource? v = null) =>
        FlowValueReader.Read(source, name, p, v ?? NoVars);

    private static bool Met(FlowCheck c, FlowPayload p, IVariableSource? v = null) => FlowValueReader.IsMet(c, p, v ?? NoVars, out _);

    [Fact]
    public void Status_present_and_missing()
    {
        Assert.Equal(["200"], Read("status", "", P()));
        Assert.Empty(Read("status", "", P(status: null)));
    }

    [Fact]
    public void Header_is_case_insensitive_and_returns_every_value()
    {
        var p = P(null, 200, new("X-Id", "1"), new("x-id", "2"), new("Other", "3"));
        Assert.Equal(["1", "2"], Read("header", "X-ID", p));
        Assert.Empty(Read("header", "nope", p));
    }

    [Fact]
    public void Body_whole_and_paths()
    {
        var p = P("{\"s\":\"a\",\"n\":12,\"o\":{\"k\":1},\"a\":[1,2]}");
        Assert.Equal([p.Body!], Read("body", "", p));
        Assert.Empty(Read("body", "", P()));
        Assert.Equal(["a"], Read("body", "s", p));
        Assert.Equal(["12"], Read("body", "n", p));
        Assert.Equal(["{\"k\":1}"], Read("body", "o", p));
        Assert.Equal(["[1,2]"], Read("body", "a", p));
        Assert.Equal(["2"], Read("body", "a[1]", p));
        Assert.Empty(Read("body", "missing", p));
        Assert.Empty(Read("body", "s", P("not json")));
    }

    [Fact]
    public void Variable_and_text_sources()
    {
        var v = new Vars(("a", "1"), ("b", "2"));
        Assert.Equal(["1"], Read("variable", "a", P(), v));
        Assert.Empty(Read("variable", "zz", P(), v));
        Assert.Equal(["1-2"], Read("text", "{{a}}-{{b}}", P(), v));
        Assert.Empty(Read("unknown", "a", P(), v));
    }

    [Theory]
    [InlineData("equals", "200", true)]
    [InlineData("equals", "201", false)]
    [InlineData("notEquals", "201", true)]
    [InlineData("notEquals", "200", false)]
    [InlineData("contains", "20", true)]
    [InlineData("contains", "3", false)]
    [InlineData("notContains", "3", true)]
    [InlineData("notContains", "20", false)]
    [InlineData("regex", "^2\\d\\d$", true)]
    [InlineData("regex", "^3", false)]
    [InlineData("regex", "(", false)]
    [InlineData("exists", "", true)]
    [InlineData("greaterThan", "199", true)]
    [InlineData("greaterThan", "200", false)]
    [InlineData("lessThan", "201", true)]
    [InlineData("lessThan", "200", false)]
    public void Operators(string op, string value, bool expected) =>
        Assert.Equal(expected, Met(C("status", "", op, value), P()));

    [Fact]
    public void Missing_operator_and_unknown_operator()
    {
        Assert.True(Met(C("status", "", "missing"), P(status: null)));
        Assert.False(Met(C("status", "", "missing"), P()));
        Assert.False(Met(C("status", "", "bogus"), P()));
    }

    [Fact]
    public void Regex_timeout_is_not_met()
    {
        var p = P(new string('a', 40) + "!");
        Assert.False(Met(C("body", "", "regex", "^(a+)+$"), p));
    }

    [Theory]
    [InlineData("5", "3", "greaterThan", true)]
    [InlineData("2.5", "2.25", "greaterThan", true)]
    [InlineData("1e3", "999", "greaterThan", true)]
    [InlineData("2.5", "2.75", "lessThan", true)]
    [InlineData("abc", "1", "greaterThan", false)]
    [InlineData("1", "abc", "lessThan", false)]
    public void Numeric_comparisons(string actual, string expected, string op, bool met) =>
        Assert.Equal(met, Met(C("body", "", op, expected), P(actual)));

    [Fact]
    public void Value_is_a_template_and_actual_is_reported()
    {
        var v = new Vars(("code", "200"));
        Assert.True(FlowValueReader.IsMet(C("status", "", "equals", "{{code}}"), P(), v, out var actual));
        Assert.Equal("200", actual);
        FlowValueReader.IsMet(C("header", "x", "exists"), P(), v, out actual);
        Assert.Equal("(none)", actual);
    }

    [Fact]
    public void Matches_combines_enabled_checks()
    {
        var ok = C("status", "", "equals", "200");
        var ko = C("status", "", "equals", "500");
        var disabledKo = ko with { Enabled = false };
        Assert.False(FlowValueReader.Matches(FlowMatch.All, [ok, ko], P(), NoVars));
        Assert.True(FlowValueReader.Matches(FlowMatch.Any, [ok, ko], P(), NoVars));
        Assert.False(FlowValueReader.Matches(FlowMatch.Any, [ko], P(), NoVars));
        Assert.True(FlowValueReader.Matches(FlowMatch.All, [], P(), NoVars));
        Assert.True(FlowValueReader.Matches(FlowMatch.Any, [disabledKo], P(), NoVars));
        Assert.True(FlowValueReader.Matches(FlowMatch.All, [ok, disabledKo], P(), NoVars));
    }

    [Fact]
    public void CheckLabel_generated_and_custom()
    {
        Assert.Equal("status equals 200", FlowValueReader.CheckLabel(C("status", "", "equals", "200")));
        Assert.Equal("header X exists", FlowValueReader.CheckLabel(C("header", "X", "exists")));
        Assert.Equal("Mine", FlowValueReader.CheckLabel(C("status", "", "equals", "200") with { Label = "Mine" }));
    }

    [Fact]
    public void TryListItems_array_cut_at_max()
    {
        var p = P("{\"a\":[1,2,3]}");
        Assert.True(FlowValueReader.TryListItems(new("body", "a", "item", 2), p, NoVars, out var items));
        Assert.Equal(["1", "2"], items.Select(i => i.GetRawText()));
        Assert.True(FlowValueReader.TryListItems(new("body", "", "item", 5), P("[7]"), NoVars, out items));
        Assert.Single(items);
    }

    [Fact]
    public void TryListItems_empty_object_and_non_json()
    {
        Assert.True(FlowValueReader.TryListItems(new("body", "", "item", 5), P("[]"), NoVars, out var items));
        Assert.Empty(items);
        Assert.False(FlowValueReader.TryListItems(new("body", "", "item", 5), P("{}"), NoVars, out _));
        Assert.False(FlowValueReader.TryListItems(new("body", "", "item", 5), P(), NoVars, out _));
        var v = new Vars(("arr", "[1,2]"), ("bad", "nope"));
        Assert.True(FlowValueReader.TryListItems(new("variable", "arr", "item", 5), P(), v, out items));
        Assert.Equal(2, items.Count);
        Assert.False(FlowValueReader.TryListItems(new("variable", "bad", "item", 5), P(), v, out _));
        Assert.False(FlowValueReader.TryListItems(new("variable", "none", "item", 5), P(), v, out _));
        Assert.False(FlowValueReader.TryListItems(new("status", "", "item", 5), P(), v, out _));
    }

    [Fact]
    public void FromItem_keeps_request_id_and_clears_status_and_headers()
    {
        var input = P("[1]", 200, new KeyValueEntry("A", "b"));
        using var doc = JsonDocument.Parse("{\"x\":1}");
        var p = FlowPayload.FromItem(doc.RootElement, input);
        Assert.Equal(input.RequestId, p.RequestId);
        Assert.Equal("{\"x\":1}", p.Body);
        Assert.Null(p.StatusCode);
        Assert.Empty(p.Headers);
    }

    [Fact]
    public void Json_is_parsed_once_and_null_when_not_json()
    {
        var p = P("{\"a\":1}");
        Assert.NotNull(p.Json);
        Assert.Equal(p.Json!.Value.GetRawText(), p.Json!.Value.GetRawText());
        Assert.Null(P("nope").Json);
        Assert.Null(P("").Json);
        Assert.Equal(P("x") with { RequestId = null }, P("x") with { RequestId = null });
    }
}
