using System.Text;
using Yaapic.Core.Flows;
using Yaapic.Core.Import;
using Yaapic.Domain.Flows;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Console;
using Yaapic.ViewModels.Flows;

namespace Yaapic.ViewModels.Tests.Flows;

public sealed class FlowTransferViewModelTests
{
    private readonly InMemoryFlowStore _store = new();
    private readonly FakeDialogService _dialogs = new() { SaveFileAnswer = true, PickFileAnswer = "in.flows.yaml" };
    private readonly MemoryFormat _format = new();

    // Writes a bundle to an in-memory slot and reads it back: the real file format is tested in Infrastructure.
    private sealed class MemoryFormat : IFlowBundleFormat
    {
        public FlowBundle? Last { get; set; }

        public string? Error { get; set; }

        public string FileExtension => ".flows.yaml";

        public string Write(FlowBundle bundle)
        {
            Last = bundle;
            return "bundle";
        }

        public FlowBundle Read(string text) => Error is { } e ? throw new ImportException(e) : Last!;
    }

    private sealed class TextReader : IImportInputReader
    {
        public Task<ImportInput> ReadFileAsync(string path, CancellationToken ct) => Task.FromResult(ImportInput.FromText(path, "bundle"));

        public Task<ImportInput> ReadFolderAsync(string path, CancellationToken ct) => throw new NotSupportedException();
    }

    private async Task<FlowsViewModel> LoadedAsync()
    {
        await _store.SaveAsync(FlowDefinition.Create("Root"), CancellationToken.None);
        var vm = FlowsRig.Create(_store, _dialogs, new ConsoleViewModel(), format: _format, files: new TextReader());
        await vm.EnsureLoadedAsync();
        return vm;
    }

    [Fact]
    public async Task Export_flow_saves_the_bundle_of_the_open_flow()
    {
        var vm = await LoadedAsync();

        await vm.ExportFlowCommand.ExecuteAsync(null);

        var (name, content) = Assert.Single(_dialogs.SavedFiles);
        Assert.Equal("root.flows.yaml", name);
        Assert.Equal("bundle", Encoding.UTF8.GetString(content));
        Assert.Equal("Root", Assert.Single(_format.Last!.Flows).Name);
    }

    [Fact]
    public async Task Importing_a_colliding_flow_renames_it_by_default_and_reports_it()
    {
        var vm = await LoadedAsync();
        await vm.ExportAllFlowsCommand.ExecuteAsync(null);

        await vm.ImportFlowsCommand.ExecuteAsync(null);

        Assert.Single(_dialogs.ChooseMessages);
        Assert.Equal(["Root", "Root 2"], vm.Flows.Select(f => f.Name));
        Assert.Equal("Root 2", vm.SelectedFlow!.Name);
        Assert.Contains(Strings.FlowsImportRenamed("Root", "Root 2"), _dialogs.ConfirmMessages.Last(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Canceling_the_collision_choice_imports_nothing()
    {
        var vm = await LoadedAsync();
        await vm.ExportAllFlowsCommand.ExecuteAsync(null);
        _dialogs.ChooseAnswer = -1;

        await vm.ImportFlowsCommand.ExecuteAsync(null);

        Assert.Single(vm.Flows);
        Assert.Empty(_dialogs.ConfirmMessages);
    }

    [Fact]
    public async Task A_bad_file_shows_the_reason()
    {
        var vm = await LoadedAsync();
        _format.Error = "too new";

        await vm.ImportFlowsCommand.ExecuteAsync(null);

        Assert.Equal([Strings.FlowsImportFailed("too new")], _dialogs.ConfirmMessages);
        Assert.Single(vm.Flows);
    }
}
