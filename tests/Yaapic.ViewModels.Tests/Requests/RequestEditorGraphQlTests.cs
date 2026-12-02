using Yaapic.Core.Http;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Tests.Requests;

public sealed class RequestEditorGraphQlTests
{
    private int _calls;

    private RequestEditorViewModel Editor(HttpRequestDefinition? definition = null) =>
        RequestEditorViewModel.FromDefinition(
            definition ?? HttpRequestDefinition.Create("r"),
            new RequestSender(new FakeHttpTransport((_, _) =>
            {
                _calls++;
                return Task.FromResult(SendResult.Fail(SendFailureKind.ConnectionFailed, "x"));
            })),
            new FakeVariableScopeProvider());

    [Fact]
    public void Offers_the_GraphQL_kind()
    {
        Assert.Contains(BodyKind.GraphQl, RequestEditorViewModel.BodyKinds);
    }

    [Fact]
    public void Load_edit_save_round_trip()
    {
        var definition = HttpRequestDefinition.Create("r") with { Body = RequestBody.GraphQl("{ a }", "{\"x\":1}", "Op") };
        var editor = Editor(definition);

        Assert.True(editor.IsGraphQlBody);
        Assert.Equal("{ a }", editor.GraphQlQuery);
        Assert.Equal("{\"x\":1}", editor.GraphQlVariables);
        Assert.Equal("Op", editor.GraphQlOperationName);
        Assert.False(editor.IsDirty);

        editor.GraphQlQuery = "{ b }";
        Assert.True(editor.IsDirty);
        Assert.Equal(RequestBody.GraphQl("{ b }", "{\"x\":1}", "Op"), editor.ToDefinition().Body);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("{\"a\":1}", false)]
    [InlineData("null", false)]
    [InlineData("[1]", true)]
    [InlineData("{oops", true)]
    public void Variables_validation(string variables, bool invalid)
    {
        var editor = Editor();
        editor.GraphQlVariables = variables;

        Assert.Equal(invalid, editor.GraphQlVariablesError is not null);
    }

    [Fact]
    public void Prettify_indents_valid_json_and_ignores_invalid()
    {
        var editor = Editor();
        editor.GraphQlVariables = "{\"a\":1}";
        editor.PrettifyGraphQlVariablesCommand.Execute(null);
        Assert.Contains("\n", editor.GraphQlVariables);

        editor.GraphQlVariables = "{oops";
        editor.PrettifyGraphQlVariablesCommand.Execute(null);
        Assert.Equal("{oops", editor.GraphQlVariables);
    }

    [Fact]
    public void Kind_switch_keeps_the_texts()
    {
        var editor = Editor();
        editor.BodyKind = BodyKind.GraphQl;
        editor.GraphQlQuery = "{ a }";
        editor.GraphQlVariables = "{}";
        editor.GraphQlOperationName = "Op";
        editor.BodyKind = BodyKind.Raw;
        editor.BodyKind = BodyKind.GraphQl;

        Assert.Equal(RequestBody.GraphQl("{ a }", "{}", "Op"), editor.ToDefinition().Body);
    }

    [Fact]
    public async Task Sending_with_invalid_variables_does_not_reach_the_transport()
    {
        var editor = Editor();
        editor.Method = HttpMethodKind.Post;
        editor.Url = "https://x.test/graphql";
        editor.BodyKind = BodyKind.GraphQl;
        editor.GraphQlQuery = "{ a }";
        editor.GraphQlVariables = "[1]";

        await editor.SendCommand.ExecuteAsync(null);

        Assert.Equal(0, _calls);
        Assert.NotNull(editor.Response.ErrorMessage);
    }
}
