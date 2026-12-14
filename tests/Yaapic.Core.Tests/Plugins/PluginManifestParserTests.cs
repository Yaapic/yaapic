using Yaapic.Core.Import;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Core.Plugins.Permissions;
using Yaapic.Core.Updates;
using Yaapic.Domain.Scripting;

namespace Yaapic.Core.Tests.Plugins;

public class PluginManifestParserTests
{
    // YAML is a superset of JSON: the manifests below are written as JSON and read by a JSON-backed reader.
    private sealed class JsonYaml : IYamlTreeReader
    {
        public DataNode Parse(string yaml) =>
            yaml.StartsWith("BAD", StringComparison.Ordinal) ? throw new FormatException("line 3, column 4") : DataNodeJson.Parse(yaml);
    }

    private const string Full = """
        {
          "apiVersion": 1, "id": "com.example.acme", "name": "ACME tools", "version": "1.2.0", "publisher": "Example Ltd",
          "description": "Tools.", "homepage": "https://example.com/acme", "license": "MIT",
          "engines": { "yaapic": ">=0.6.0 <1.0.0" },
          "runtime": { "language": "javascript", "entry": "main.js" },
          "permissions": { "network": ["auth.example.com", "*.api.example.com"] },
          "contributes": {
            "codeGenerators": [{ "id": "httpie", "name": "HTTPie", "editorLanguage": "shell", "function": "generateHttpie" }],
            "importers": [{ "id": "acme", "name": "ACME collection", "sniff": "sniffAcme", "function": "importAcme" }],
            "exporters": [{ "id": "acme", "name": "ACME collection", "fileExtension": ".acme.json", "requiresCollection": true, "function": "exportAcme" }],
            "authMethods": [{ "id": "hmac", "name": "ACME HMAC", "function": "signAcme", "fields": [
              { "name": "keyId", "label": "Key id", "kind": "text" },
              { "name": "secret", "label": "Secret", "kind": "secret" },
              { "name": "algorithm", "label": "Algorithm", "kind": "choice", "choices": ["sha256", "sha512"], "default": "sha256" }
            ] }],
            "snippets": [{ "prefix": "acmesig", "name": "Check", "phase": "postResponse", "javascript": "a()", "lua": "b()" }]
          }
        }
        """;

    private static PluginManifestResult Parse(string text) => new PluginManifestParser(new JsonYaml()).Parse(text);

    private static PluginManifestResult ParseModified(string from, string to) => Parse(Full.Replace(from, to, StringComparison.Ordinal));

    private static PluginManifestResult Minimal(string extra = "") =>
        Parse("""{"apiVersion":1,"id":"com.example.a","name":"A","version":"1.0.0","publisher":"P","engines":{"yaapic":">=0.6.0"}""" + extra + "}");

    [Fact]
    public void Full_manifest_parses_every_field()
    {
        var r = Parse(Full);

        Assert.Empty(r.Errors);
        Assert.Empty(r.Warnings);
        var m = r.Manifest!;
        Assert.Equal(1, m.ApiVersion);
        Assert.Equal("com.example.acme", m.Id);
        Assert.Equal("ACME tools", m.Name);
        Assert.Equal(AppVersion.Parse("1.2.0"), m.Version);
        Assert.Equal("Example Ltd", m.Publisher);
        Assert.Equal("Tools.", m.Description);
        Assert.Equal("https://example.com/acme", m.Homepage);
        Assert.Equal("MIT", m.License);
        Assert.Equal(">=0.6.0 <1.0.0", m.YaapicRange.ToString());
        Assert.Equal(new PluginRuntimeSpec(ScriptLanguage.JavaScript, "main.js"), m.Runtime);
        Assert.Equal(["auth.example.com", "*.api.example.com"], m.Network.Select(n => n.Text));
        Assert.Equal(new CodeGeneratorContribution("httpie", "HTTPie", "shell", "generateHttpie"), m.Contributes.CodeGenerators.Single());
        Assert.Equal(new ImporterContribution("acme", "ACME collection", "sniffAcme", "importAcme"), m.Contributes.Importers.Single());
        Assert.Equal(new ExporterContribution("acme", "ACME collection", ".acme.json", true, "exportAcme"), m.Contributes.Exporters.Single());
        var auth = m.Contributes.AuthMethods.Single();
        Assert.Equal(("hmac", "ACME HMAC", "signAcme"), (auth.Id, auth.Name, auth.Function));
        Assert.Equal([PluginFieldKind.Text, PluginFieldKind.Secret, PluginFieldKind.Choice], auth.Fields.Select(f => f.Kind));
        Assert.Equal(["sha256", "sha512"], auth.Fields[2].Choices);
        Assert.Equal("sha256", auth.Fields[2].Default);
        Assert.Equal(new SnippetContribution("acmesig", "Check", "postResponse", "a()", "b()"), m.Contributes.Snippets.Single());
        Assert.True(m.Contributes.HasScripted);
    }

