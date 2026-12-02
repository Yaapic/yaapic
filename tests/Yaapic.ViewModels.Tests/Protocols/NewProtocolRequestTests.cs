using Yaapic.Core.Http;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Collections;
using Yaapic.ViewModels.Palette;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Tabs;

namespace Yaapic.ViewModels.Tests.Protocols;

public sealed class NewProtocolRequestTests
{
    private readonly InMemoryRequestStore _requests = new();
    private readonly InMemoryCollectionStore _store;
    private readonly FakeDialogService _dialogs = new();
    private readonly TabsViewModel _tabs;
    private readonly CollectionTreeViewModel _tree;

    public NewProtocolRequestTests()
    {
        _store = new InMemoryCollectionStore(_requests);
        var sender = new RequestSender(new FakeHttpTransport((_, _) => throw new NotSupportedException()));
        _tabs = new TabsViewModel(
            _requests,
            _dialogs,
            (definition, isNew) => RequestEditorViewModel.FromDefinition(definition, sender, new FakeVariableScopeProvider(), isNew));
        _tree = new CollectionTreeViewModel(_store, _requests, _tabs, _dialogs);
    }

    [Theory]
    [InlineData(NewRequestChoice.Http, RequestProtocol.Http)]
    [InlineData(NewRequestChoice.GraphQl, RequestProtocol.Http)]
    [InlineData(NewRequestChoice.Soap, RequestProtocol.Http)]
    [InlineData(NewRequestChoice.WebSocket, RequestProtocol.WebSocket)]
    [InlineData(NewRequestChoice.SocketIo, RequestProtocol.SocketIo)]
    [InlineData(NewRequestChoice.Sse, RequestProtocol.Sse)]
    [InlineData(NewRequestChoice.Mqtt, RequestProtocol.Mqtt)]
    [InlineData(NewRequestChoice.Grpc, RequestProtocol.Grpc)]
    public void FactoryCreatesTheProtocol(NewRequestChoice choice, RequestProtocol protocol)
    {
        var request = NewRequestFactory.Create(choice, "R");

        Assert.Equal(protocol, request.Protocol);
        Assert.Equal("R", request.Name);
        Assert.Equal(protocol == RequestProtocol.WebSocket, request.WebSocket is not null);
        Assert.Equal(protocol == RequestProtocol.SocketIo, request.SocketIo is not null);
        Assert.Equal(protocol == RequestProtocol.Mqtt, request.Mqtt is not null);
        Assert.Equal(protocol == RequestProtocol.Grpc, request.Grpc is not null);
        Assert.False(string.IsNullOrEmpty(NewRequestFactory.Title(choice)));
    }

    [Fact]
    public void FactoryBuildsGraphQlSoapAndHttpBodies()
    {
        var http = NewRequestFactory.Create(NewRequestChoice.Http, "R");
        Assert.Equal(HttpMethodKind.Get, http.Method);
        Assert.Equal(RequestBody.None, http.Body);

        var graphQl = NewRequestFactory.Create(NewRequestChoice.GraphQl, "R");
        Assert.Equal(HttpMethodKind.Post, graphQl.Method);
        Assert.Equal(RequestBody.GraphQl(""), graphQl.Body);

        var soap = NewRequestFactory.Create(NewRequestChoice.Soap, "R");
        Assert.Equal(HttpMethodKind.Post, soap.Method);
        Assert.Contains(soap.Headers, h => h.Key == "SOAPAction");
        Assert.Contains(soap.Headers, h => h.Key == "Content-Type");
    }

    [Fact]
    public async Task TreeCommandSavesInTheFolderAndOpensTheRequest()
    {
        var folder = FolderDefinition.Create("Shop");
        await _store.SaveFolderAsync(folder, null, CancellationToken.None);
        await _tree.RefreshAsync();
        _dialogs.PromptAnswers.Enqueue("Live");

        await _tree.NewRequestOfKindCommand.ExecuteAsync(new NewRequestArgs(_tree.Roots[0], NewRequestChoice.WebSocket));

        var saved = Assert.Single(await _requests.ListAsync(CancellationToken.None));
        Assert.Equal(RequestProtocol.WebSocket, saved.Protocol);
        Assert.Equal("Live", saved.Name);
        Assert.Equal(saved.Id, _tabs.ActiveTab!.Id);
        var child = Assert.Single(_tree.Roots[0].Children);
        Assert.Equal("WS", child.MethodText);
        Assert.Equal(RequestProtocol.WebSocket, child.Protocol);
    }

    [Fact]
    public async Task TreeCommandCreatesNothingWhenCanceled()
    {
        await _tree.NewRequestOfKindCommand.ExecuteAsync(new NewRequestArgs(null, NewRequestChoice.Grpc));

        Assert.Empty(await _requests.ListAsync(CancellationToken.None));
        Assert.Empty(_tabs.Tabs);
    }

    [Fact]
    public void NewTabOfAChoiceOpensAnUnsavedTabWithTheDefaultName()
    {
        _tabs.NewTab(NewRequestChoice.Mqtt);

        Assert.Equal(RequestProtocol.Mqtt, _tabs.ActiveTab!.Protocol);
        Assert.Equal("MQTT", _tabs.ActiveTab.MethodText);
        Assert.True(_tabs.ActiveTab.IsNew);
        Assert.Equal("New Request", _tabs.ActiveTab.DisplayName);

        _tabs.NewTab();
        Assert.Equal(RequestProtocol.Http, _tabs.ActiveTab.Protocol);
        Assert.Equal("GET", _tabs.ActiveTab.MethodText);
    }

    [Theory]
    [InlineData(RequestProtocol.WebSocket, "WS")]
    [InlineData(RequestProtocol.Sse, "SSE")]
    [InlineData(RequestProtocol.SocketIo, "SIO")]
    [InlineData(RequestProtocol.Mqtt, "MQTT")]
    [InlineData(RequestProtocol.Grpc, "gRPC")]
    public async Task BadgesAppearInTheTreeAndThePalette(RequestProtocol protocol, string badge)
    {
        var request = HttpRequestDefinition.Create("R", protocol) with { Url = "x://h" };
        var http = HttpRequestDefinition.Create("H") with { Url = "https://h" };
        await _requests.SaveAsync(request, CancellationToken.None);
        await _requests.SaveAsync(http, CancellationToken.None);
        await _tree.RefreshAsync();

        Assert.Equal(badge, _tree.Roots.Single(r => r.Id == request.Id).MethodText);
        Assert.Equal("GET", _tree.Roots.Single(r => r.Id == http.Id).MethodText);
        var items = new RequestsPaletteSource(_tree).GetItems();
        Assert.Equal($"{badge}  x://h", items.Single(i => i.Id == $"request:{request.Id}").Subtitle);
        Assert.Equal("GET  https://h", items.Single(i => i.Id == $"request:{http.Id}").Subtitle);
    }

    [Fact]
    public async Task GraphQlAndSoapKeepTheirMethodBadge()
    {
        var graphQl = NewRequestFactory.Create(NewRequestChoice.GraphQl, "G");
        var soap = NewRequestFactory.Create(NewRequestChoice.Soap, "S");
        await _requests.SaveAsync(graphQl, CancellationToken.None);
        await _requests.SaveAsync(soap, CancellationToken.None);
        await _tree.RefreshAsync();

        Assert.All(_tree.Roots, r => Assert.Equal("POST", r.MethodText));
    }
}
