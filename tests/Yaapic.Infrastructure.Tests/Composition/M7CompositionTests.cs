using Yaapic.Composition;
using Yaapic.Infrastructure.Secrets;
using Yaapic.Infrastructure.Tests.EndToEnd;
using Yaapic.TestDoubles;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Shell;

namespace Yaapic.Infrastructure.Tests.Composition;

public sealed class M7CompositionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "yaapic-" + Guid.NewGuid().ToString("N"));
    private readonly string _data = Path.Combine(Path.GetTempPath(), "yaapic-data-" + Guid.NewGuid().ToString("N"));
    private readonly FakeProtocolServices _fakes = new();

    public void Dispose()
    {
        TempWorkspace.Delete(_root);
        TempWorkspace.Delete(_data);
    }

    private async Task<ShellViewModel> CreateAsync(bool fakes)
    {
        var shell = AppComposition.CreateShell(
            _root, new FakeDialogService { UnsavedAnswer = UnsavedChoice.Discard }, null, new DefaultVaultLocation(_data), [], userDataDirectory: _data,
            protocolServices: fakes ? _fakes.Build(_root) : null);
        await shell.InitializeAsync();
        return shell;
    }

    [Fact]
    public async Task NewProtocolTabsGetTheirSession()
    {
        var shell = await CreateAsync(fakes: false);

        shell.Tabs.NewTab(NewRequestChoice.WebSocket);
        Assert.IsType<WebSocketSessionViewModel>(shell.Tabs.ActiveTab!.Session);
        shell.Tabs.NewTab(NewRequestChoice.Grpc);
        Assert.IsType<GrpcSessionViewModel>(shell.Tabs.ActiveTab!.Session);

        Assert.True(await shell.RequestCloseAsync());
    }

    [Fact]
    public async Task ClosingTheShellClosesAnOpenSession()
    {
        var shell = await CreateAsync(fakes: true);
        shell.Tabs.NewTab(NewRequestChoice.WebSocket);
        var tab = shell.Tabs.ActiveTab!;
        tab.Url = "wss://example.test/ws";
        var session = Assert.IsType<WebSocketSessionViewModel>(tab.Session);
        await session.PrimaryCommand.ExecuteAsync(null);
        Assert.True(session.IsActive);

        Assert.True(await shell.RequestCloseAsync());

        Assert.True(_fakes.WebSockets.Connection.Disposals > 0);
    }
}
