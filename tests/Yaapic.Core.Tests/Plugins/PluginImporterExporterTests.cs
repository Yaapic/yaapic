using System.Text;
using Yaapic.Core.Export;
using Yaapic.Core.Import;
using Yaapic.Core.Plugins;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Packages;
using Yaapic.Core.Plugins.Runtime;
using Yaapic.Core.Plugins.State;
using Yaapic.Core.Plugins.Storage;
using Yaapic.Core.Secrets;
using Yaapic.Core.Updates;
using Yaapic.Domain.Collections;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Plugins;

public class PluginImporterExporterTests
{
    private sealed class JsonYaml : IYamlTreeReader
    {
        public DataNode Parse(string yaml) => DataNodeJson.Parse(yaml);
    }

    private const string Id = "com.example.acme";

    private readonly FakePluginRuntime _runtime = new();
    private IPluginContributions _contributions = null!;

    private IImporter Importer => _contributions.Importers[0];

    private IExporter Exporter => _contributions.Exporters[0];

    private string LastInput => _runtime.Calls[^1].InputJson;

    private async Task SetUpAsync(bool sniff = true)
    {
        var sniffEntry = sniff ? ", \"sniff\": \"sniff\"" : "";
        var manifest = $$"""
            { "apiVersion": 1, "id": "{{Id}}", "name": "Acme", "version": "1.0.0", "publisher": "P",
              "engines": { "yaapic": ">=0.1.0" },
              "runtime": { "language": "javascript", "entry": "main.js" },
              "contributes": {
                "importers": [{ "id": "i", "name": "Imp"{{sniffEntry}}, "function": "import" }],
                "exporters": [{ "id": "e", "name": "Exp", "fileExtension": ".txt", "requiresCollection": true, "function": "export" }] } }
            """;
        var package = new PluginPackage([
            new PluginFile("plugin.yaml", Encoding.UTF8.GetBytes(manifest)),
            new PluginFile("main.js", Encoding.UTF8.GetBytes("// source")),
        ]);
        var folders = new InMemoryPluginFolderStore();
        folders.Folders.Add(new PluginFolder(PluginLocation.User, Id, folders.PathOf(PluginLocation.User, Id), package, []));
        var state = new InMemoryPluginStateStore
        {
            Approvals = [new PluginApproval($"user/{Id}", "1.0.0", PluginContentHash.Compute(package.Files), [], true, DateTimeOffset.UnixEpoch)],
        };
        var catalog = new PluginCatalog(folders, state, new PluginManifestParser(new JsonYaml()), new AppInfo(AppVersion.Parse("0.6.0")), () => null);
        var runner = new PluginCallRunner(
            _runtime,
            new FakeHttpTransport((_, _) => Task.FromResult(SendResult.Fail(SendFailureKind.Unknown, "x"))),
            new FixedSecretRedactor([]),
            new ManualTimeProvider(DateTimeOffset.UnixEpoch),
            (_, _) => { });
        _contributions = new PluginContributions(catalog, runner);
        await catalog.ReloadAsync(CancellationToken.None);
    }

    private ImportBundle Import(string json, out ImportContext context)
    {
        _runtime.Returns("import", json);
        context = new ImportContext(NextId(), ImportOptions.Default);
        return Importer.Import(ImportInput.FromText("in.txt", "x"), context);

        static Func<Guid> NextId()
        {
            var n = 0;
            return () => new Guid(++n, 0, 0, [0, 0, 0, 0, 0, 0, 0, 0]);
        }
    }

    private static List<HttpRequestDefinition> Requests(ImportFolder folder) =>
        [.. folder.Children.SelectMany(c => c is ImportFolder f ? Requests(f) : [((ImportRequest)c).Request])];

    [Fact]
    public async Task Id_and_display_name_come_from_the_manifest()
    {
        await SetUpAsync();

        Assert.Equal($"plugin:{Id}/i", Importer.Id);
        Assert.Equal("Imp (Acme)", Importer.DisplayName);
        Assert.Equal($"plugin:{Id}/e", Exporter.Id);
        Assert.Equal("Exp (Acme)", Exporter.DisplayName);
        Assert.Equal(".txt", Exporter.FileExtension);
        Assert.True(Exporter.RequiresCollection);
    }

    [Fact]
    public async Task The_registries_list_the_plugin_formats_after_the_built_ins()
    {
        await SetUpAsync();

        Assert.Equal($"plugin:{Id}/i", new ImporterRegistry([], _contributions).Importers[^1].Id);
        Assert.Equal($"plugin:{Id}/e", new ExporterRegistry([], _contributions).Exporters[^1].Id);
    }

