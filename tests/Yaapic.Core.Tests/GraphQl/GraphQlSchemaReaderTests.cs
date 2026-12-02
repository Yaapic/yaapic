using Yaapic.Core.GraphQl;

namespace Yaapic.Core.Tests.GraphQl;

public class GraphQlSchemaReaderTests
{
    const string Fixture = """
        {"data":{"__schema":{
          "queryType":{"name":"Query"},"mutationType":{"name":"Mutation"},"subscriptionType":null,
          "types":[
            {"kind":"OBJECT","name":"Query","description":"Root","fields":[
              {"name":"users","description":"All users","args":[
                {"name":"first","description":null,"type":{"kind":"SCALAR","name":"Int","ofType":null},"defaultValue":"10"}],
               "type":{"kind":"NON_NULL","name":null,"ofType":{"kind":"LIST","name":null,"ofType":{"kind":"NON_NULL","name":null,"ofType":{"kind":"OBJECT","name":"User","ofType":null}}}},
               "isDeprecated":true,"deprecationReason":"Use people"},
              {"name":"node","description":null,"args":[],"type":{"kind":"INTERFACE","name":"Node","ofType":null},"isDeprecated":false,"deprecationReason":null}],
             "inputFields":null,"interfaces":[],"enumValues":null,"possibleTypes":null},
            {"kind":"OBJECT","name":"Mutation","description":null,"fields":[],"inputFields":null,"interfaces":[],"enumValues":null,"possibleTypes":null},
            {"kind":"OBJECT","name":"User","description":null,"fields":[
              {"name":"id","description":null,"args":[],"type":{"kind":"SCALAR","name":"String","ofType":null},"isDeprecated":false,"deprecationReason":null}],
             "inputFields":null,"interfaces":[{"kind":"INTERFACE","name":"Node","ofType":null}],"enumValues":null,"possibleTypes":null},
            {"kind":"INPUT_OBJECT","name":"UserInput","description":null,"fields":null,"inputFields":[
              {"name":"tags","description":"Tags","type":{"kind":"LIST","name":null,"ofType":{"kind":"SCALAR","name":"Int","ofType":null}},"defaultValue":"[1]"}],
             "interfaces":null,"enumValues":null,"possibleTypes":null},
            {"kind":"ENUM","name":"Role","description":null,"fields":null,"inputFields":null,"interfaces":null,
             "enumValues":[{"name":"ADMIN","description":"Admin","isDeprecated":false,"deprecationReason":null},{"name":"OLD","description":null,"isDeprecated":true,"deprecationReason":"x"}],
             "possibleTypes":null},
            {"kind":"INTERFACE","name":"Node","description":null,"fields":[],"inputFields":null,"interfaces":null,"enumValues":null,
             "possibleTypes":[{"kind":"OBJECT","name":"User","ofType":null}]},
            {"kind":"UNION","name":"Result","description":null,"fields":null,"inputFields":null,"interfaces":null,"enumValues":null,
             "possibleTypes":[{"kind":"OBJECT","name":"User","ofType":null},{"kind":"OBJECT","name":"Query","ofType":null}]},
            {"kind":"OBJECT","name":"__Schema","description":null,"fields":[],"inputFields":null,"interfaces":[],"enumValues":null,"possibleTypes":null}
          ]}}}
        """;

    static GraphQlSchema Schema() => GraphQlSchemaReader.Read(Fixture).Schema!;

    [Fact]
    public void Reads_roots_and_sorts_types_without_introspection_types()
    {
        var s = Schema();
        Assert.Equal("Query", s.QueryType);
        Assert.Equal("Mutation", s.MutationType);
        Assert.Null(s.SubscriptionType);
        Assert.Equal(["Mutation", "Node", "Query", "Result", "Role", "User", "UserInput"], s.Types.Select(t => t.Name));
        Assert.Null(s.Find("__Schema"));
        Assert.Null(s.Find("Nope"));
    }

    [Fact]
    public void Reads_fields_args_and_deprecation()
    {
        var q = Schema().Find("Query")!;
        Assert.Equal("Root", q.Description);
        var users = q.Fields[0];
        Assert.Equal("All users", users.Description);
        Assert.True(users.IsDeprecated);
        Assert.Equal("Use people", users.DeprecationReason);
        Assert.Equal("[User!]!", users.Type.Display());
        Assert.Equal("User", users.Type.NamedType());
        var arg = Assert.Single(users.Args);
        Assert.Equal(("first", "Int", "10"), (arg.Name, arg.Type.Display(), arg.DefaultValue));
        Assert.False(q.Fields[1].IsDeprecated);
    }

    [Fact]
    public void Reads_input_enum_interface_and_union()
    {
        var s = Schema();
        var input = Assert.Single(s.Find("UserInput")!.InputFields);
        Assert.Equal(("tags", "Tags", "[Int]", "[1]"), (input.Name, input.Description, input.Type.Display(), input.DefaultValue));
        var e = s.Find("Role")!.EnumValues;
        Assert.Equal(["ADMIN", "OLD"], e.Select(v => v.Name));
        Assert.Equal([false, true], e.Select(v => v.IsDeprecated));
        Assert.Equal(["Node"], s.Find("User")!.Interfaces);
        Assert.Equal(["User"], s.Find("Node")!.PossibleTypes);
        Assert.Equal(["User", "Query"], s.Find("Result")!.PossibleTypes);
        Assert.Equal("UNION", s.Find("Result")!.Kind);
    }

    [Fact]
    public void Display_of_simple_references()
    {
        var str = new GraphQlTypeRef("SCALAR", "String", null);
        Assert.Equal("String", str.Display());
        Assert.Equal("String!", new GraphQlTypeRef("NON_NULL", null, str).Display());
        Assert.Equal("[Int]", new GraphQlTypeRef("LIST", null, new("SCALAR", "Int", null)).Display());
    }

    [Fact]
    public void Errors_without_data_give_the_first_message()
    {
        var r = GraphQlSchemaReader.Read("""{"errors":[{"message":"boom"},{"message":"other"}]}""");
        Assert.Null(r.Schema);
        Assert.Equal("boom", r.Error);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"data":{}}""")]
    [InlineData("""{"errors":[]}""")]
    public void Invalid_answers_give_the_generic_error(string json)
    {
        var r = GraphQlSchemaReader.Read(json);
        Assert.Null(r.Schema);
        Assert.Equal("The answer is not a GraphQL introspection result.", r.Error);
    }

    [Fact]
    public void Query_constant_has_schema_and_seven_of_type_levels()
    {
        Assert.Contains("__schema", GraphQlIntrospection.Query);
        var fragment = GraphQlIntrospection.Query[GraphQlIntrospection.Query.IndexOf("fragment TypeRef", StringComparison.Ordinal)..];
        Assert.Equal(7, fragment.Split("ofType").Length - 1);
    }
}
