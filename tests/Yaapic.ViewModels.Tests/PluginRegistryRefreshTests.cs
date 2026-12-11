using Yaapic.Core.CodeGeneration;
using Yaapic.Core.Export;
using Yaapic.Core.Import;
using Yaapic.Domain.Http;
using Yaapic.Core.Http;
using Yaapic.Localization;
using Yaapic.TestDoubles;
using Yaapic.ViewModels.Import;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Tests;

public sealed class PluginRegistryRefreshTests
{
    private sealed class Generator(string id) : ICodeGenerator
    {
        public string Id => id;

        public string DisplayName => id;

        public string EditorLanguage => "plaintext";

        public string Generate(CodeRequest request) => id;
    }

    private sealed class Importer(string id) : IImporter
    {
        public string Id => id;

        public string DisplayName => id;

        public ImportConfidence Sniff(ImportInput input) => ImportConfidence.None;

        public ImportBundle Import(ImportInput input, ImportContext context) => throw new NotSupportedException();
    }

    private sealed class Exporter(string id) : IExporter
    {
        public string Id => id;

        public string DisplayName => id;

        public string FileExtension => ".json";

        public bool RequiresCollection => true;

        public ExportResult Export(ExportSource source) => throw new NotSupportedException();
    }

    private readonly FakePluginContributions _plugins = new();

    public PluginRegistryRefreshTests() => Localizer.Use(UiLanguage.English);

    [Fact]
    public void Code_targets_refresh_and_fall_back_when_the_selection_disappears()
    {
        _plugins.CodeGenerators = [new Generator("plugin:x/g")];
        var vm = new CodeGenerationViewModel(
            new CodeGeneratorRegistry([new Generator("curl")], _plugins),
            () => new ResolvedRequest(HttpMethodKind.Get, "https://x.test", [], null, null, []),
            new InMemoryPreferencesStore(),
            new FakeDialogService());
        vm.SelectedTarget = vm.Targets[1];

        _plugins.CodeGenerators = [new Generator("plugin:x/h")];
        _plugins.Raise();

        Assert.Equal(["curl", "plugin:x/h"], vm.Targets.Select(t => t.Id));
        Assert.Equal("curl", vm.SelectedTarget!.Id);

        vm.SelectedTarget = vm.Targets[1];
        _plugins.Raise();
        Assert.Equal("plugin:x/h", vm.SelectedTarget!.Id);
    }

    [Fact]
    public void Import_formats_refresh_and_fall_back_to_automatic_detection()
    {
        _plugins.Importers = [new Importer("plugin:x/i")];
        var registry = new ImporterRegistry([new Importer("pm")], _plugins);
        var requests = new InMemoryRequestStore();
        var applier = new ImportApplier(requests, new InMemoryCollectionStore(requests), new InMemoryEnvironmentStore(), new InMemoryGlobalsStore(), () => true);
        var vm = new ImportViewModel(new ImportService(registry, applier), registry, null!, new FakeDialogService(), () => Task.CompletedTask);
        vm.SelectedFormat = vm.Formats[2];
        Assert.Equal("plugin:x/i", vm.SelectedFormat.Id);

        _plugins.Importers = [];
        _plugins.Raise();

        Assert.Equal([null, "pm"], vm.Formats.Select(f => f.Id));
        Assert.Null(vm.SelectedFormat.Id);
    }

    [Fact]
    public void Export_formats_refresh_and_fall_back_to_the_first_one()
    {
        _plugins.Exporters = [new Exporter("plugin:x/e")];
        var collections = new InMemoryCollectionStore(new InMemoryRequestStore());
        var environments = new InMemoryEnvironmentStore();
        var vm = new ExportViewModel(new ExporterRegistry([new Exporter("postman")], _plugins),
            new ExportSourceReader(collections, environments, new InMemoryGlobalsStore()), collections, environments, new FakeDialogService());
        vm.SelectedFormat = vm.Formats[1];

        _plugins.Exporters = [];
        _plugins.Raise();

        Assert.Equal(["postman"], vm.Formats.Select(f => f.Id));
        Assert.Equal("postman", vm.SelectedFormat!.Id);
    }
}
