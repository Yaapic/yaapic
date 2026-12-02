using Yaapic.Domain.Mocks;

namespace Yaapic.Domain.Tests.Mocks;

public class MockConditionTests
{
    public static TheoryData<string, string> Valid => new()
    {
        { "user.id", "user,id" }, { "$.items[0].sku", "items,0,sku" }, { "['a.b']", "a.b" }, { "\"it's\"".Insert(0, "[").Insert(7, "]"), "it's" },
        { "$", "" }, { "", "" }, { "a[0][1]", "a,0,1" }, { "$.a", "a" }, { "a", "a" },
    };

    [Theory]
    [MemberData(nameof(Valid))]
    public void Path_valid(string path, string expected)
    {
        Assert.True(MockBodyPath.TryParse(path, out var s));
        Assert.Equal(expected, string.Join(",", s.Select(x => x.Property ?? x.Index.ToString())));
    }

    [Theory]
    [InlineData("a..b")]
    [InlineData("a.")]
    [InlineData(".a")]
    [InlineData("a[")]
    [InlineData("a[x]")]
    [InlineData("a[-1]")]
    [InlineData("a['b]")]
    [InlineData("[99999999999]")]
    public void Path_invalid(string path) => Assert.False(MockBodyPath.TryParse(path, out _));

    [Fact]
    public void Regex_rules()
    {
        Assert.True(MockConditionRules.TryValidateRegex(@"^Bearer \S+$", out var ok));
        Assert.Null(ok);
        Assert.False(MockConditionRules.TryValidateRegex("(", out var err));
        Assert.False(string.IsNullOrEmpty(err));
    }

    [Fact]
    public void UsesValue() =>
        Assert.Equal([false, false, true, true, true, true, true],
            new[] { "exists", "missing", "equals", "notEquals", "contains", "notContains", "regex" }.Select(MockConditionOperators.UsesValue));

    private static IReadOnlyList<MockValidationIssue> Check(params MockCondition[] c) =>
        MockServerValidator.Validate(MockServerDefinition.Create("s") with { Routes = [MockRoute.Create("r") with { Conditions = c }] });

    [Fact]
    public void Every_source_and_operator_is_valid()
    {
        var all = MockConditionOperators.All.Select(o => new MockCondition("query", "q", o, o == "regex" ? "^a" : "v")).Concat(
        [
            new("header", "Authorization", "equals", "x"), new("body", "", "contains", "x"), new("body", "$.a[0]", "exists", ""),
            new("param", "id", "equals", "1"),
        ]).ToArray();
        Assert.Empty(Check(all));
    }

    [Theory]
    [InlineData("cookie", "a", "equals")]
    [InlineData("query", "a", "like")]
    [InlineData("query", " ", "equals")]
    [InlineData("param", "", "equals")]
    [InlineData("header", "bad name", "equals")]
    [InlineData("body", "a..b", "equals")]
    public void Invalid_condition(string source, string name, string op)
    {
        var issue = Assert.Single(Check(new MockCondition(source, name, op, "v")));
        Assert.Equal(MockIssue.RouteConditionInvalid, issue.Issue);
        Assert.NotNull(issue.RouteId);
    }

    [Fact]
    public void Invalid_regex_and_disabled_conditions()
    {
        var issue = Assert.Single(Check(new MockCondition("query", "a", "regex", "(")));
        Assert.Equal(MockIssue.RouteConditionRegexInvalid, issue.Issue);
        Assert.Empty(Check(new MockCondition("query", "a", "regex", "(", false), new MockCondition("x", "", "y", "", false)));
    }

    [Fact]
    public void IsEquivalentTo_sees_conditions()
    {
        var a = MockRoute.Create("r");
        var b = a with { Conditions = [new("query", "q", "exists", "")] };
        Assert.False(a.IsEquivalentTo(b));
        Assert.True(b.IsEquivalentTo(b with { Conditions = [new("query", "q", "exists", "")] }));
    }
}
