using System.Text;
using Yaapic.Core.Mocks;
using Yaapic.Domain.Http;
using Yaapic.Domain.Mocks;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Mocks;

public class MockSelectionTests
{
    private static readonly MockCondition Never = new(MockConditionSources.Header, "x-never", MockConditionOperators.Exists, "");

    private static MockRoute R(string name, int status = 200, string method = "GET", bool enabled = true, bool never = false, string path = "/p") =>
        MockRoute.Create(name) with
        {
            Path = path,
            Method = method,
            Status = status,
            Enabled = enabled,
            Conditions = never ? [Never] : [],
        };

    private static MockHttpRequest Req(string method = "GET", string target = "/p", params KeyValueEntry[] headers) =>
        MockHttpRequest.Parse(method, target, headers, [], "HTTP/1.1");

    private static string? Name(IReadOnlyList<MockRoute> routes, MockHttpRequest r) =>
        MockRouteMatcher.Select(routes, r).Match?.Route.Name;

    [Fact]
    public void Name_header_picks_a_later_route_ignoring_case_spaces_and_conditions()
    {
        MockRoute[] routes = [R("first"), R("Second Route", never: true)];
        Assert.Equal("Second Route", Name(routes, Req(headers: new KeyValueEntry("X-Mock-Response-Name", "  second route "))));
    }

    [Fact]
    public void Unknown_name_falls_back_to_normal_selection()
    {
        MockRoute[] routes = [R("a", never: true), R("b")];
        Assert.Equal("b", Name(routes, Req(headers: new KeyValueEntry("x-mock-response-name", "zzz"))));
    }

    [Fact]
    public void Code_header_picks_the_first_candidate_with_that_status()
    {
        MockRoute[] routes = [R("a"), R("b", 403), R("c", 403)];
        Assert.Equal("b", Name(routes, Req(headers: new KeyValueEntry("x-mock-response-code", " 403 "))));
    }

    [Fact]
    public void Non_numeric_code_is_ignored()
    {
        MockRoute[] routes = [R("a"), R("b", 403)];
        Assert.Equal("a", Name(routes, Req(headers: new KeyValueEntry("x-mock-response-code", "abc"))));
    }

    [Fact]
    public void Name_wins_over_code()
    {
        MockRoute[] routes = [R("a", 403), R("b", 200)];
        Assert.Equal("b", Name(routes, Req(headers: [new("x-mock-response-code", "403"), new("x-mock-response-name", "b")])));
    }

    [Fact]
    public void Selection_headers_never_pick_other_methods_paths_or_disabled_routes()
    {
        MockRoute[] routes = [R("post", method: "POST"), R("other", path: "/q"), R("off", enabled: false)];
        var s = MockRouteMatcher.Select(routes, Req(headers: new KeyValueEntry("x-mock-response-name", "post")));
        Assert.Null(s.Match);
        Assert.Empty(s.UnmetRouteNames);
        Assert.Null(Name(routes, Req(headers: new KeyValueEntry("x-mock-response-name", "off"))));
    }

    [Fact]
    public void Unmet_names_list_the_failing_candidates_in_order()
    {
        MockRoute[] routes = [R("one", never: true), R("other", path: "/q"), R("t\"wo", never: true)];
        var s = MockRouteMatcher.Select(routes, Req());
        Assert.Null(s.Match);
        Assert.Equal(["one", "t\"wo"], s.UnmetRouteNames);
    }

    [Fact]
    public void Responder_404_body_without_candidates_is_unchanged()
    {
        var server = MockServerDefinition.Create("s") with { Routes = [R("a", path: "/q")] };
        var res = MockResponder.Respond(server, Req());
        Assert.Equal("{\"error\":\"No mock route matches GET /p\"}", Encoding.UTF8.GetString(res.Response.Body));
    }

    [Fact]
    public void Responder_404_body_lists_unmet_routes_escaped()
    {
        var server = MockServerDefinition.Create("s") with { Routes = [R("one", never: true), R("t\"wo", never: true)] };
        var res = MockResponder.Respond(server, Req());
        Assert.Equal(404, res.Response.Status);
        Assert.Null(res.RouteName);
        Assert.Equal(
            "{\"error\":\"No mock route matches GET /p\",\"unmetConditions\":[\"one\",\"t\\\"wo\"]}",
            Encoding.UTF8.GetString(res.Response.Body));
    }

    [Fact]
    public void Preflight_is_still_answered_when_the_only_options_route_has_unmet_conditions()
    {
        var server = MockServerDefinition.Create("s") with { Cors = true, Routes = [R("o", method: "OPTIONS", never: true)] };
        var res = MockResponder.Respond(server, Req("OPTIONS", "/p", new KeyValueEntry("Access-Control-Request-Method", "GET")));
        Assert.Equal(204, res.Response.Status);
    }

    [Fact]
    public async Task Service_logs_the_selected_route_name_and_null_for_unmet_conditions()
    {
        var host = new FakeMockHttpHost();
        var service = new MockServerService(new InMemoryMockServerStore(), host, new ManualTimeProvider(DateTimeOffset.UnixEpoch));
        var s = MockServerDefinition.Create("s", 4100) with { Routes = [R("ok", 201, path: "/ok"), R("gated", never: true)] };
        await service.SaveAsync(s, CancellationToken.None);
        await service.StartAsync(s.Id, CancellationToken.None);

        await host.SendAsync(4100, Req(target: "/ok"));
        await host.SendAsync(4100, Req());

        Assert.Equal(["ok", null], service.GetLog(s.Id).Reverse().Select(e => e.RouteName));
    }
}
