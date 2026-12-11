using Yaapic.Core.Http;
using Yaapic.Core.Import;
using Yaapic.Core.LoadTesting;
using Yaapic.Core.Mocks;
using Yaapic.Core.Monitors;
using Yaapic.Core.Plugins;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.Storage;
using Yaapic.Core.Updates;
using Yaapic.Core.Runner;
using Yaapic.Core.Scripting;
using Yaapic.Core.Variables;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Flows;
using Yaapic.Domain.Http;
using Yaapic.Domain.Mocks;
using Yaapic.Domain.Scripting;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Collections;
using Yaapic.ViewModels.Console;
using Yaapic.ViewModels.Environments;
using Yaapic.ViewModels.Flows;
using Yaapic.ViewModels.History;
using Yaapic.ViewModels.LoadTesting;
using Yaapic.ViewModels.Mocks;
using Yaapic.ViewModels.Monitors;
using Yaapic.ViewModels.Palette;
using Yaapic.ViewModels.Plugins;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Runner;
using Yaapic.ViewModels.Shell;
using Yaapic.ViewModels.Tabs;

namespace Yaapic.ViewModels.Tests;

public sealed class AutomationShellTests : IAsyncDisposable
{
    private sealed class NoReader : IImportInputReader
    {
        public Task<ImportInput> ReadFileAsync(string path, CancellationToken ct) => throw new NotSupportedException();