    [Theory]
    [InlineData("\"certain\"", ImportConfidence.Certain)]
    [InlineData("\"possible\"", ImportConfidence.Possible)]
    [InlineData("\"none\"", ImportConfidence.None)]
    [InlineData("\"maybe\"", ImportConfidence.None)]
    [InlineData("42", ImportConfidence.None)]
    [InlineData("{", ImportConfidence.None)]
    public async Task Sniff_maps_the_result_and_never_throws(string result, ImportConfidence expected)
    {
        await SetUpAsync();
        _runtime.Returns("sniff", result);

        Assert.Equal(expected, Importer.Sniff(ImportInput.FromText("a.txt", "x")));
    }

    [Fact]
    public async Task Sniff_is_none_on_failure_or_without_a_sniff_function()
    {
        await SetUpAsync();
        _runtime.When("sniff", new PluginCallResult(PluginCallStatus.Failed, null, "boom", [], TimeSpan.Zero));
        Assert.Equal(ImportConfidence.None, Importer.Sniff(ImportInput.FromText("a.txt", "x")));

        await SetUpAsync(sniff: false);
        Assert.Equal(ImportConfidence.None, Importer.Sniff(ImportInput.FromText("a.txt", "x")));
    }

    [Fact]
    public async Task The_import_input_lists_the_files()
    {
        await SetUpAsync();
        _runtime.Returns("import", "{}");

        Importer.Import(new ImportInput("n", [new ImportFile("a/b.txt", "t\"x"), new ImportFile("c", "")]), ImportContext.Create());

        Assert.Equal("""{"name":"n","files":[{"path":"a/b.txt","text":"t\"x"},{"path":"c","text":""}]}""", LastInput);
    }

    [Fact]
    public async Task Import_maps_folders_variables_requests_bodies_auth_and_scripts()
    {
        await SetUpAsync();
        var bundle = Import("""
            { "name": "Shop", "variables": [{ "name": "host", "value": "h" }, { "name": "off", "value": "o", "enabled": false }],
              "environments": [{ "name": "Dev", "variables": [{ "name": "k", "value": "v" }] }],
              "globals": [{ "name": "ignored", "value": "x" }],
              "items": [
                { "type": "folder", "name": "F", "variables": [{ "name": "fv", "value": "1" }], "items": [
                  { "type": "request", "name": "raw", "method": "post", "url": "https://x.test/a?q=1", "headers": [{ "name": "H", "value": "V" }],
                    "body": { "kind": "raw", "contentType": "application/json", "text": "{}" },
                    "auth": { "kind": "basic", "username": "u", "password": "p" },
                    "scripts": { "preRequest": { "language": "lua", "source": "x()" }, "postResponse": null } } ] },
                { "type": "request", "name": "enc", "method": "GET", "url": "u",
                  "body": { "kind": "urlencoded", "fields": [{ "name": "a", "value": "1" }] }, "auth": { "kind": "bearer", "token": "t" } },
                { "type": "request", "name": "form", "method": "PUT", "url": "u",
                  "body": { "kind": "formdata", "fields": [{ "name": "f", "value": "p", "enabled": false, "isFile": true }] },
                  "auth": { "kind": "apikey", "key": "k", "value": "v", "in": "query" } },
                { "type": "request", "name": "bare" } ] }
            """, out var context);

        Assert.Equal("Shop", bundle.Collection!.Folder.Name);
        Assert.Equal([new("host", "h"), new("off", "o", false)], bundle.Collection.Folder.Variables);
        Assert.Equal("Dev", Assert.Single(bundle.Environments).Name);
        Assert.Empty(bundle.Globals);
        var folder = Assert.IsType<ImportFolder>(bundle.Collection.Children[0]);
        Assert.Equal([new KeyValueEntry("fv", "1")], folder.Folder.Variables);
        var raw = Requests(folder).Single();
        Assert.Equal(HttpMethodKind.Post, raw.Method);
        Assert.Equal("https://x.test/a", raw.Url);
        Assert.Equal([new KeyValueEntry("q", "1")], raw.QueryParams);
        Assert.Equal([new KeyValueEntry("H", "V")], raw.Headers);
        Assert.Equal(RequestBody.Raw(RawContentType.Json, "{}"), raw.Body);
        Assert.Equal(AuthKind.Basic, raw.Auth.Kind);
        Assert.Equal(("u", "p"), (raw.Auth.Username, raw.Auth.Password));
        Assert.Equal(new ScriptBlock(ScriptLanguage.Lua, "x()"), raw.Scripts.PreRequest);
        Assert.True(raw.Scripts.PostResponse.IsEmpty);

        var requests = Requests(bundle.Collection);
        Assert.Equal(RequestBody.UrlEncoded([new FormField("a", "1")]), requests.Single(r => r.Name == "enc").Body);
        Assert.Equal(("t", AuthKind.Bearer), (requests.Single(r => r.Name == "enc").Auth.Token, requests.Single(r => r.Name == "enc").Auth.Kind));
        var form = requests.Single(r => r.Name == "form");
        Assert.Equal(RequestBody.FormData([new FormField("f", "p", false, FormFieldKind.File)]), form.Body);
        Assert.Equal((AuthKind.ApiKey, ApiKeyLocation.Query, "k", "v"), (form.Auth.Kind, form.Auth.Location, form.Auth.Key, form.Auth.Value));
        var bare = requests.Single(r => r.Name == "bare");
        Assert.Equal((HttpMethodKind.Get, AuthKind.None, BodyKind.None), (bare.Method, bare.Auth.Kind, bare.Body.Kind));
        Assert.Empty(context.Report.Entries);
        Assert.All(requests.SelectMany(r => r.Headers.Concat(r.QueryParams)).Concat(bundle.Collection.Folder.Variables), v => Assert.False(v.IsSecret));
    }