    [Fact]
    public void Snippet_only_manifest_needs_no_runtime()
    {
        var r = Minimal(""","contributes":{"snippets":[{"prefix":"ab","name":"n","lua":"x"}]}""");

        Assert.Empty(r.Errors);
        Assert.Equal("any", r.Manifest!.Contributes.Snippets[0].Phase);
        Assert.Null(r.Manifest.Runtime);
        Assert.False(r.Manifest.Contributes.HasScripted);
    }

    [Fact]
    public void GlobalId_joins_plugin_and_contribution() =>
        Assert.Equal("plugin:com.example.acme/httpie", PluginManifest.GlobalId("com.example.acme", "httpie"));

    [Fact]
    public void Null_text_throws() =>
        Assert.Throws<ArgumentNullException>(() => new PluginManifestParser(new JsonYaml()).Parse(null!));

    [Fact]
    public void Too_large_and_invalid_yaml_are_reported()
    {
        var big = Parse(new string(' ', 65 * 1024));
        Assert.Equal("plugin.yaml is larger than 64 KiB.", Assert.Single(big.Errors));

        var bad = Parse("BAD");
        Assert.Equal("plugin.yaml is not valid YAML: line 3, column 4", Assert.Single(bad.Errors));
        Assert.Null(bad.Manifest);
    }

    [Fact]
    public void Root_must_be_a_mapping() =>
        Assert.Equal("plugin.yaml must be a mapping.", Assert.Single(Parse("[]").Errors));

    [Fact]
    public void Other_api_version_is_incompatible()
    {
        var r = ParseModified("\"apiVersion\": 1", "\"apiVersion\": 2");

        Assert.True(r.IsIncompatible);
        Assert.Null(r.Manifest);
        Assert.Equal("This plugin needs plugin API version 2; this Yaapic supports 1.", Assert.Single(r.Errors));
    }

    [Theory]
    [InlineData("apiVersion")]
    [InlineData("id")]
    [InlineData("name")]
    [InlineData("version")]
    [InlineData("publisher")]
    public void Missing_required_keys(string key)
    {
        var json = DataNodeJson.Parse(Full);
        var kept = json.Members.Where(m => m.Key != key).ToList();
        var r = Parse(DataNodeJson.Write(DataNode.Object(kept)));

        Assert.Contains($"Missing {key}.", r.Errors);
        Assert.Null(r.Manifest);
        Assert.False(r.IsIncompatible);
    }

    [Fact]
    public void Missing_engines_range()
    {
        Assert.Contains("Missing engines.yaapic.", ParseModified("\"engines\": { \"yaapic\": \">=0.6.0 <1.0.0\" },", "").Errors);
        Assert.Contains("Missing engines.yaapic.", ParseModified(">=0.6.0 <1.0.0", "").Errors);
    }

    [Theory]
    [InlineData("com.example.acme", true)]
    [InlineData("a-b.c1", true)]
    [InlineData("acme", false)]
    [InlineData("Com.Example", false)]
    [InlineData("com..example", false)]
    [InlineData("com.-example", false)]
    [InlineData("a.", false)]
    public void Id_pattern(string id, bool valid)
    {
        var r = ParseModified("com.example.acme", id);

        Assert.Equal(valid, !r.Errors.Any(e => e.StartsWith("id ", StringComparison.Ordinal)));
    }

    [Fact]
    public void Id_length_is_limited() =>
        Assert.Contains(ParseModified("com.example.acme", "a." + new string('b', 99)).Errors, e => e.StartsWith("id must be", StringComparison.Ordinal));

    [Fact]
    public void Name_description_and_license_lengths()
    {
        Assert.Contains("name must be 1 to 60 characters.", ParseModified("ACME tools", new string('x', 61)).Errors);
        Assert.Contains("description must be 0 to 300 characters.", ParseModified("Tools.", new string('x', 301)).Errors);
        Assert.Contains("license must be 0 to 60 characters.", ParseModified("MIT", new string('x', 61)).Errors);
    }

