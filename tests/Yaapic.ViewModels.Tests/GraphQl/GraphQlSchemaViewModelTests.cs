using Yaapic.Core.Http;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Tests.GraphQl;

public sealed class GraphQlSchemaViewModelTests
{
    const string Fixture = """
        {"data":{"__schema":{
          "queryType":{"name":"Query"},"mutationType":{"name":"Mutation"},"subscriptionType":null,
          "types":[
            {"kind":"OBJECT","name":"Query","description":"Root","fields":[
              {"name":"users","description":"All users","args":[
                {"name":"id","description":null,"type":{"kind":"NON_NULL","name":null,"ofType":{"kind":"SCALAR","name":"ID","ofType":null}},"defaultValue":null},
                {"name":"first","description":null,"type":{"kind":"SCALAR","name":"Int","ofType":null},"defaultValue":"10"}],
               "type":{"kind":"NON_NULL","name":null,"ofType":{"kind":"LIST","name":null,"ofType":{"kind":"NON_NULL","name":null,"ofType":{"kind":"OBJECT","name":"User","ofType":null}}}},
               "isDeprecated":true,"deprecationReason":"Use people"}],
             "inputFields":null,"interfaces":[],"enumValues":null,"possibleTypes":null},
            {"kind":"OBJECT","name":"Mutation","description":null,"fields":[],"inputFields":null,"interfaces":[],"enumValues":null,"possibleTypes":null},
            {"kind":"OBJECT","name":"User","description":null,"fields":[
              {"name":"role","description":null,"args":[],"type":{"kind":"ENUM","name":"Role","ofType":null},"isDeprecated":false,"deprecationReason":null},
              {"name":"name","description":null,"args":[],"type":{"kind":"SCALAR","name":"String","ofType":null},"isDeprecated":false,"deprecationReason":null}],
             "inputFields":null,"interfaces":[],"enumValues":null,"possibleTypes":null},
            {"kind":"ENUM","name":"Role","description":null,"fields":null,"inputFields":null,"interfaces":null,
             "enumValues":[{"name":"ADMIN","description":"Admin","isDeprecated":false,"deprecationReason":null}],"possibleTypes":null},
            {"kind":"INPUT_OBJECT","name":"UserInput","description":null,"fields":null,"inputFields":[
              {"name":"tags","description":"Tags","type":{"kind":"LIST","name":null,"ofType":{"kind":"SCALAR","name":"Int","ofType":null}},"defaultValue":null}],
             "interfaces":null,"enumValues":null,"possibleTypes":null}
          ]}}}
        """;

    private static SendResult Answer(int status, string body) =>
        SendResult.Success(new HttpResponseData(status, "", [], System.Text.Encoding.UTF8.GetBytes(body), TimeSpan.Zero, "https://x/graphql"));

    private static (RequestEditorViewModel Editor, FakeHttpTransport Transport) Create(Func<ResolvedRequest, CancellationToken, Task<SendResult>> reply)
    {
        var transport = new FakeHttpTransport(reply);
        var definition = HttpRequestDefinition.Create("r") with
        {
            Url = "https://x/graphql",
            Headers = [new KeyValueEntry("X-Key", "abc", true)],
            Body = RequestBody.GraphQl("{ a }"),
        };
        return (RequestEditorViewModel.FromDefinition(definition, new RequestSender(transport), new FakeVariableScopeProvider()), transport);
    }

    private static async Task<RequestEditorViewModel> Loaded()
    {
        var (editor, _) = Create((_, _) => Task.FromResult(Answer(200, Fixture)));
        await editor.GraphQlSchema!.FetchCommand.ExecuteAsync(null);
        return editor;
    }

    [Fact]
    public void Schema_exists_only_for_GraphQL_bodies()
    {
        var (editor, _) = Create((_, _) => Task.FromResult(Answer(200, Fixture)));
        var first = editor.GraphQlSchema;

        Assert.NotNull(first);
        Assert.Same(first, editor.GraphQlSchema);
        editor.BodyKind = BodyKind.Raw;
        Assert.Null(editor.GraphQlSchema);
    }

    [Fact]
    public async Task Fetch_posts_the_introspection_with_the_request_headers_and_does_not_raise_Sent()
    {
        var (editor, transport) = Create((_, _) => Task.FromResult(Answer(200, Fixture)));
        var sent = 0;
        editor.Sent += (_, _) => sent++;

        await editor.GraphQlSchema!.FetchCommand.ExecuteAsync(null);

        var request = Assert.Single(transport.Requests);
        Assert.Equal(HttpMethodKind.Post, request.Method);
        Assert.Contains("__schema", request.BodyText);
        Assert.Contains(request.Headers, h => h.Key == "X-Key" && h.Value == "abc");
        Assert.Equal(0, sent);
        Assert.True(editor.GraphQlSchema.HasSchema);
        Assert.Equal("5 types", editor.GraphQlSchema.SummaryText);
        Assert.Null(editor.GraphQlSchema.Error);
    }