    [Fact]
    public async Task Import_reports_plugin_warnings_and_unsupported_values()
    {
        await SetUpAsync();
        Import("""
            { "name": "C", "warnings": ["careful"], "items": [
                { "type": "request", "name": "r", "method": "FETCH", "url": "u",
                  "body": { "kind": "graph" }, "auth": { "kind": "ntlm" },
                  "scripts": { "preRequest": { "language": "ruby", "source": "x" } } },
                { "type": "widget", "name": "w" } ] }
            """, out var context);

        var messages = context.Report.Entries.Select(e => e.Message).ToList();
        Assert.Contains("Acme: careful", messages);
        Assert.Contains("Unsupported method \"FETCH\" in C/r was replaced by GET.", messages);
        Assert.Contains("Unsupported body kind \"graph\" in C/r was replaced by none.", messages);
        Assert.Contains("Unsupported authentication kind \"ntlm\" in C/r was replaced by none.", messages);
        Assert.Contains("Unsupported script language \"ruby\" in C/r was ignored.", messages);
        Assert.Contains("Unsupported item type \"widget\" in C was skipped.", messages);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("{")]
    public async Task Import_of_a_non_object_or_bad_json_throws_an_import_exception(string result)
    {
        await SetUpAsync();
        _runtime.Returns("import", result);

        var ex = Assert.Throws<ImportException>(() => Importer.Import(ImportInput.FromText("a", "x"), ImportContext.Create()));
        Assert.StartsWith($"The plugin {Id} failed: ", ex.Message);
    }

    [Fact]
    public async Task Import_failure_throws_an_import_exception()
    {
        await SetUpAsync();
        _runtime.When("import", new PluginCallResult(PluginCallStatus.Failed, null, "boom\nx", [], TimeSpan.Zero));

        var ex = Assert.Throws<ImportException>(() => Importer.Import(ImportInput.FromText("a", "x"), ImportContext.Create()));
        Assert.Equal($"The plugin {Id} failed: boom x", ex.Message);
    }

    private static ExportSource Source()
    {
        HttpRequestDefinition Req(string name) => HttpRequestDefinition.Create(name);
        var raw = Req("raw") with
        {
            Method = HttpMethodKind.Post,
            Url = "https://x.test/a",
            QueryParams = [new KeyValueEntry("q", "1")],
            Headers = [new KeyValueEntry("H", "V", false)],
            Body = RequestBody.Raw(RawContentType.Xml, "<a/>"),
            Auth = RequestAuth.None with { Kind = AuthKind.ApiKey, Key = "k", Value = "v", Location = ApiKeyLocation.Query },
            Scripts = new ScriptSet(new ScriptBlock(ScriptLanguage.JavaScript, "p()"), ScriptBlock.Empty),
        };
        var oauth = Req("oauth") with { Auth = RequestAuth.None with { Kind = AuthKind.OAuth2 } };
        var binary = Req("bin") with { Body = RequestBody.Binary("/f") };
        var form = Req("form") with { Body = RequestBody.FormData([new FormField("f", "/p", true, FormFieldKind.File)]) };
        var folder = FolderDefinition.Create("Sub") with { Variables = [new KeyValueEntry("sv", "")] };
        var root = FolderDefinition.Create("Root") with { Variables = [new KeyValueEntry("secret", "", true, true)] };
        var tree = CollectionNode.ForFolder(root, [
            CollectionNode.ForFolder(folder, [CollectionNode.ForRequest(raw)]),
            CollectionNode.ForRequest(oauth),
            CollectionNode.ForRequest(binary),
            CollectionNode.ForRequest(form),
        ]);
        return new ExportSource(tree, [new Yaapic.Domain.Environments.EnvironmentDefinition(Guid.NewGuid(), "Dev", [new KeyValueEntry("k", "v")])], [], "Root");
    }

