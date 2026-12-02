using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Yaapic.Core.Runner;
using Yaapic.Domain.Http;
using Yaapic.ViewModels.Collections;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Responses;
using Yaapic.ViewModels.Shell;

namespace Yaapic.Infrastructure.Tests.EndToEnd;

/// <summary>
/// GraphQL and SOAP requests end to end: shell view model, real sender, scripts, history, runner, exporters and importers, and
/// the loopback HTTP server. Waits are conditions with a timeout, never a fixed delay.
/// </summary>
public sealed class Milestone7GraphQlSoapEndToEndTests : IDisposable
{
    private readonly LoopbackServer _server = new();
    private readonly ScriptedShellFixture _fx = new();
    private readonly string _inputs = Path.Combine(Path.GetTempPath(), "yaapic-e2e7gs-" + Guid.NewGuid().ToString("N"));

    public Milestone7GraphQlSoapEndToEndTests() => _fx.Dialogs.SaveFileAnswer = true;

    public void Dispose()
    {
        _server.Dispose();
        _fx.Dispose();
        TempWorkspace.Delete(_inputs);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (!Holds(condition))
        {
            try
            {
                await Task.Delay(20, timeout.Token);
            }
            catch (OperationCanceledException) when (!Ct.IsCancellationRequested)
            {
                Assert.Fail("Timed out waiting for: " + what);
            }
        }
    }

