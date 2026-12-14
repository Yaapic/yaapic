using System.Text;
using Yaapic.Core.CodeGeneration;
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
using Yaapic.Domain.Http;
using Yaapic.TestDoubles;

namespace Yaapic.Core.Tests.Plugins;

public class PluginCodeGeneratorTests
{
    private sealed class JsonYaml : IYamlTreeReader
    {
        public DataNode Parse(string yaml) => DataNodeJson.Parse(yaml);
    }

    private const string Id = "com.example.acme";

    private readonly FakePluginRuntime _runtime = new();

    private async Task<ICodeGenerator> GeneratorAsync(string language = "plaintext")
    {
        var manifest = $$"""
            { "apiVersion": 1, "id": "{{Id}}", "name": "Acme", "version": "1.0.0", "publisher": "P",
              "engines": { "yaapic": ">=0.1.0" },
              "runtime": { "language": "javascript", "entry": "main.js" },
              "contributes": { "codeGenerators": [{ "id": "g", "name": "Gen", "editorLanguage": "{{language}}", "function": "generate" }] } }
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
        var contributions = new PluginContributions(catalog, runner);
        await catalog.ReloadAsync(CancellationToken.None);
        var registry = new CodeGeneratorRegistry([new CurlCodeGenerator()], contributions);
        Assert.Equal(["curl", $"plugin:{Id}/g"], registry.All.Select(g => g.Id));
        return registry.All[1];
    }

    private static CodeRequest Request(CodeBody body, string? note = null) =>
        new("POST", "https://x.test/a?b=\"1\"", [new KeyValueEntry("X-A", "1")], body, note);

    private string LastInput => _runtime.Calls[^1].InputJson;

    [Fact]
    public async Task Id_name_and_language_come_from_the_manifest()
    {
        var generator = await GeneratorAsync("python");

        Assert.Equal($"plugin:{Id}/g", generator.Id);
        Assert.Equal("Gen (Acme)", generator.DisplayName);
        Assert.Equal("python", generator.EditorLanguage);
    }

    [Fact]
    public async Task A_string_result_gets_a_trailing_newline_only_when_missing()
    {
        var generator = await GeneratorAsync();

        _runtime.Returns("generate", "\"code\"");
        Assert.Equal("code\n", generator.Generate(Request(new CodeBody.None())));
        _runtime.Returns("generate", "\"code\\n\"");
        Assert.Equal("code\n", generator.Generate(Request(new CodeBody.None())));
    }

    [Fact]
    public async Task The_input_json_has_the_documented_shape_for_each_body_kind()
    {
        var generator = await GeneratorAsync();
        _runtime.Returns("generate", "\"\"");
        const string head = """{"method":"POST","url":"https://x.test/a?b=\"1\"","headers":[{"name":"X-A","value":"1"}],"body":""";

        generator.Generate(Request(new CodeBody.None()));
        Assert.Equal(head + """{"kind":"none"},"authNote":null}""", LastInput);

        generator.Generate(Request(new CodeBody.Text("hi", "text/plain"), "note"));
        Assert.Equal(head + """{"kind":"text","contentType":"text/plain","text":"hi"},"authNote":"note"}""", LastInput);

        generator.Generate(Request(new CodeBody.Form([new KeyValueEntry("k", "v")])));
        Assert.Equal(head + """{"kind":"form","fields":[{"name":"k","value":"v"}]},"authNote":null}""", LastInput);

        generator.Generate(Request(new CodeBody.Multipart([new CodePart("a", "1", null), new CodePart("f", null, "/p")])));
        Assert.Equal(head + """{"kind":"multipart","parts":[{"name":"a","value":"1","filePath":null},{"name":"f","value":null,"filePath":"/p"}]},"authNote":null}""", LastInput);

        generator.Generate(Request(new CodeBody.File("/p", null)));
        Assert.Equal(head + """{"kind":"file","path":"/p","contentType":null},"authNote":null}""", LastInput);
    }

    [Theory]
    [InlineData("shell", "#")]
    [InlineData("powershell", "#")]
    [InlineData("python", "#")]
    [InlineData("ruby", "#")]
    [InlineData("yaml", "#")]
    [InlineData("go", "//")]
    public async Task A_non_string_result_gives_a_comment_block_with_the_language_marker(string language, string marker)
    {
        var generator = await GeneratorAsync(language);
        _runtime.Returns("generate", "42");

        Assert.Equal($"{marker} The plugin {Id} failed: The plugin must return a string.\n", generator.Generate(Request(new CodeBody.None())));
    }

    [Fact]
    public async Task A_failure_gives_a_comment_block_and_never_throws()
    {
        var generator = await GeneratorAsync("go");
        _runtime.When("generate", new PluginCallResult(PluginCallStatus.Failed, null, "boom\nline2", [], TimeSpan.Zero));

        Assert.Equal($"// The plugin {Id} failed: boom line2\n", generator.Generate(Request(new CodeBody.None())));
    }
}
