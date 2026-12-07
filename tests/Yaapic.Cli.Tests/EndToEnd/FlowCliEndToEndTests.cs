using System.Security.Cryptography;
using Yaapic.Infrastructure.Tests.EndToEnd;
using static Yaapic.Infrastructure.Tests.EndToEnd.FlowSamples;

namespace Yaapic.Cli.Tests.EndToEnd;

/// <summary><c>yaapic-cli flow</c> end to end on a workspace written through the file stores; every run must leave the workspace untouched.</summary>
public sealed class FlowCliEndToEndTests : IDisposable
{
    private readonly LoopbackServer _server = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "yaapic-cli-flow-e2e-" + Guid.NewGuid().ToString("N"));
    private readonly string _out = Path.Combine(Path.GetTempPath(), "yaapic-cli-flow-e2e-out-" + Guid.NewGuid().ToString("N"));
    private readonly Writer _writer;

    public FlowCliEndToEndTests()
    {
        Directory.CreateDirectory(_root);
        _writer = new Writer(_root);
    }

    public void Dispose()
    {
        _server.Dispose();
        TempWorkspace.Delete(_root);
        TempWorkspace.Delete(_out);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Snapshot() => string.Join(
        "\n",
        Directory.EnumerateFileSystemEntries(_root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(p =>
            Path.GetRelativePath(_root, p) + (File.Exists(p) ? ":" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))) : "")));

    private async Task<(int Code, string Out, string Err)> RunAsync(string flow)
    {
        var before = Snapshot();
        var o = new StringWriter();
        var e = new StringWriter();
        var code = await CliProgram.RunAsync(["flow", _root, "--flow", flow], o, e, new Dictionary<string, string?>(), Ct, _out);
        Assert.Equal(before, Snapshot());
        return (code, o.ToString().ReplaceLineEndings("\n"), e.ToString().ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task AFlowPassingItsAssertExits0AndAFailingOneExits1()
    {
        var login = await _writer.RequestAsync(LoginRequest(_server.BaseUrl), Ct);
        var use = await _writer.RequestAsync(UseTokenRequest(_server.BaseUrl), Ct);
        await _writer.FlowAsync(LoginAndUse("Good", login, use), Ct);
        await _writer.FlowAsync(LoginAndUse("Bad", login, use, "Bearer nope"), Ct);

        var (code, o, _) = await RunAsync("Good");
        Assert.Equal(0, code);
        Assert.Matches(@"PASS +\d+\. Header \(assert\)", o);
        Assert.Contains("/echo", _server.Hits);

        (code, o, _) = await RunAsync("Bad");
        Assert.Equal(1, code);
        Assert.Contains("FAIL", o, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASubFlowRunsThroughTheCliAndExits3OnceItIsDeleted()
    {
        var login = await _writer.RequestAsync(LoginRequest(_server.BaseUrl, "tok-{{user}}"), Ct);
        var use = await _writer.RequestAsync(UseTokenRequest(_server.BaseUrl, "authToken"), Ct);
        var sub = LoginSubFlow(login);
        await _writer.FlowAsync(sub, Ct);
        await _writer.FlowAsync(Caller(sub.Id, use), Ct);

        var (code, o, _) = await RunAsync("Caller");
        Assert.Equal(0, code);
        Assert.Contains("(flow: Login)", o, StringComparison.Ordinal);
        Assert.Equal(["/graphql", "/echo"], _server.Hits);

        await _writer.DeleteFlowAsync(sub.Id, Ct);
        var hits = _server.Hits.Count;
        (code, _, var e) = await RunAsync("Caller");
        Assert.Equal(3, code);
        Assert.Contains("error:", e, StringComparison.Ordinal);
        Assert.Equal(hits, _server.Hits.Count);
    }
}