    [Fact]
    public async Task Lists_roots_and_sorted_types()
    {
        var schema = (await Loaded()).GraphQlSchema!;

        Assert.Equal(["Query", "Mutation"], schema.Roots.Select(r => r.Name));
        Assert.Equal("OBJECT", schema.Roots[0].KindText);
        Assert.Equal("Root", schema.Roots[0].Description);
        Assert.Equal(["Mutation", "Query", "Role", "User", "UserInput"], schema.Types.Select(t => t.Name));
    }

    [Fact]
    public async Task Search_matches_type_and_field_names_ignoring_case()
    {
        var schema = (await Loaded()).GraphQlSchema!;

        schema.SearchText = "ROLE";
        Assert.Equal(["Role", "User"], schema.Types.Select(t => t.Name));

        schema.SearchText = "zzz";
        Assert.Empty(schema.Types);
    }

    [Fact]
    public async Task Field_rows_show_arguments_type_and_deprecation()
    {
        var schema = (await Loaded()).GraphQlSchema!;
        schema.SelectedType = schema.Types.Single(t => t.Name == "Query");

        var users = Assert.Single(schema.Fields);
        Assert.Equal("(id: ID!, first: Int = 10)", users.ArgsText);
        Assert.Equal("[User!]!", users.TypeText);
        Assert.Equal("All users", users.Description);
        Assert.True(users.IsDeprecated);
        Assert.Equal("Use people", users.DeprecationReason);

        schema.SelectedType = schema.Types.Single(t => t.Name == "User");
        Assert.Equal("", schema.Fields[0].ArgsText);

        schema.SelectedType = schema.Types.Single(t => t.Name == "UserInput");
        Assert.Equal("[Int]", Assert.Single(schema.InputFields).TypeText);

        schema.SelectedType = schema.Types.Single(t => t.Name == "Role");
        Assert.Equal("ADMIN", Assert.Single(schema.EnumValues).Name);
    }

    [Fact]
    public async Task Opening_a_field_type_selects_it_and_Back_returns()
    {
        var schema = (await Loaded()).GraphQlSchema!;
        schema.SelectedType = schema.Types.Single(t => t.Name == "Query");
        Assert.False(schema.BackCommand.CanExecute(null));

        schema.OpenFieldTypeCommand.Execute(schema.Fields[0]);
        Assert.Equal("User", schema.SelectedType!.Name);
        schema.OpenFieldTypeCommand.Execute(schema.Fields.Single(f => f.Name == "role"));
        Assert.Equal("Role", schema.SelectedType!.Name);

        schema.BackCommand.Execute(null);
        Assert.Equal("User", schema.SelectedType!.Name);
        schema.BackCommand.Execute(null);
        Assert.Equal("Query", schema.SelectedType!.Name);
        Assert.False(schema.BackCommand.CanExecute(null));
    }

    [Fact]
    public async Task Http_error_invalid_answer_and_transport_failure_set_Error()
    {
        var status = 200;
        var body = "";
        SendResult? failure = null;
        var (editor, _) = Create((_, _) => Task.FromResult(failure ?? Answer(status, body)));
        var schema = editor.GraphQlSchema!;

        status = 500;
        await schema.FetchCommand.ExecuteAsync(null);
        Assert.Equal("Could not load the schema: the server answered 500.", schema.Error);

        status = 200;
        body = "not json";
        await schema.FetchCommand.ExecuteAsync(null);
        Assert.StartsWith("Could not load the schema: ", schema.Error);
        Assert.False(schema.HasSchema);

        failure = SendResult.Fail(SendFailureKind.ConnectionFailed, "no route");
        await schema.FetchCommand.ExecuteAsync(null);
        Assert.Equal("no route", schema.Error);
        Assert.False(schema.IsLoading);
    }

    [Fact]
    public async Task Cancel_stops_the_fetch_without_an_error()
    {
        var started = new TaskCompletionSource();
        var (editor, _) = Create(async (_, ct) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.Infinite, ct);
            return Answer(200, Fixture);
        });
        var schema = editor.GraphQlSchema!;

        var run = schema.FetchCommand.ExecuteAsync(null);
        await started.Task;
        schema.FetchCancelCommand.Execute(null);
        await run;

        Assert.Null(schema.Error);
        Assert.False(schema.HasSchema);
        Assert.False(schema.IsLoading);
    }
}