    // The history recorder updates its lists from a worker thread; a torn read is retried by the next poll.
    private static bool Holds(Func<bool> condition)
    {
        try
        {
            return condition();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    private static IEnumerable<CollectionNodeViewModel> Flatten(IEnumerable<CollectionNodeViewModel> nodes) =>
        nodes.SelectMany(n => new[] { n }.Concat(Flatten(n.Children)));

    private async Task<ShellViewModel> NewShellAsync()
    {
        _fx.WriteFolder("live", "Live");
        _fx.WriteEnvironment("Dev", ("baseUrl", _server.BaseUrl), ("id", "u-7"));
        var shell = await _fx.NewShellAsync();
        shell.Environments.ActiveEnvironment = shell.Environments.Environments.Single(e => e.Name == "Dev");
        return shell;
    }

    private async Task<RequestEditorViewModel> CreateAsync(ShellViewModel shell, NewRequestChoice choice, string name)
    {
        _fx.Dialogs.PromptAnswers.Enqueue(name);
        var folder = shell.Collections.Roots.First(r => r.IsFolder);
        await shell.Collections.NewRequestOfKindCommand.ExecuteAsync(new NewRequestArgs(folder, choice));
        return shell.Tabs.ActiveTab!;
    }

    private async Task<RequestEditorViewModel> NewGraphQlAsync(ShellViewModel shell, string variables = """{"id":"{{id}}","n":1}""")
    {
        var tab = await CreateAsync(shell, NewRequestChoice.GraphQl, "Users");
        tab.Url = "{{baseUrl}}/graphql";
        tab.GraphQlQuery = "query Q($id: ID!) { user(id: \"{{id}}\") { name } }";
        tab.GraphQlVariables = variables;
        tab.GraphQlOperationName = "Q";
        return tab;
    }

    private static string[] History(ShellViewModel shell) => [.. shell.History.Groups.SelectMany(g => g.Items).Select(i => i.Url)];

    private static string Compact(string json)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            JsonDocument.Parse(json).RootElement.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    [Fact]
    public async Task AGraphQlRequestSendsTheSubstitutedEnvelopeRunsItsTestsAndIsRecorded()
    {
        var shell = await NewShellAsync();
        var tab = await NewGraphQlAsync(shell);
        tab.Scripts.PostResponse.Source = "yaapic.test('echo', () => { yaapic.expect(yaapic.response.json().data.echo.variables.n).to.equal(1); });";

        await tab.SendCommand.ExecuteAsync(null);

        Assert.Equal(ResponseState.Completed, tab.Response.State);
        var data = JsonDocument.Parse(tab.Response.BodyText).RootElement.GetProperty("data");
        Assert.StartsWith("application/json", data.GetProperty("contentType").GetString(), StringComparison.Ordinal);
        var echo = data.GetProperty("echo");
        Assert.Equal("query Q($id: ID!) { user(id: \"u-7\") { name } }", echo.GetProperty("query").GetString());
        Assert.Equal("u-7", echo.GetProperty("variables").GetProperty("id").GetString());
        Assert.Equal("Q", echo.GetProperty("operationName").GetString());
        Assert.Equal(1, tab.Response.Tests.PassedCount);
        Assert.Equal(0, tab.Response.Tests.FailedCount);
        await WaitUntilAsync(() => History(shell).Length == 1, "the send in the history");
        Assert.EndsWith("/graphql", History(shell)[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvalidVariablesFailBeforeAnythingIsSent()
    {
        var shell = await NewShellAsync();
        var tab = await NewGraphQlAsync(shell, "{not json");

        await tab.SendCommand.ExecuteAsync(null);

        Assert.NotEqual(ResponseState.Completed, tab.Response.State);
        Assert.NotNull(tab.GraphQlVariablesError);
        Assert.Empty(_server.Hits);
    }

    [Fact]
    public async Task TheSchemaExplorerLoadsTheFixtureWithoutTouchingTheHistory()
    {
        var shell = await NewShellAsync();
        var tab = await NewGraphQlAsync(shell);

        var schema = tab.GraphQlSchema!;
        await schema.FetchCommand.ExecuteAsync(null);

        Assert.Null(schema.Error);
        Assert.True(schema.HasSchema);
        Assert.Contains(schema.Types, t => t.Name == "User");
        Assert.Equal("Query", Assert.Single(schema.Roots).Name);
        Assert.Single(_server.Hits);

        await tab.SendCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => History(shell).Length >= 1, "the send in the history");
        Assert.Equal(2, _server.Hits.Count);
        Assert.Single(History(shell));
    }

    [Fact]
    public async Task TheRunnerRunsAGraphQlRequest()
    {
        var shell = await NewShellAsync();
        var tab = await NewGraphQlAsync(shell);
        Assert.True(await shell.Tabs.SaveAsync(tab));

        var runner = shell.Runner!;
        runner.Open(shell.Collections.Roots.First(r => r.IsFolder).Node);
        await runner.RunCommand.ExecuteAsync(null);

        var row = Assert.Single(runner.Rows);
        Assert.Equal(RunRequestOutcome.Passed, row.Outcome);
        Assert.Single(_server.Hits);
    }

    [Fact]
    public async Task ASoapFaultShowsTheBannerAndANormalAnswerDoesNot()
    {
        var shell = await NewShellAsync();
        var tab = await CreateAsync(shell, NewRequestChoice.Soap, "Ping");
        tab.Url = "{{baseUrl}}/soap";
        var action = tab.Headers.Rows.Single(r => r.Key == "SOAPAction");

        await tab.SendCommand.ExecuteAsync(null);

        Assert.Equal(ResponseState.Completed, tab.Response.State);
        Assert.Contains("200", tab.Response.StatusText, StringComparison.Ordinal);
        Assert.False(tab.Response.HasSoapFault);

        action.Value = "\"fail\"";
        await tab.SendCommand.ExecuteAsync(null);

        Assert.Contains("500", tab.Response.StatusText, StringComparison.Ordinal);
        Assert.True(tab.Response.HasSoapFault);
        Assert.Contains("Boom", tab.Response.SoapFaultText, StringComparison.Ordinal);
        Assert.Contains("E42", tab.Response.SoapFaultDetail, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("postman", true)]
    [InlineData("insomnia", false)]
    [InlineData("bruno", true)]
    public async Task AGraphQlRequestSurvivesAnExportAndAnImport(string format, bool dropsOperationName)
    {
        var shell = await NewShellAsync();
        var tab = await NewGraphQlAsync(shell);
        Assert.True(await shell.Tabs.SaveAsync(tab));

        var export = shell.CreateExport();
        await export.LoadAsync(null);
        export.SelectedFormat = export.Formats.Single(f => f.Id == format);
        export.SelectedCollection = export.Collections.Single(c => c.Name == "Live");
        await export.ExportCommand.ExecuteAsync(null);
        Assert.Null(export.Error);
        var (name, content) = _fx.Dialogs.SavedFiles[^1];

        var import = shell.CreateImport();
        if (format == "bruno")
        {
            var folder = Path.Combine(_inputs, "bruno");
            using (var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read))
            {
                foreach (var entry in zip.Entries.Where(e => e.Name.Length > 0))
                {
                    var target = Path.GetFullPath(Path.Combine(folder, string.Join('/', entry.FullName.Split('/').Skip(1))));
                    Assert.StartsWith(Path.GetFullPath(folder), target, StringComparison.Ordinal);
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    entry.ExtractToFile(target);
                }
            }

            _fx.Dialogs.PickFolderAnswer = folder;
            await import.ChooseFolderCommand.ExecuteAsync(null);
        }
        else
        {
            var path = Path.Combine(_inputs, name);
            Directory.CreateDirectory(_inputs);
            await File.WriteAllBytesAsync(path, content, Ct);
            _fx.Dialogs.PickFileAnswer = path;
            await import.ChooseFileCommand.ExecuteAsync(null);
        }

        Assert.Null(import.Error);
        await import.ImportCommand.ExecuteAsync(null);
        Assert.True(import.IsDone, import.Error);

        var copy = Flatten(shell.Collections.Roots.Where(r => r.Name != "Live")).Single(n => !n.IsFolder);
        var reopened = ScriptedShellFixture.Open(shell, copy.Id);
        Assert.Equal(BodyKind.GraphQl, reopened.BodyKind);
        Assert.Equal(tab.GraphQlQuery, reopened.GraphQlQuery.Trim());
        Assert.Equal(Compact(tab.GraphQlVariables), Compact(reopened.GraphQlVariables));
        Assert.Equal(dropsOperationName ? "" : "Q", reopened.GraphQlOperationName);
    }
}
