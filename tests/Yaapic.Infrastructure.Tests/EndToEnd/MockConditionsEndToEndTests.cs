using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Yaapic.Domain.Http;
using Yaapic.Domain.Mocks;
using Yaapic.Infrastructure.Storage;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Responses;
using Yaapic.ViewModels.Shell;

namespace Yaapic.Infrastructure.Tests.EndToEnd;

/// <summary>Conditional mock routes end to end: the real shell, the real file store and real loopback sockets.</summary>
public sealed class MockConditionsEndToEndTests : IDisposable
{
    private readonly ScriptedShellFixture _fx = new();
    private readonly List<ShellViewModel> _shells = [];

    public void Dispose()
    {
        foreach (var shell in _shells)
        {
            shell.RequestCloseAsync().GetAwaiter().GetResult();
        }

        _fx.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static bool PortIsFree(int port)
    {
        try
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            listener.Stop();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private static void AddRoute(
        ShellViewModel shell, string name, string method, string path, int status, string body,
        params (string Source, string Name, string Op, string Value)[] conditions)
    {
        var mocks = shell.Mocks!;
        mocks.AddRouteCommand.Execute(null);
        var route = mocks.SelectedRoute!;
        route.Name = name;
        route.Method = method;
        route.Path = path;
        route.Status = status;
        route.Body = body;
        foreach (var (source, conditionName, op, value) in conditions)
        {
            route.AddConditionCommand.Execute(null);
            var condition = route.Conditions[^1];
            condition.Source = source;
            condition.Name = conditionName;
            condition.Operator = op;
            condition.Value = value;
        }
    }

    private static void Routes(ShellViewModel shell)
    {
        AddRoute(shell, "Me ok", "GET", "/me", 200, "{\"user\":\"ok\"}", ("header", "authorization", "equals", "Bearer test-token"));
        AddRoute(shell, "Me forbidden", "GET", "/me", 403, "{\"error\":\"forbidden\"}");
        AddRoute(shell, "Search page 2", "GET", "/search", 200, "{\"page\":2}", ("query", "page", "equals", "2"));
        AddRoute(shell, "Search first page", "GET", "/search", 200, "{\"page\":1}", ("query", "page", "missing", ""));
        AddRoute(shell, "Order created", "POST", "/orders", 201, "{\"order\":\"created\"}", ("body", "customer.id", "regex", @"^c-\d+$"), ("body", "items[0].sku", "exists", ""));
        AddRoute(shell, "Order invalid", "POST", "/orders", 400, "{\"order\":\"invalid\"}", ("body", "$", "exists", ""));
        AddRoute(shell, "Order not json", "POST", "/orders", 415, "{\"order\":\"not json\"}");
        AddRoute(shell, "User", "GET", "/users/:id", 200, "{\"id\":\"{{params.id}}\"}", ("param", "id", "regex", @"^\d+$"));
        AddRoute(shell, "Bad id", "GET", "/users/:id", 404, "{\"error\":\"bad id\"}");
    }

    private async Task<(ShellViewModel Shell, string Url, int Port)> StartAsync()
    {
        var shell = await _fx.NewShellAsync();
        _shells.Add(shell);
        var mocks = shell.Mocks!;
        await mocks.LoadAsync();
        var port = TestPorts.Next();
        await mocks.NewServerCommand.ExecuteAsync(null);
        mocks.Name = "Conditions " + port;
        mocks.Port = port;
        Routes(shell);
        await mocks.SaveCommand.ExecuteAsync(null);
        Assert.Empty(mocks.ValidationErrors);
        await mocks.StartCommand.ExecuteAsync(null);
        Assert.Null(mocks.Error);
        Assert.True(mocks.SelectedIsRunning);
        return (shell, "http://127.0.0.1:" + port, port);
    }

    private static async Task<RequestEditorViewModel> SendAsync(
        ShellViewModel shell, HttpMethodKind method, string url, string? body = null,
        RawContentType contentType = RawContentType.Json, params KeyValueEntry[] headers)
    {
        var tab = shell.Tabs.Tabs[0];
        tab.Method = method;
        tab.Url = url;
        tab.Headers.Load(headers);
        tab.BodyKind = body is null ? BodyKind.None : BodyKind.Raw;
        if (body is not null)
        {
            tab.BodyContentType = contentType;
            tab.BodyText = body;
        }

        await tab.SendCommand.ExecuteAsync(null);
        Assert.Equal(ResponseState.Completed, tab.Response.State);
        return tab;
    }

    private static Task<RequestEditorViewModel> GetAsync(ShellViewModel shell, string url, params KeyValueEntry[] headers) =>
        SendAsync(shell, HttpMethodKind.Get, url, null, RawContentType.Json, headers);

    private static string Compact(RequestEditorViewModel tab) => string.Concat(tab.Response.BodyText.Where(c => !char.IsWhiteSpace(c)));

    private static void AssertStatus(RequestEditorViewModel tab, int status) =>
        Assert.StartsWith(status.ToString(CultureInfo.InvariantCulture), tab.Response.StatusText, StringComparison.Ordinal);

    [Fact]
    public async Task ConditionsSelectTheRouteForHeadersQueryBodyAndPathParameters()
    {
        var (shell, url, _) = await StartAsync();
        var token = new KeyValueEntry("Authorization", "Bearer test-token");

        var me = await GetAsync(shell, url + "/me", token);
        AssertStatus(me, 200);
        Assert.Equal("{\"user\":\"ok\"}", Compact(me));
        AssertStatus(await GetAsync(shell, url + "/me", new KeyValueEntry("Authorization", "Bearer nope")), 403);
        AssertStatus(await GetAsync(shell, url + "/me"), 403);
        AssertStatus(await GetAsync(shell, url + "/me", token, new KeyValueEntry("x-mock-response-code", "403")), 403);

        Assert.Equal("{\"page\":2}", Compact(await GetAsync(shell, url + "/search?page=2")));
        Assert.Equal("{\"page\":1}", Compact(await GetAsync(shell, url + "/search")));
        Assert.Equal("{\"page\":2}", Compact(await GetAsync(shell, url + "/search?page=1&page=2")));
        var unmet = await GetAsync(shell, url + "/search?page=3");
        AssertStatus(unmet, 404);
        Assert.Contains("unmetConditions", unmet.Response.BodyText, StringComparison.Ordinal);
        Assert.Contains("Search page 2", unmet.Response.BodyText, StringComparison.Ordinal);
        Assert.Contains("Search first page", unmet.Response.BodyText, StringComparison.Ordinal);

        var post = HttpMethodKind.Post;
        AssertStatus(await SendAsync(shell, post, url + "/orders", "{\"customer\":{\"id\":\"c-12\"},\"items\":[{\"sku\":\"a\"}]}"), 201);
        AssertStatus(await SendAsync(shell, post, url + "/orders", "{\"customer\":{\"id\":\"c-12\"}}"), 400);
        AssertStatus(await SendAsync(shell, post, url + "/orders", "hello", RawContentType.Text), 415);

        AssertStatus(await GetAsync(shell, url + "/users/42"), 200);
        var bad = await GetAsync(shell, url + "/users/abc");
        AssertStatus(bad, 404);
        Assert.Equal("{\"error\":\"badid\"}", Compact(bad));
        var named = await GetAsync(shell, url + "/users/42", new KeyValueEntry("x-mock-response-name", "Bad id"));
        Assert.Equal("{\"error\":\"badid\"}", Compact(named));

        var log = shell.Mocks!.Log.ToArray();
        Assert.Contains(log, l => l.Target == "/me" && l.Route == "Me ok");
        Assert.Contains(log, l => l.Target == "/search?page=3" && l.Status == 404 && l.Entry.RouteName is null);
        Assert.Contains(log, l => l.Target == "/users/abc" && l.Route == "Bad id");
    }

    [Fact]
    public async Task ConditionsArePersistedAndEditsApplyWhileTheServerRuns()
    {
        var (shell, url, port) = await StartAsync();
        var mocks = shell.Mocks!;
        var other = new KeyValueEntry("Authorization", "Bearer other");

        var file = Directory.EnumerateFiles(_fx.PathOf("mocks"), "*.mock.yaml").Single();
        var yaml = await File.ReadAllTextAsync(file, Ct);
        Assert.Contains("conditions:", yaml, StringComparison.Ordinal);
        Assert.Contains("Bearer test-token", yaml, StringComparison.Ordinal);
        Assert.Contains("items[0].sku", yaml, StringComparison.Ordinal);

        var loaded = (await new FileMockServerStore(_fx.Root).ListAsync(Ct)).Single();
        var expected = new MockServerDefinition(loaded.Id, mocks.Name, mocks.Port, mocks.Cors, [.. mocks.Routes.Select(r => r.ToRoute())]);
        Assert.True(loaded.IsEquivalentTo(expected));

        mocks.SelectedRoute = mocks.Routes.Single(r => r.Name == "Me ok");
        mocks.SelectedRoute.Conditions[0].Value = "Bearer other";
        await mocks.SaveCommand.ExecuteAsync(null);
        AssertStatus(await GetAsync(shell, url + "/me", new KeyValueEntry("Authorization", "Bearer test-token")), 403);
        AssertStatus(await GetAsync(shell, url + "/me", other), 200);

        var condition = mocks.SelectedRoute.Conditions[0];
        condition.Operator = "regex";
        condition.Value = "(";
        await mocks.SaveCommand.ExecuteAsync(null);
        Assert.NotEmpty(mocks.ValidationErrors);
        AssertStatus(await GetAsync(shell, url + "/me", other), 200);

        await mocks.StopCommand.ExecuteAsync(null);
        Assert.True(PortIsFree(port));
    }
}