    [Fact]
    public async Task Export_input_has_the_collection_json_shape()
    {
        await SetUpAsync();
        _runtime.Returns("export", """{ "files": [{ "name": "out.txt", "text": "hi" }] }""");

        var result = Exporter.Export(Source());

        Assert.Equal("{'name':'Root','variables':[{'name':'secret','value':'','enabled':true}],'items':[{'type':'folder','name':'Sub','variables':[{'name':'sv','value':'','enabled':true}],'items':[{'type':'request','name':'raw','method':'POST','url':'https://x.test/a?q=1','headers':[{'name':'H','value':'V','enabled':false}],'body':{'kind':'raw','contentType':'application/xml','text':'<a/>'},'auth':{'kind':'apikey','key':'k','value':'v','in':'query'},'scripts':{'preRequest':{'language':'javascript','source':'p()'},'postResponse':null}}]},{'type':'request','name':'bin','method':'GET','url':'','headers':[],'body':{'kind':'none'},'auth':{'kind':'none'},'scripts':{'preRequest':null,'postResponse':null}},{'type':'request','name':'form','method':'GET','url':'','headers':[],'body':{'kind':'formdata','fields':[{'name':'f','value':'/p','enabled':true,'isFile':true}]},'auth':{'kind':'none'},'scripts':{'preRequest':null,'postResponse':null}},{'type':'request','name':'oauth','method':'GET','url':'','headers':[],'body':{'kind':'none'},'auth':{'kind':'none'},'scripts':{'preRequest':null,'postResponse':null}}],'environments':[{'name':'Dev','variables':[{'name':'k','value':'v','enabled':true}]}],'globals':[],'warnings':[]}".Replace('\'', '"'), LastInput);
        Assert.Equal(
            ["The Binary body of Root/bin is not exported.", "Authentication OAuth2 of Root/oauth is not exported."],
            result.Report.Entries.Select(e => e.Message));
    }

    [Fact]
    public async Task Export_maps_two_files_and_plugin_warnings()
    {
        await SetUpAsync();
        _runtime.Returns("export", """{ "files": [{ "name": "a.txt", "text": "é" }, { "name": "b.txt", "text": "" }], "warnings": ["w"] }""");

        var result = Exporter.Export(Source());

        Assert.Equal(["a.txt", "b.txt"], result.Files.Select(f => f.Path));
        Assert.Equal("é", Encoding.UTF8.GetString(result.Files[0].Content));
        Assert.Contains("Acme: w", result.Report.Entries.Select(e => e.Message));
    }

    [Theory]
    [InlineData("""{ "files": [{ "name": "../a", "text": "" }] }""", "The plugin returned an unsafe file name: ../a.")]
    [InlineData("""{ "files": [{ "name": "d/a", "text": "" }] }""", "The plugin returned an unsafe file name: d/a.")]
    [InlineData("""{ "files": [{ "text": "" }] }""", "The plugin returned an unsafe file name: .")]
    [InlineData("""{ "files": [] }""", "The plugin returned no file.")]
    [InlineData("""{}""", "The plugin returned no file.")]
    [InlineData("""[]""", "The plugin must return an object.")]
    public async Task Export_rejects_bad_output(string result, string reason)
    {
        await SetUpAsync();
        _runtime.Returns("export", result);

        var ex = Assert.Throws<ExportException>(() => Exporter.Export(Source()));
        Assert.Equal($"The plugin {Id} failed: {reason}", ex.Message);
    }

    [Fact]
    public async Task Export_failure_throws_an_export_exception()
    {
        await SetUpAsync();
        _runtime.When("export", new PluginCallResult(PluginCallStatus.TimedOut, null, "slow", [], TimeSpan.Zero));

        var ex = Assert.Throws<ExportException>(() => Exporter.Export(Source()));
        Assert.Equal($"The plugin {Id} failed: slow", ex.Message);
    }
}
