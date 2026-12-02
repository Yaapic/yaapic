using System.Diagnostics;
using System.Text;
using Yaapic.Core.Mocks;
using Yaapic.Domain.Http;
using Yaapic.Domain.Mocks;

namespace Yaapic.Core.Tests.Mocks;

public class MockConditionEvaluatorTests
{
    private static readonly IReadOnlyDictionary<string, string> NoParams = new Dictionary<string, string>();

    private static MockHttpRequest Req(string target = "/", string? body = null, params KeyValueEntry[] headers) =>
        MockHttpRequest.Parse("POST", target, headers, body is null ? [] : Encoding.UTF8.GetBytes(body), "HTTP/1.1");

    private static MockCondition C(string source, string name, string op, string value = "") => new(source, name, op, value);

    private static bool Met(MockCondition c, MockHttpRequest r, IReadOnlyDictionary<string, string>? p = null)
    {
        using var body = new MockRequestBody(r.Body);
        return MockConditionEvaluator.IsMet(c, r, p ?? NoParams, body);
    }

    private static IReadOnlyList<string> Vals(MockCondition c, MockHttpRequest r, IReadOnlyDictionary<string, string>? p = null)
    {
        using var body = new MockRequestBody(r.Body);
        return MockConditionEvaluator.Values(c, r, p ?? NoParams, body);
    }

    [Theory]
    [InlineData(MockConditionOperators.Equal, "b", true)]
    [InlineData(MockConditionOperators.Equal, "B", false)]
    [InlineData(MockConditionOperators.NotEqual, "b", false)]
    [InlineData(MockConditionOperators.NotEqual, "c", true)]
    [InlineData(MockConditionOperators.Contains, "ab", true)]
    [InlineData(MockConditionOperators.Contains, "AB", false)]
    [InlineData(MockConditionOperators.NotContains, "ab", false)]
    [InlineData(MockConditionOperators.NotContains, "zz", true)]
    [InlineData(MockConditionOperators.Matches, "^a?b$", true)]
    [InlineData(MockConditionOperators.Matches, "(?i)^B$", true)]
    [InlineData(MockConditionOperators.Matches, "^c", false)]
    [InlineData(MockConditionOperators.Exists, "", true)]
    [InlineData(MockConditionOperators.Missing, "", false)]
    public void Operators_on_every_source(string op, string value, bool expected)
    {
        // Each source yields a single value; "b" for equals, "ab" for contains, and "b" for regex.
        var text = op is MockConditionOperators.Contains or MockConditionOperators.NotContains ? "xaby" : "b";
        var r = Req("/p?q=" + text, text, new KeyValueEntry("H", text));
        var p = new Dictionary<string, string> { ["id"] = text };
        Assert.Equal(expected, Met(C("query", "q", op, value), r));
        Assert.Equal(expected, Met(C("header", "h", op, value), r));
        Assert.Equal(expected, Met(C("param", "id", op, value), r, p));
        Assert.Equal(expected, Met(C("body", "", op, value), r));
        Assert.Equal(expected, Met(C("body", "a", op, value), Req("/", "{\"a\":\"" + text + "\"}")));
    }

    [Fact]
    public void Absent_values()
    {
        var r = Req();
        foreach (var source in new[] { "query", "header", "param", "body" })
        {
            Assert.True(Met(C(source, source == "body" ? "" : "n", "missing"), r));
            Assert.True(Met(C(source, source == "body" ? "" : "n", "notEquals", "x"), r));
            Assert.True(Met(C(source, source == "body" ? "" : "n", "notContains", "x"), r));
            Assert.False(Met(C(source, source == "body" ? "" : "n", "equals", "x"), r));
            Assert.False(Met(C(source, source == "body" ? "" : "n", "exists"), r));
        }
    }

    [Fact]
    public void Header_name_ignores_case_but_value_does_not()
    {
        var r = Req("/", null, new KeyValueEntry("Authorization", "Bearer X"));
        Assert.True(Met(C("header", "authorization", "equals", "Bearer X"), r));
        Assert.False(Met(C("header", "authorization", "equals", "bearer x"), r));
    }