    [Fact]
    public void Version_and_range_must_parse()
    {
        Assert.Contains("version is not a valid version: 1.x.", ParseModified("1.2.0", "1.x").Errors);
        Assert.Contains(ParseModified(">=0.6.0 <1.0.0", "~1").Errors, e => e.StartsWith("engines.yaapic is not a valid version range:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("http://example.com/acme")]
    [InlineData("/acme")]
    [InlineData("example.com")]
    public void Homepage_must_be_absolute_https(string homepage) =>
        Assert.Contains("homepage must be an absolute https URL.", ParseModified("https://example.com/acme", homepage).Errors);

    [Fact]
    public void Runtime_is_required_for_scripted_contributions()
    {
        var json = DataNodeJson.Parse(Full);
        var r = Parse(DataNodeJson.Write(DataNode.Object(json.Members.Where(m => m.Key != "runtime").ToList())));

        Assert.Contains("runtime is required for code generators, importers, exporters and authentication methods.", r.Errors);
    }

    [Fact]
    public void Runtime_is_forbidden_without_scripted_contributions() =>
        Assert.Contains(
            "runtime is not allowed when the plugin has no code generator, importer, exporter or authentication method.",
            Minimal(""","runtime":{"language":"lua","entry":"main.lua"}""").Errors);

    [Fact]
    public void Runtime_language_kind_and_entry()
    {
        Assert.Contains("runtime.language must be javascript or lua.", ParseModified("\"language\": \"javascript\"", "\"language\": \"ruby\"").Errors);
        Assert.Contains("Process plugins are not supported in this version of Yaapic.", ParseModified("\"entry\": \"main.js\"", "\"entry\": \"main.js\", \"kind\": \"process\"").Errors);
        Assert.Contains("runtime.entry must be a relative path ending in .lua.", ParseModified("\"javascript\", \"entry\": \"main.js\"", "\"lua\", \"entry\": \"main.js\"").Errors);
        Assert.Empty(ParseModified("\"javascript\", \"entry\": \"main.js\"", "\"lua\", \"entry\": \"src/main.lua\"").Errors);
    }

    [Theory]
    [InlineData("../main.js")]
    [InlineData("/main.js")]
    [InlineData("C:/main.js")]
    [InlineData("a//main.js")]
    [InlineData("main.txt")]
    public void Runtime_entry_must_be_a_relative_script(string entry) =>
        Assert.Contains("runtime.entry must be a relative path ending in .js.", ParseModified("main.js", entry).Errors);

    [Fact]
    public void Contribution_ids_and_functions()
    {
        Assert.Contains(ParseModified("\"id\": \"httpie\"", "\"id\": \"Bad_Id\"").Errors, e => e.StartsWith("contributes.codeGenerators[0].id must be", StringComparison.Ordinal));
        Assert.Contains("contributes.codeGenerators[0].function must be a valid function name.", ParseModified("generateHttpie", "1bad").Errors);
        Assert.Contains("contributes.importers[0].sniff must be a valid function name.", ParseModified("sniffAcme", "a-b").Errors);
        Assert.Contains("Missing contributes.codeGenerators[0].name.", ParseModified("\"name\": \"HTTPie\", ", "").Errors);
    }

    [Fact]
    public void Contribution_ids_are_unique_per_kind()
    {
        var two = """{"id":"a","name":"n","editorLanguage":"x","function":"f"},{"id":"a","name":"n","editorLanguage":"x","function":"f"}""";
        var r = Minimal($$""","runtime":{"language":"lua","entry":"m.lua"},"contributes":{"codeGenerators":[{{two}}]}""");

        Assert.Contains("contributes.codeGenerators[1].id repeats the id a.", r.Errors);
    }

    [Fact]
    public void Counts_are_limited()
    {
        var gens = string.Join(',', Enumerable.Range(0, 21).Select(i => $$"""{"id":"g{{i}}","name":"n","editorLanguage":"x","function":"f"}"""));
        var snippets = string.Join(',', Enumerable.Range(0, 101).Select(i => $$"""{"prefix":"p{{i}}","name":"n","lua":"x"}"""));

        Assert.Contains("contributes.codeGenerators has more than 20 entries.",
            Minimal($$""","runtime":{"language":"lua","entry":"m.lua"},"contributes":{"codeGenerators":[{{gens}}]}""").Errors);
        Assert.Contains("contributes.snippets has more than 100 entries.", Minimal($$""","contributes":{"snippets":[{{snippets}}]}""").Errors);
    }

    [Fact]
    public void Auth_fields_are_validated()
    {
        string Fields(string f) =>
            $$""","runtime":{"language":"lua","entry":"m.lua"},"contributes":{"authMethods":[{"id":"a","name":"n","function":"f","fields":[{{f}}]}]}""";
        var path = "contributes.authMethods[0].fields[";

        Assert.Contains(path + "0].name must be unique, start with a letter and use only letters, digits and underscores (40 characters at most).",
            Minimal(Fields("""{"name":"1x","label":"L"}""")).Errors);
        Assert.Contains(path + "1].name must be unique, start with a letter and use only letters, digits and underscores (40 characters at most).",
            Minimal(Fields("""{"name":"x","label":"L"},{"name":"x","label":"L"}""")).Errors);
        Assert.Contains(path + "0].kind must be text, secret, multiline or choice.", Minimal(Fields("""{"name":"x","label":"L","kind":"number"}""")).Errors);
        Assert.Contains(path + "0].choices needs 1 to 20 choices.", Minimal(Fields("""{"name":"x","label":"L","kind":"choice"}""")).Errors);
        Assert.Contains(path + "0].choices needs 1 to 20 choices.",
            Minimal(Fields("""{"name":"x","label":"L","kind":"choice","choices":[""" + string.Join(',', Enumerable.Range(0, 21).Select(i => $"\"c{i}\"")) + "]}")).Errors);
        Assert.Contains(path + "0].default must be one of the choices.",
            Minimal(Fields("""{"name":"x","label":"L","kind":"choice","choices":["a"],"default":"b"}""")).Errors);
        Assert.Contains("Missing " + path + "0].label.", Minimal(Fields("""{"name":"x"}""")).Errors);

        var many = string.Join(',', Enumerable.Range(0, 21).Select(i => $$"""{"name":"f{{i}}","label":"L"}"""));
        Assert.Contains("contributes.authMethods[0].fields has more than 20 entries.", Minimal(Fields(many)).Errors);
    }

    [Fact]
    public void Snippets_are_validated()
    {
        string Snippet(string s) => $$""","contributes":{"snippets":[{{s}}]}""";

        Assert.Contains(Minimal(Snippet("""{"prefix":"A","name":"n","lua":"x"}""")).Errors, e => e.StartsWith("contributes.snippets[0].prefix must be 2 to 30", StringComparison.Ordinal));
        Assert.Contains("Missing contributes.snippets[0].name.", Minimal(Snippet("""{"prefix":"ab","lua":"x"}""")).Errors);
        Assert.Contains("contributes.snippets[0].phase must be any, preRequest or postResponse.", Minimal(Snippet("""{"prefix":"ab","name":"n","phase":"x","lua":"x"}""")).Errors);
        Assert.Contains("contributes.snippets[0] needs javascript or lua code.", Minimal(Snippet("""{"prefix":"ab","name":"n"}""")).Errors);
    }

    [Fact]
    public void Exporter_extension_must_start_with_a_dot() =>
        Assert.Contains("contributes.exporters[0].fileExtension must start with a dot.", ParseModified(".acme.json", "acme.json").Errors);

    [Fact]
    public void Network_patterns_use_host_pattern_errors_and_a_limit()
    {
        Assert.Contains("A host pattern cannot be empty or '*'.", ParseModified("auth.example.com", "*").Errors);
        var many = string.Join(',', Enumerable.Range(0, 21).Select(i => $"\"h{i}.example.com\""));
        Assert.Contains("permissions.network has more than 20 entries.", Minimal($$""","permissions":{"network":[{{many}}]}""").Errors);
    }

    [Fact]
    public void Unknown_permission_is_an_error() =>
        Assert.Contains("Unknown permission: files.", Minimal(""","permissions":{"files":["x"]}""").Errors);

    [Fact]
    public void Unknown_keys_are_warnings_only()
    {
        var r = Minimal(""","future":1,"engines2":2""");
        var withNested = ParseModified("\"function\": \"generateHttpie\"", "\"function\": \"generateHttpie\", \"extra\": 1");

        Assert.Empty(r.Errors);
        Assert.NotNull(r.Manifest);
        Assert.Equal(["Unknown key future is ignored.", "Unknown key engines2 is ignored."], r.Warnings);
        Assert.NotNull(withNested.Manifest);
        Assert.Equal("Unknown key contributes.codeGenerators[0].extra is ignored.", Assert.Single(withNested.Warnings));
    }

    [Fact]
    public void Several_errors_are_all_reported()
    {
        var r = Parse("""{"apiVersion":1,"id":"X","name":"","version":"x","publisher":"P","engines":{"yaapic":"1"}}""");

        Assert.Equal(4, r.Errors.Count);
        Assert.Null(r.Manifest);
    }
}
