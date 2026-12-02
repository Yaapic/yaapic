using Yaapic.Core.Http;
using Yaapic.Core.Scripting;
using Yaapic.Core.Variables;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Http;

public class GraphQlBodyTests
{
    sealed class Vars(params (string Key, string Value)[] items) : IVariableSource
    {
        public bool TryGet(string name, out string value)
        {
            value = items.FirstOrDefault(i => i.Key == name).Value ?? "";
            return items.Any(i => i.Key == name);
        }
    }

    static HttpRequestDefinition Req(RequestBody body, HttpMethodKind method = HttpMethodKind.Post) =>
        HttpRequestDefinition.Create("r") with { Url = "http://a/g", Method = method, Body = body };

    [Fact]
    public void Query_only() =>
        Assert.Equal("""{"query":"{ a }"}""", GraphQlBody.Build("{ a }", "", "").Json);

    [Theory]
    [InlineData("""{ "id": 1 }""", """{"query":"q","variables":{"id":1}}""")]
    [InlineData("null", """{"query":"q","variables":null}""")]
    [InlineData("  \n ", """{"query":"q"}""")]
    public void Variables(string variables, string expected) =>
        Assert.Equal(expected, GraphQlBody.Build("q", variables, "").Json);

    [Fact]
    public void Operation_name() =>
        Assert.Equal("""{"query":"q","operationName":"Op"}""", GraphQlBody.Build("q", "", "Op").Json);

    [Theory]
    [InlineData("{oops")]
    [InlineData("[1]")]
    [InlineData("5")]
    public void Invalid_variables_give_an_error(string variables)
    {
        var r = GraphQlBody.Build("q", variables, "");
        Assert.Null(r.Json);
        Assert.Contains("GraphQL variables must be a JSON object", r.Error);
    }

    [Fact]
    public void Array_error_names_the_kind() =>
        Assert.Contains("found array", GraphQlBody.Build("q", "[1]", "").Error);

    [Fact]
    public void Resolver_substitutes_and_records_unresolved()
    {
        var r = RequestResolver.Resolve(Req(RequestBody.GraphQl("{ {{f}} }", """{"id":"{{id}}","z":"{{nope}}"}""")), new Vars(("f", "a"), ("id", "7")));
        Assert.Equal("""{"query":"{ a }","variables":{"id":"7","z":"{{nope}}"}}""", r.BodyText);
        Assert.Equal(["nope"], r.Unresolved);
        Assert.Equal("application/json", r.BodyContentType);
        Assert.Null(r.BodyError);
    }

    [Fact]
    public void Content_type_header_overrides()
    {
        var req = Req(RequestBody.GraphQl("q")) with { Headers = [new("Content-Type", "application/graphql-response+json")] };
        var r = RequestResolver.Resolve(req, new Vars());
        Assert.Equal("application/graphql-response+json", r.BodyContentType);
    }

    [Fact]
    public void Get_sends_no_body()
    {
        var r = RequestResolver.Resolve(Req(RequestBody.GraphQl("q"), HttpMethodKind.Get), new Vars());
        Assert.Null(r.BodyText);
        Assert.Null(r.BodyError);
    }

    [Fact]
    public async Task Sender_fails_without_calling_the_transport()
    {
        var called = false;
        var t = new FakeHttpTransport((_, _) =>
        {
            called = true;
            return Task.FromResult(SendResult.Fail(SendFailureKind.Unknown, "x"));
        });
        var report = await new RequestSender(t).SendAsync(Req(RequestBody.GraphQl("q", "[1]")), (Domain.Environments.EnvironmentDefinition?)null, CancellationToken.None);
        Assert.False(called);
        Assert.Equal(SendFailureKind.InvalidBody, report.Result.Failure!.Kind);
        Assert.Contains("found array", report.Result.Failure.Message);
    }

    [Fact]
    public void Script_snapshot_sees_the_json_body()
    {
        var s = ScriptRequest.FromDefinition(Req(RequestBody.GraphQl("q", "{}")), readOnly: false);
        Assert.Equal("raw", s.BodyMode);
        Assert.Equal("""{"query":"q","variables":{}}""", s.BodyText);
        Assert.Equal("json", s.BodyContentType);
    }

    [Fact]
    public void Script_snapshot_falls_back_when_variables_do_not_parse()
    {
        var s = ScriptRequest.FromDefinition(Req(RequestBody.GraphQl("q", "{oops")), readOnly: false);
        Assert.Equal("""{"query":"q"}""", s.BodyText);
    }

    [Fact]
    public void Untouched_body_stays_graphql_and_edited_body_becomes_raw_json()
    {
        var original = Req(RequestBody.GraphQl("q", "{}"));
        var s = ScriptRequest.FromDefinition(original, readOnly: false);
        Assert.Equal(original.Body, s.ApplyTo(original).Body);

        s.BodyText = """{"query":"other"}""";
        var body = s.ApplyTo(original).Body;
        Assert.Equal(BodyKind.Raw, body.Kind);
        Assert.Equal(RawContentType.Json, body.ContentType);
        Assert.Equal("""{"query":"other"}""", body.Text);
    }
}