    [Fact]
    public void Repeated_keys_and_headers_give_several_values()
    {
        var r = Req("/?a=1&a=2&flag", null, new KeyValueEntry("X", "1"), new KeyValueEntry("x", "2"));
        Assert.Equal(["1", "2"], Vals(C("query", "a", "exists"), r));
        Assert.Equal(["1", "2"], Vals(C("header", "X", "exists"), r));
        Assert.True(Met(C("query", "a", "equals", "2"), r));
        Assert.False(Met(C("query", "a", "notEquals", "2"), r));
        Assert.Equal([""], Vals(C("query", "flag", "exists"), r));
        Assert.Empty(Vals(C("query", "A", "exists"), r));
    }

    [Fact]
    public void Query_values_are_decoded()
    {
        Assert.Equal(["a b"], Vals(C("query", "q", "exists"), Req("/?q=a+b")));
        Assert.Equal(["a b"], Vals(C("query", "q", "exists"), Req("/?q=a%20b")));
    }

    [Fact]
    public void Params_come_from_named_and_star_segments()
    {
        var routes = new[] { MockRoute.Create("/a/:id/*") with { Path = "/a/:id/*" } };
        var m = MockRouteMatcher.MatchPath(routes, "GET", "/a/7/x/y").Single();
        Assert.Equal(["7"], Vals(C("param", "id", "exists"), Req(), m.Params));
        Assert.Equal(["x/y"], Vals(C("param", "*", "exists"), Req(), m.Params));
    }

    [Fact]
    public void Body_text_works_on_non_json()
    {
        Assert.True(Met(C("body", "", "contains", "hello"), Req("/", "say hello now")));
    }

    [Theory]
    [InlineData("{\"s\":\"x\\ny\"}", "s", "x\ny")]
    [InlineData("{\"n\":1.50}", "n", "1.50")]
    [InlineData("{\"b\":true}", "b", "true")]
    [InlineData("{\"z\":null}", "z", "null")]
    [InlineData("{\"o\":{\"a\":[1, 2]}}", "o", "{\"a\":[1,2]}")]
    [InlineData("{\"i\":[10,20]}", "i[1]", "20")]
    [InlineData("[5]", "$[0]", "5")]
    [InlineData("{\"a\":1}", "$", "{\"a\":1}")]
    public void Json_paths_resolve_to_text(string json, string path, string expected) =>
        Assert.Equal([expected], Vals(C("body", path, "exists"), Req("/", json)));

    [Theory]
    [InlineData("{\"a\":1}", "b")]
    [InlineData("{\"i\":[1]}", "i[1]")]
    [InlineData("{\"a\":1}", "a.b")]
    [InlineData("not json", "a")]
    [InlineData("", "a")]
    [InlineData("{\"a\":1}", "a..b")]
    public void Unresolved_paths_give_no_value(string json, string path)
    {
        var r = Req("/", json);
        Assert.Empty(Vals(C("body", path, "exists"), r));
        Assert.True(Met(C("body", path, "missing"), r));
        Assert.True(Met(C("body", path, "notEquals", "x"), r));
        Assert.False(Met(C("body", path, "equals", "x"), r));
    }

    [Fact]
    public void Catastrophic_regex_returns_false_quickly()
    {
        var r = Req("/?q=" + new string('a', 30) + "!");
        var sw = Stopwatch.StartNew();
        Assert.False(Met(C("query", "q", "regex", "^(a+)+$"), r));
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Invalid_regex_unknown_source_and_operator_are_not_met()
    {
        var r = Req("/?q=a");
        Assert.False(Met(C("query", "q", "regex", "("), r));
        Assert.False(Met(C("cookie", "q", "exists"), r));
        Assert.False(Met(C("query", "q", "greaterThan", "1"), r));
    }

    [Fact]
    public void AllMet_ignores_disabled_conditions_and_is_true_when_empty()
    {
        var r = Req();
        using var body = new MockRequestBody(r.Body);
        Assert.True(MockConditionEvaluator.AllMet([], r, NoParams, body));
        Assert.True(MockConditionEvaluator.AllMet([C("query", "x", "exists") with { Enabled = false }], r, NoParams, body));
        Assert.False(MockConditionEvaluator.AllMet(
            [C("query", "x", "missing"), C("query", "x", "exists")], r, NoParams, body));
    }
}