        public Task<ImportInput> ReadFolderAsync(string path, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class FakeScopes : IRunScopeSource
    {
        public VariableScopes GetScopes(Guid requestId) => new(null, [], []);

        public IReadOnlyList<VariableScopeKind> GetWritableScopes(Guid requestId) => [];

        public Task<IReadOnlyList<string>> PersistAsync(Guid requestId, IReadOnlyList<VariableChange> changes, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([]);
    }

    private sealed class Recorder(List<string> log, string name) : IDisposable, IAsyncDisposable
    {
        public void Dispose() => log.Add(name + ":sync");

        public ValueTask DisposeAsync()
        {
            log.Add(name + ":async");
            return ValueTask.CompletedTask;
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _hold;
    private readonly InMemoryRequestStore _requests = new();
    private readonly InMemoryCollectionStore _collections;
    private readonly InMemoryMockServerStore _mockStore = new();
    private readonly InMemoryEnvironmentStore _environments = new();
    private readonly InMemoryMonitorStore _monitorStore = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly ShellParts _parts = new();
    private readonly MonitorScheduler _scheduler;
    private readonly RunnerViewModel _runner;
    private readonly LoadTestViewModel _load;
    private readonly MockServersViewModel _mocks;
    private readonly MonitorsViewModel _monitors;
    private readonly ShellViewModel _shell;
    private readonly InMemoryFlowStore _flowStore = new();
    private readonly FlowsViewModel _flows;

    public AutomationShellTests()
    {
        _collections = new InMemoryCollectionStore(_requests);
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var transport = new FakeHttpTransport(async (_, ct) =>
        {
            if (_hold)
            {
                await _gate.Task.WaitAsync(ct);
            }

            return SendResult.Success(new HttpResponseData(200, "OK", [], [], TimeSpan.Zero, "http://a/"));
        });
        ScriptEngineRegistry registry = new();
        registry.Add(new FakeScriptEngine(i => ScriptRunResult.Skipped(i.Phase, i.Origin, i.Block.Language)));
        var provider = new FakeVariableScopeProvider();
        var scopes = new VariableScopeRunSource(provider);
        var executor = new RunStepExecutor(new ScriptedRequestSender(new RequestSender(transport), registry, time), new FakeScriptChainProvider(), scopes);
        _runner = new RunnerViewModel(new RunnerSetupViewModel(new NoReader(), _dialogs), new CollectionRunner(executor, time), new ConsoleViewModel(), _dialogs);
        _load = new LoadTestViewModel(new RunnerSetupViewModel(new NoReader(), _dialogs), new LoadTestRunner(executor, scopes, time), provider, _dialogs);
        _mocks = new MockServersViewModel(new MockServerService(_mockStore, new FakeMockHttpHost(), time), _dialogs);
        var fake = new FakeScopes();
        _scheduler = new MonitorScheduler(_monitorStore, new InMemoryMonitorRunStore(), _collections, _environments, fake,
            new RunStepExecutor(new ScriptedRequestSender(new RequestSender(transport), registry, time), new FakeScriptChainProvider(), fake), time);
        _monitors = new MonitorsViewModel(_scheduler, _monitorStore, new InMemoryMonitorRunStore(), _collections, _environments, new ConsoleViewModel(), _dialogs, time);
        var sender = new RequestSender(transport);
        var tabs = new TabsViewModel(
            _requests,
            _dialogs,
            (definition, isNew) => RequestEditorViewModel.FromDefinition(definition, sender, new FakeVariableScopeProvider(), isNew));
        _shell = new ShellViewModel(
            tabs,
            new RequestListViewModel(_requests, tabs, _dialogs),
            new CollectionTreeViewModel(_collections, _requests, tabs, _dialogs),
            new HistoryViewModel(new InMemoryHistoryStore(), TimeProvider.System, tabs, _dialogs),
            new EnvironmentsViewModel(_environments, _dialogs),
            new GlobalsViewModel(new InMemoryGlobalsStore()),
            new InMemorySessionStore(),
            _dialogs,
            _parts.Console, _parts.VaultViewModel, _parts.Engines, _parts.Updates);
        _flows = Flows.FlowsRig.Create(_flowStore, _dialogs, new ConsoleViewModel());
    }

    public ValueTask DisposeAsync() => _scheduler.DisposeAsync();

    private void Attach() => _shell.AttachAutomation(_runner, _load, _mocks, _monitors);

    private string[] Slugs() => [.. new CommandsPaletteSource(_shell).GetItems().Select(i => i.Id)];

    private async Task<(FolderDefinition Top, CollectionNodeViewModel Root, HttpRequestDefinition Request)> TreeAsync()
    {
        var top = FolderDefinition.Create("Top");
        await _collections.SaveFolderAsync(top, null, Ct);
        await _collections.SaveFolderAsync(FolderDefinition.Create("Nested"), top.Id, Ct);
        var request = HttpRequestDefinition.Create("R") with { Url = "http://h/r" };
        await _requests.SaveAsync(request, Ct);
        await _collections.MoveAsync(request.Id, top.Id, Ct);
        await _shell.Collections.RefreshAsync();
        var root = _shell.Collections.Roots.Single();
        root.IsExpanded = true;
        return (top, root, request);
    }

    [Fact]
    public void Attaching_twice_throws()
    {
        Attach();

        Assert.Throws<InvalidOperationException>(Attach);
        Assert.Same(_runner, _shell.Runner);
        Assert.Same(_load, _shell.LoadTest);
        Assert.Same(_mocks, _shell.Mocks);
        Assert.Same(_monitors, _shell.Monitors);
    }

    [Fact]
    public async Task Without_the_tools_commands_are_disabled_section_unchanged_and_palette_entries_absent()
    {
        var (_, root, _) = await TreeAsync();

        _shell.RequestRunner();
        _shell.RequestLoadTest();
        _shell.RequestMockServers();
        _shell.RequestMonitors();

        Assert.False(_shell.CanAutomate);
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.False(_shell.RunFolderCommand.CanExecute(root));
        Assert.False(_shell.LoadTestFolderCommand.CanExecute(root));
        Assert.False(_shell.MockFromFolderCommand.CanExecute(root));
        Assert.False(_shell.MonitorFolderCommand.CanExecute(root));
        Assert.DoesNotContain("command:run-collection", Slugs());
        Assert.DoesNotContain("command:mock-servers", Slugs());
        Assert.Equal("", _shell.MocksStatusText);
        Assert.Equal("", _shell.MonitorsStatusText);
    }

    [Fact]
    public async Task Folder_commands_open_or_create_and_show_their_section_and_skip_requests()
    {
        Attach();
        var (top, root, _) = await TreeAsync();
        var nested = root.Children.Single(c => c.IsFolder);
        var request = root.Children.Single(c => !c.IsFolder);

        _shell.RunFolderCommand.Execute(nested);
        Assert.Equal(ShellSection.Runner, _shell.Section);
        _shell.LoadTestFolderCommand.Execute(root);
        Assert.Equal(ShellSection.LoadTest, _shell.Section);
        await _shell.MockFromFolderCommand.ExecuteAsync(root);
        Assert.Equal(ShellSection.MockServers, _shell.Section);
        await _shell.MonitorFolderCommand.ExecuteAsync(root);
        Assert.Equal(ShellSection.Monitors, _shell.Section);
        Assert.Single(await _mockStore.ListAsync(Ct));
        Assert.Equal(top.Id, (await _monitorStore.ListAsync(Ct)).Single().FolderId);
        Assert.False(_shell.RunFolderCommand.CanExecute(request));
        Assert.False(_shell.LoadTestFolderCommand.CanExecute(request));
        Assert.False(_shell.MockFromFolderCommand.CanExecute(request));
        Assert.False(_shell.MonitorFolderCommand.CanExecute(request));
        Assert.True(_shell.RunFolderCommand.CanExecute(nested));
    }

    [Fact]
    public async Task Without_a_folder_the_tools_offer_the_collection_folders_and_cannot_run()
    {
        Attach();
        _shell.ShowRunnerCommand.Execute(null);
        var (top, _, _) = await TreeAsync(); // the tree refresh reaches the already attached tools

        foreach (var setup in new[] { _runner.Setup, _load.Requests })
        {
            Assert.False(setup.HasFolder);
            Assert.Empty(setup.Items);
            Assert.False(setup.CanRun);
            Assert.Null(setup.SelectedFolder);
            Assert.Equal(["Top", "Top/Nested"], setup.FolderChoices.Select(c => c.Path));
        }

        Assert.False(_runner.RunCommand.CanExecute(null));
        Assert.False(_load.StartCommand.CanExecute(null));
        Assert.Equal(top.Id, _runner.Setup.FolderChoices[0].Id);
    }

    [Fact]
    public async Task Choosing_a_folder_loads_its_requests_and_changing_it_reloads()
    {
        Attach();
        var (top, root, _) = await TreeAsync();
        var nested = root.Children.Single(c => c.IsFolder);

        foreach (var setup in new[] { _runner.Setup, _load.Requests })
        {
            setup.SelectedFolder = setup.FolderChoices[0];
            Assert.True(setup.HasFolder);
            Assert.Equal(top.Id, setup.FolderId);
            Assert.Single(setup.Items);

            setup.SelectedFolder = setup.FolderChoices[1];
            Assert.Equal(nested.Id, setup.FolderId);
            Assert.Empty(setup.Items);
        }

        _shell.RunFolderCommand.Execute(root); // a context menu pre-selects the folder in the selector
        Assert.Equal(top.Id, _runner.Setup.SelectedFolder?.Id);
        Assert.Single(_runner.Setup.Items);
        _shell.LoadTestFolderCommand.Execute(nested);
        Assert.Equal(nested.Id, _load.Requests.SelectedFolder?.Id);
    }

    [Fact]
    public async Task The_folder_cannot_change_while_a_run_or_a_load_test_is_going_on()
    {
        Attach();
        var (top, _, _) = await TreeAsync();
        _runner.Setup.SelectedFolder = _runner.Setup.FolderChoices[0];
        _load.Requests.SelectedFolder = _load.Requests.FolderChoices[0];

        _runner.IsRunning = true;
        _load.IsRunning = true;
        _runner.Setup.SelectedFolder = _runner.Setup.FolderChoices[1];
        _load.Requests.SelectedFolder = _load.Requests.FolderChoices[1];

        Assert.Equal(top.Id, _runner.Setup.FolderId);
        Assert.Equal(top.Id, _runner.Setup.SelectedFolder?.Id);
        Assert.Single(_runner.Setup.Items);
        Assert.Equal(top.Id, _load.Requests.FolderId);
        Assert.Equal(top.Id, _load.Requests.SelectedFolder?.Id);

        _runner.IsRunning = false;
        _runner.Setup.SelectedFolder = _runner.Setup.FolderChoices[1];
        Assert.NotEqual(top.Id, _runner.Setup.FolderId);
    }

    [Fact]
    public async Task The_palette_lists_the_tools_and_opens_them_with_and_without_an_active_collection_request()
    {
        Attach();
        var (_, _, request) = await TreeAsync();

        await RunAllAsync();
        Assert.Empty(_runner.Setup.Items);

        _shell.Tabs.Open(request);
        await RunAllAsync();

        Assert.Single(_runner.Setup.Items);
        Assert.Single(_load.Requests.Items);
        Assert.Equal(
            [Strings.PaletteRunCollection, Strings.PaletteLoadTest, Strings.PaletteMockServers, Strings.PaletteMonitors],
            new CommandsPaletteSource(_shell).GetItems().Where(i => i.Id is "command:run-collection" or "command:load-test" or "command:mock-servers" or "command:monitors").Select(i => i.Title));
        return;

        async Task RunAllAsync()
        {
            var items = new CommandsPaletteSource(_shell).GetItems();
            foreach (var slug in new[] { "run-collection", "load-test", "mock-servers", "monitors" })
            {
                await items.Single(i => i.Id == "command:" + slug).Execute();
                Assert.Equal(slug switch { "run-collection" => ShellSection.Runner, "load-test" => ShellSection.LoadTest, "mock-servers" => ShellSection.MockServers, _ => ShellSection.Monitors }, _shell.Section);
            }
        }
    }

    [Fact]
    public async Task Status_texts_follow_the_tool_view_models()
    {
        Attach();
        var changed = new List<string?>();
        _shell.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        Assert.Equal(Strings.RunnerStatusBar, _shell.RunnerStatusText);
        Assert.Equal("", _shell.MocksStatusText);

        await _mocks.LoadAsync();
        await _mocks.NewServerCommand.ExecuteAsync(null);
        await _mocks.StartCommand.ExecuteAsync(null);

        Assert.Equal(_mocks.RunningText, _shell.MocksStatusText);
        Assert.NotEqual("", _shell.MocksStatusText);
        Assert.Contains(nameof(ShellViewModel.MocksStatusText), changed);
    }

    [Fact]
    public void Default_section_is_requests_and_tools_are_not_selected()
    {
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.True(_shell.IsRequestsSection);
        Assert.True(_shell.IsCollectionsSelected);
        Assert.False(_shell.IsHistorySelected);
        Assert.False(_shell.IsRunnerSection || _shell.IsLoadTestSection || _shell.IsMockServersSection || _shell.IsMonitorsSection);
    }

    [Fact]
    public void Not_attached_the_show_commands_are_disabled_and_the_section_stays()
    {
        _shell.RequestRunner();
        _shell.RequestMonitors();

        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.False(_shell.ShowRunnerCommand.CanExecute(null));
        Assert.False(_shell.ShowLoadTestCommand.CanExecute(null));
        Assert.False(_shell.ShowMockServersCommand.CanExecute(null));
        Assert.False(_shell.ShowMonitorsCommand.CanExecute(null));
    }

    [Fact]
    public void Show_commands_set_the_section_and_raise_the_change()
    {
        Attach();
        var changed = new List<string?>();
        _shell.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        (System.Windows.Input.ICommand Command, ShellSection Section, Func<bool> Flag)[] cases =
        [
            (_shell.ShowRunnerCommand, ShellSection.Runner, () => _shell.IsRunnerSection),
            (_shell.ShowLoadTestCommand, ShellSection.LoadTest, () => _shell.IsLoadTestSection),
            (_shell.ShowMockServersCommand, ShellSection.MockServers, () => _shell.IsMockServersSection),
            (_shell.ShowMonitorsCommand, ShellSection.Monitors, () => _shell.IsMonitorsSection),
        ];
        foreach (var (command, section, flag) in cases)
        {
            Assert.True(command.CanExecute(null));
            command.Execute(null);

            Assert.Equal(section, _shell.Section);
            Assert.True(flag());
            Assert.False(_shell.IsRequestsSection);
            Assert.False(_shell.IsCollectionsSelected);
        }

        Assert.Contains(nameof(ShellViewModel.Section), changed);
        Assert.Contains(nameof(ShellViewModel.IsRunnerSection), changed);
        Assert.Contains(nameof(ShellViewModel.IsRequestsSection), changed);
        Assert.Contains(nameof(ShellViewModel.IsCollectionsSelected), changed);
    }

    [Fact]
    public async Task Folder_commands_and_palette_entries_set_their_section()
    {
        Attach();
        var (top, root, _) = await TreeAsync();

        _shell.RunFolderCommand.Execute(root);
        Assert.Equal(ShellSection.Runner, _shell.Section);
        Assert.NotEmpty(_runner.Setup.Items);
        _shell.LoadTestFolderCommand.Execute(root);
        Assert.Equal(ShellSection.LoadTest, _shell.Section);
        Assert.NotEmpty(_load.Requests.Items);
        await _shell.MockFromFolderCommand.ExecuteAsync(root);
        Assert.Equal(ShellSection.MockServers, _shell.Section);
        Assert.Single(await _mockStore.ListAsync(Ct));
        await _shell.MonitorFolderCommand.ExecuteAsync(root);
        Assert.Equal(ShellSection.Monitors, _shell.Section);
        Assert.Equal(top.Id, (await _monitorStore.ListAsync(Ct)).Single().FolderId);

        var items = new CommandsPaletteSource(_shell).GetItems();
        foreach (var (slug, section) in new[]
        {
            ("run-collection", ShellSection.Runner), ("load-test", ShellSection.LoadTest),
            ("mock-servers", ShellSection.MockServers), ("monitors", ShellSection.Monitors),
        })
        {
            _shell.ShowCollectionsCommand.Execute(null);
            await items.Single(i => i.Id == "command:" + slug).Execute();
            Assert.Equal(section, _shell.Section);
        }
    }

    [Fact]
    public void Collections_history_and_tab_actions_bring_the_requests_back()
    {
        Attach();
        var a = HttpRequestDefinition.Create("a");
        var b = HttpRequestDefinition.Create("b");
        _shell.Tabs.Open(a);
        _shell.Tabs.Open(b);

        _shell.ShowRunnerCommand.Execute(null);
        _shell.ShowCollectionsCommand.Execute(null);
        Assert.Equal((ShellSection.Requests, true, false), (_shell.Section, _shell.IsCollectionsSelected, _shell.IsHistorySelected));

        _shell.ShowRunnerCommand.Execute(null);
        _shell.ShowHistoryCommand.Execute(null);
        Assert.Equal((ShellSection.Requests, false, true), (_shell.Section, _shell.IsCollectionsSelected, _shell.IsHistorySelected));

        _shell.ShowMonitorsCommand.Execute(null);
        _shell.Tabs.NewTab();
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.True(_shell.Tabs.ActiveTab!.IsNew);

        _shell.ShowRunnerCommand.Execute(null);
        _shell.Tabs.Open(a);
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.Equal(a.Id, _shell.Tabs.ActiveTab!.Id);

        _shell.ShowRunnerCommand.Execute(null);
        _shell.Tabs.OpenAsNew(b);
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.NotEqual(b.Id, _shell.Tabs.ActiveTab!.Id);

        _shell.Tabs.ActiveTab = _shell.Tabs.Tabs.Single(t => t.Id == a.Id);
        _shell.ShowRunnerCommand.Execute(null);
        _shell.Tabs.NextTabCommand.Execute(null);
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.NotEqual(a.Id, _shell.Tabs.ActiveTab!.Id);

        _shell.ShowRunnerCommand.Execute(null);
        _shell.Tabs.CloseWithoutPrompt(a.Id);
        Assert.Equal(ShellSection.Runner, _shell.Section);
    }

    [Fact]
    public async Task Close_does_not_ask_when_idle_or_with_only_a_mock_server_running()
    {
        Attach();
        await _mocks.LoadAsync();
        await _mocks.NewServerCommand.ExecuteAsync(null);
        await _mocks.StartCommand.ExecuteAsync(null);

        Assert.True(await _shell.RequestCloseAsync());
        Assert.Empty(_dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task Close_asks_about_unsaved_mock_edits()
    {
        Attach();
        await _mocks.NewServerCommand.ExecuteAsync(null);
        _mocks.Name = "renamed";
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.False(await _shell.RequestCloseAsync());
        Assert.Equal(["renamed"], _dialogs.UnsavedPrompts);
        Assert.Equal(ShellSection.MockServers, _shell.Section);

        _dialogs.UnsavedAnswer = UnsavedChoice.Save;
        Assert.True(await _shell.RequestCloseAsync());
        Assert.Equal("renamed", (await _mockStore.ListAsync(Ct)).Single().Name);
    }

    private (List<ShellSection> Requested, List<ShellSection> Docked) Track()
    {
        List<ShellSection> requested = [];
        List<ShellSection> docked = [];
        _shell.DetachedWindowRequested += (_, s) => requested.Add(s);
        _shell.Redocked += (_, s) => docked.Add(s);
        return (requested, docked);
    }

    [Fact]
    public void Only_monitors_can_detach_and_nothing_happens_without_the_tools()
    {
        var (requested, _) = Track();

        Assert.True(ShellViewModel.CanDetach(ShellSection.Monitors));
        Assert.False(ShellViewModel.CanDetach(ShellSection.Runner));
        Assert.Throws<ArgumentException>(() => _shell.Detach(ShellSection.Runner));
        _shell.Detach(ShellSection.Monitors);
        Assert.False(_shell.IsMonitorsDetached);
        Assert.Empty(requested);
        Assert.False(_shell.DetachMonitorsCommand.CanExecute(null));
    }

    [Fact]
    public void Detach_moves_the_main_area_to_requests_and_a_second_call_only_activates()
    {
        Attach();
        var (requested, _) = Track();
        _shell.RequestMonitors();

        _shell.Detach(ShellSection.Monitors);

        Assert.True(_shell.IsMonitorsDetached);
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.Equal([ShellSection.Monitors], requested);
        Assert.Equal(Strings.MonitorDetachedRail, _shell.MonitorsRailText);

        _shell.Detach(ShellSection.Monitors);
        Assert.Equal([ShellSection.Monitors, ShellSection.Monitors], requested);
        Assert.Equal(ShellSection.Requests, _shell.Section);

        _shell.Redock(ShellSection.Monitors, show: false);
        _shell.RequestRunner();
        _shell.Detach(ShellSection.Monitors);
        Assert.Equal(ShellSection.Runner, _shell.Section);
    }

    [Fact]
    public async Task While_detached_every_entry_point_activates_the_window_and_keeps_the_section()
    {
        Attach();
        var (top, root, _) = await TreeAsync();
        _shell.Detach(ShellSection.Monitors);
        var (requested, _) = Track();

        _shell.ShowMonitorsCommand.Execute(null);
        _shell.RequestMonitors();
        _shell.Section = ShellSection.Monitors;
        await _shell.MonitorFolderCommand.ExecuteAsync(root);

        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.Equal(4, requested.Count);
        Assert.All(requested, s => Assert.Equal(ShellSection.Monitors, s));
        Assert.Equal(top.Id, (await _monitorStore.ListAsync(Ct)).Single().FolderId);
    }

    [Fact]
    public void Redock_shows_or_not_and_ignores_a_section_that_is_not_detached()
    {
        Attach();
        var (_, docked) = Track();
        _shell.Redock(ShellSection.Monitors, show: true);
        Assert.Empty(docked);

        _shell.Detach(ShellSection.Monitors);
        _shell.Redock(ShellSection.Monitors, show: true);
        Assert.False(_shell.IsMonitorsDetached);
        Assert.Equal([ShellSection.Monitors], docked);
        Assert.Equal(ShellSection.Monitors, _shell.Section);
        Assert.Equal(Strings.MonitorTitle, _shell.MonitorsRailText);

        _shell.RequestRunner();
        _shell.Detach(ShellSection.Monitors);
        _shell.Redock(ShellSection.Monitors, show: false);
        Assert.Equal(ShellSection.Runner, _shell.Section);

        _shell.Detach(ShellSection.Monitors);
        _shell.RedockMonitorsCommand.Execute(null);
        Assert.Equal(ShellSection.Monitors, _shell.Section);
    }

    private async Task DirtyMonitorAsync()
    {
        var (_, root, _) = await TreeAsync();
        await _shell.MonitorFolderCommand.ExecuteAsync(root);
        _shell.Section = ShellSection.Requests;
        _monitors.Name = "renamed";
    }

    [Fact]
    public async Task Close_asks_about_unsaved_monitor_edits()
    {
        Attach();
        await DirtyMonitorAsync();

        Assert.False(await _shell.RequestCloseAsync());
        Assert.Equal(["renamed"], _dialogs.UnsavedPrompts);
        Assert.Equal(ShellSection.Monitors, _shell.Section);

        _dialogs.UnsavedAnswer = UnsavedChoice.Save;
        Assert.True(await _shell.RequestCloseAsync());
        Assert.Equal("renamed", (await _monitorStore.ListAsync(Ct)).Single().Name);
        Assert.Equal(["renamed", "renamed"], _dialogs.UnsavedPrompts);
    }

    [Fact]
    public async Task Close_with_discarded_or_no_monitor_edits_goes_on()
    {
        Attach();
        await DirtyMonitorAsync();
        _dialogs.UnsavedAnswer = UnsavedChoice.Discard;
        Assert.True(await _shell.RequestCloseAsync());
        Assert.Single(_dialogs.UnsavedPrompts);
    }

    [Fact]
    public async Task Close_does_not_ask_when_the_monitor_is_clean()
    {
        Attach();
        var (_, root, _) = await TreeAsync();
        await _shell.MonitorFolderCommand.ExecuteAsync(root);

        Assert.True(await _shell.RequestCloseAsync());
        Assert.Empty(_dialogs.UnsavedPrompts);
    }

    [Fact]
    public async Task Close_with_a_detached_dirty_monitor_activates_its_window()
    {
        Attach();
        await DirtyMonitorAsync();
        _shell.Detach(ShellSection.Monitors);
        var (requested, _) = Track();

        Assert.False(await _shell.RequestCloseAsync());

        Assert.Equal([ShellSection.Monitors], requested);
        Assert.NotEqual(ShellSection.Monitors, _shell.Section);
        Assert.Single(_dialogs.UnsavedPrompts);
    }

    [Fact]
    public async Task Close_asks_while_a_run_is_in_progress()
    {
        Attach();
        var (_, root, _) = await TreeAsync();

        _hold = true;
        _runner.Open(root.Node);
        var run = _runner.RunCommand.ExecuteAsync(null);
        await WaitAsync(() => _runner.IsRunning);
        _dialogs.ConfirmAnswer = false;
        List<string> log = [];
        _shell.Own(new Recorder(log, "s"));

        Assert.False(await _shell.RequestCloseAsync());
        Assert.Equal([Strings.ShellCloseRunning], _dialogs.ConfirmMessages.Where(m => m == Strings.ShellCloseRunning));
        Assert.Empty(log);

        _dialogs.ConfirmAnswer = true;
        Assert.True(await _shell.RequestCloseAsync());
        Assert.Equal(["s:sync"], log);

        _runner.StopCommand.Execute(null);
        _gate.TrySetResult();
        await run;
    }

    [Fact]
    public async Task Close_asks_while_a_load_test_is_in_progress()
    {
        Attach();
        var (_, root, _) = await TreeAsync();
        _hold = true;
        _load.Open(root.Node);
        _load.VirtualUsers = 1;
        _load.DurationSeconds = 60;
        _dialogs.ConfirmAnswer = true;
        var run = _load.StartCommand.ExecuteAsync(null);
        await WaitAsync(() => _load.IsRunning);
        _dialogs.ConfirmMessages.Clear();
        _dialogs.ConfirmAnswer = false;

        Assert.False(await _shell.RequestCloseAsync());
        Assert.Equal([Strings.ShellCloseRunning], _dialogs.ConfirmMessages);

        _load.StopCommand.Execute(null);
        _gate.TrySetResult();
        await run;
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10, Ct);
        }

        Assert.True(condition());
    }

    [Fact]
    public async Task Owned_async_resources_are_disposed_on_close_after_the_sync_ones()
    {
        List<string> log = [];
        _shell.OwnAsync(new Recorder(log, "a"));
        _shell.Own(new Recorder(log, "s"));

        Assert.True(await _shell.RequestCloseAsync());

        Assert.Equal(["s:sync", "a:async"], log);
    }

    private sealed class JsonYaml : IYamlTreeReader
    {
        public DataNode Parse(string yaml) => DataNodeJson.Parse(yaml);
    }

    private sealed class RecordingReader : IPluginPackageReader
    {
        public List<string> Paths { get; } = [];

        public Task<PluginPackage> ReadAsync(string path, CancellationToken ct)
        {
            Paths.Add(path);
            throw new PluginPackageException("bad package");
        }
    }

    private readonly RecordingReader _pluginReader = new();

    private PluginsViewModel CreatePlugins()
    {
        var folders = new InMemoryPluginFolderStore();
        var state = new InMemoryPluginStateStore();
        var parser = new PluginManifestParser(new JsonYaml());
        var app = new AppInfo(AppVersion.Parse("0.6.0"));
        var catalog = new PluginCatalog(folders, state, parser, app, () => "w1");
        return new PluginsViewModel(
            new PluginManager(catalog, folders, state, _pluginReader, parser, app, () => "w1", TimeProvider.System), catalog, _dialogs, new ConsoleViewModel(), () => true);
    }

    [Fact]
    public void Plugins_not_attached_has_no_command_section_or_palette_entries()
    {
        _shell.RequestPlugins();

        Assert.Null(_shell.Plugins);
        Assert.False(_shell.ShowPluginsCommand.CanExecute(null));
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.DoesNotContain("command:plugins", Slugs());
        Assert.DoesNotContain("command:plugins-install", Slugs());
        Assert.Throws<ArgumentNullException>(() => _shell.AttachPlugins(null!));
    }

    [Fact]
    public void Show_plugins_sets_the_section_and_a_tab_returns_to_the_requests()
    {
        var plugins = CreatePlugins();
        _shell.AttachPlugins(plugins);
        Assert.Throws<InvalidOperationException>(() => _shell.AttachPlugins(plugins));
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.True(_shell.ShowPluginsCommand.CanExecute(null));

        _shell.ShowPluginsCommand.Execute(null);

        Assert.Same(plugins, _shell.Plugins);
        Assert.Equal(ShellSection.Plugins, _shell.Section);
        Assert.True(_shell.IsPluginsSection);
        // The views only act on Ctrl+W and Ctrl+S while the requests are shown.
        Assert.False(_shell.IsRequestsSection);

        _shell.Tabs.NewTab();
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.False(_shell.IsPluginsSection);
    }

    [Fact]
    public async Task The_palette_shows_the_plugins_and_starts_an_install()
    {
        _shell.AttachPlugins(CreatePlugins());
        _dialogs.PickFileAnswer = "acme.yaapic-plugin";
        var items = new CommandsPaletteSource(_shell).GetItems();
        Assert.Equal(Strings.PluginsTitle, items.Single(i => i.Id == "command:plugins").Title);
        Assert.Equal(Strings.PluginsInstallPalette, items.Single(i => i.Id == "command:plugins-install").Title);

        await items.Single(i => i.Id == "command:plugins").Execute();
        Assert.Equal(ShellSection.Plugins, _shell.Section);

        _shell.ShowCollectionsCommand.Execute(null);
        await items.Single(i => i.Id == "command:plugins-install").Execute();
        Assert.Equal(ShellSection.Plugins, _shell.Section);
        Assert.Equal(["acme.yaapic-plugin"], _pluginReader.Paths);
    }

    private async Task<FlowDefinition> SavedFlowAsync(string name = "flow")
    {
        var flow = FlowDefinition.Create(name);
        await _flowStore.SaveAsync(flow, Ct);
        return flow;
    }

    [Fact]
    public async Task Flows_not_attached_has_no_command_section_or_palette_entries()
    {
        await _shell.RequestFlowsAsync();

        Assert.Null(_shell.Flows);
        Assert.False(_shell.ShowFlowsCommand.CanExecute(null));
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.DoesNotContain("command:flows", Slugs());
        Assert.DoesNotContain("command:new-flow", Slugs());
        Assert.Throws<ArgumentNullException>(() => _shell.AttachFlows(null!));
    }

    [Fact]
    public async Task Show_flows_sets_the_section_and_loads_the_list()
    {
        await SavedFlowAsync("saved");
        _shell.AttachFlows(_flows);
        Assert.Throws<InvalidOperationException>(() => _shell.AttachFlows(_flows));
        Assert.True(_shell.ShowFlowsCommand.CanExecute(null));

        await _shell.ShowFlowsCommand.ExecuteAsync(null);

        Assert.Equal(ShellSection.Flows, _shell.Section);
        Assert.True(_shell.IsFlowsSection);
        Assert.False(_shell.IsRequestsSection || _shell.IsCollectionsSelected);
        Assert.Equal(["saved"], _flows.Flows.Select(f => f.Name));

        _shell.ShowCollectionsCommand.Execute(null);
        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.False(_shell.IsFlowsSection);
    }

    [Fact]
    public async Task The_palette_shows_the_flows_and_creates_a_flow()
    {
        _shell.AttachFlows(_flows);
        var items = new CommandsPaletteSource(_shell).GetItems();
        Assert.Equal(Strings.FlowsTitle, items.Single(i => i.Id == "command:flows").Title);

        await items.Single(i => i.Id == "command:flows").Execute();
        Assert.Equal(ShellSection.Flows, _shell.Section);
        Assert.Empty(_flows.Flows);

        _shell.ShowCollectionsCommand.Execute(null);
        await items.Single(i => i.Id == "command:new-flow").Execute();
        Assert.Equal(ShellSection.Flows, _shell.Section);
        Assert.Equal(Strings.FlowsNew, Assert.Single(_flows.Flows).Name);
        Assert.Single((await _flowStore.ListAsync(Ct)).Flows);
    }

    [Fact]
    public async Task Opening_a_request_from_the_inspector_shows_it_in_a_tab()
    {
        _shell.AttachFlows(_flows);
        var (_, _, request) = await TreeAsync(); // the tree reaches the flows through the refresh
        await SavedFlowAsync();
        await _shell.RequestFlowsAsync();
        var node = FlowNode.Create(FlowNodeKind.Request, "Call", 0, 0) with { RequestId = request.Id };
        _flows.Canvas.Apply(_flows.Canvas.Definition with { Nodes = [.. _flows.Canvas.Definition.Nodes, node] });
        _flows.Canvas.Select(node.Id);

        _flows.Inspector.OpenRequestCommand.Execute(null);

        Assert.Equal(ShellSection.Requests, _shell.Section);
        Assert.Equal(request.Id, _shell.Tabs.ActiveTab!.Id);
    }

    [Fact]
    public async Task Close_during_a_flow_run_asks_once()
    {
        _shell.AttachFlows(_flows);
        _flows.IsRunning = true;
        _dialogs.ConfirmAnswer = false;

        Assert.False(await _shell.RequestCloseAsync());
        Assert.Equal([Strings.ShellCloseRunning], _dialogs.ConfirmMessages);

        _dialogs.ConfirmAnswer = true;
        Assert.True(await _shell.RequestCloseAsync());
        Assert.Equal([Strings.ShellCloseRunning, Strings.ShellCloseRunning], _dialogs.ConfirmMessages);
        Assert.Empty(_dialogs.UnsavedPrompts);
    }

    [Fact]
    public async Task Close_with_an_unsaved_flow_asks_and_cancel_keeps_yaapic_open()
    {
        _shell.AttachFlows(_flows);
        var flow = await SavedFlowAsync("saved");
        await _shell.RequestFlowsAsync();
        _flows.Canvas.Apply(_flows.Canvas.Definition with { Name = "renamed" });
        _shell.ShowCollectionsCommand.Execute(null);

        _dialogs.UnsavedAnswer = UnsavedChoice.Cancel;
        Assert.False(await _shell.RequestCloseAsync());
        Assert.Equal(["renamed"], _dialogs.UnsavedPrompts);
        Assert.Equal(ShellSection.Flows, _shell.Section);
        Assert.True(_flows.IsDirty);

        Assert.Equal("saved", (await _flowStore.ListAsync(Ct)).Flows.Single().Name);

        _dialogs.UnsavedAnswer = UnsavedChoice.Save;
        Assert.True(await _shell.RequestCloseAsync());
        Assert.Equal("renamed", (await _flowStore.ListAsync(Ct)).Flows.Single(f => f.Id == flow.Id).Name);
    }

    [Fact]
    public async Task Close_with_a_discarded_flow_edit_goes_on_without_saving()
    {
        _shell.AttachFlows(_flows);
        await SavedFlowAsync("saved");
        await _shell.RequestFlowsAsync();
        _flows.Canvas.Apply(_flows.Canvas.Definition with { Name = "renamed" });
        _dialogs.UnsavedAnswer = UnsavedChoice.Discard;

        Assert.True(await _shell.RequestCloseAsync());
        Assert.Single(_dialogs.UnsavedPrompts);
        Assert.Equal("saved", (await _flowStore.ListAsync(Ct)).Flows.Single().Name);
    }
}
