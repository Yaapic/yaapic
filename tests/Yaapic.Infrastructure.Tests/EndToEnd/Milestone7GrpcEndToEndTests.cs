using System.Net;
using System.Text.Json.Nodes;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Yaapic.Core.Realtime;
using Yaapic.Domain.Http;
using Yaapic.Infrastructure.Tests.EndToEnd.Lab;
using Yaapic.ViewModels.Collections;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Shell;

namespace Yaapic.Infrastructure.Tests.EndToEnd;

/// <summary>
/// gRPC requests end to end: shell view model, the real Grpc.Net.Client invoker, reflection and <c>.proto</c> loading, real files, and an
/// in-process Kestrel h2c server (with reflection) on a free loopback port. Everything waits on conditions with a timeout, never on a fixed delay.
/// </summary>
public sealed class Milestone7GrpcEndToEndTests : IAsyncLifetime
{
    private const string Token = "tok-grpc";
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(10);

    private readonly int _port = TestPorts.Next();
    private readonly ScriptedShellFixture _fx = new();
    private WebApplication _server = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, _port, o => o.Protocols = HttpProtocols.Http2));
        builder.Logging.ClearProviders();
        builder.Services.AddGrpc();
        builder.Services.AddGrpcReflection();
        _server = builder.Build();
        _server.MapGrpcService<LabService>();
        _server.MapGrpcReflectionService();
        await _server.StartAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync();
        _fx.Dispose();
    }

    private static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(Budget);
        while (!Safe(condition))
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

    // The log is mutated by the session threads; a torn read is retried by the next poll.
    private static bool Safe(Func<bool> condition)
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

    private static MessageRowViewModel[] Rows(ProtocolSessionViewModel session)
    {
        for (var i = 0; ; i++)
        {
            try
            {
                return [.. session.Log.Rows.Where(r => r is not null)]; // a torn read can yield null slots
            }
            catch (Exception ex) when (i < 20 && ex is InvalidOperationException or ArgumentException)
            {
                // Concurrent change, read again.
            }
        }
    }

    private static MessageRowViewModel[] Received(ProtocolSessionViewModel session) =>
        [.. Rows(session).Where(r => r.Direction == MessageDirection.Received)];

    private static Task WaitFinishedAsync(GrpcSessionViewModel session) =>
        WaitUntilAsync(() => !session.IsActive && session.StatusText.Length > 0, "the final status");

    private async Task<(RequestEditorViewModel Tab, GrpcSessionViewModel Session, ShellViewModel Shell)> NewAsync(bool bearer = true)
    {
        _fx.WriteFolder("live", "Live");
        _fx.WriteEnvironment("Dev", ("token", Token));
        var shell = await _fx.NewShellAsync();
        shell.Environments.ActiveEnvironment = shell.Environments.Environments.Single(e => e.Name == "Dev");
        _fx.Dialogs.PromptAnswers.Enqueue("Lab");
        var folder = shell.Collections.Roots.First(r => r.IsFolder);
        await shell.Collections.NewRequestOfKindCommand.ExecuteAsync(new NewRequestArgs(folder, NewRequestChoice.Grpc));
        var tab = shell.Tabs.ActiveTab!;
        tab.Url = $"http://127.0.0.1:{_port}";
        if (bearer)
        {
            tab.Auth.Kind = AuthKind.Bearer;
            tab.Auth.Token = "{{token}}";
        }

        return (tab, Assert.IsType<GrpcSessionViewModel>(tab.Session), shell);
    }

    private static async Task SelectAsync(GrpcSessionViewModel session, string method)
    {
        await session.LoadSchemaCommand.ExecuteAsync(null);
        Assert.Equal("", session.SchemaError);
        session.SelectedService = "lab.Lab";
        session.SelectedMethod = session.Methods.Single(m => m.Method.Name == method);
    }

    private static string Request(string text) =>
        new JsonObject { ["text"] = text, ["color"] = "GREEN" }.ToJsonString();

    [Fact]
    public async Task ReflectionLoadsTheSchemaAndAnEditedExampleIsEchoedWithTheStatusAndTrailers()
    {
        var (tab, session, shell) = await NewAsync();
        await SelectAsync(session, "Echo");

        session.Message = "";
        session.ExampleCommand.Execute(null);
        var message = JsonNode.Parse(session.Message)!.AsObject();
        message["text"] = "hello";
        message["inner"] = new JsonObject { ["label"] = "in", ["numbers"] = new JsonArray(1, 2, 3) };
        message["tags"] = new JsonArray("x", "y");
        message["scores"] = new JsonObject { ["a"] = 1, ["b"] = 2 };
        message["color"] = "GREEN";
        message["at"] = "2024-01-02T03:04:05Z";
        message["nickname"] = "nick";
        session.Message = message.ToJsonString();
        Assert.True(await shell.Tabs.SaveAsync(tab));

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitFinishedAsync(session);

        Assert.Equal("OK (0)", session.StatusText);
        Assert.True(JsonNode.DeepEquals(message, JsonNode.Parse(session.ResponseJson)), session.ResponseJson);
        Assert.Contains(session.Trailers, t => t.Key == "x-served-by" && t.Value == "lab");

        // A default message comes back with every default emitted.
        session.Message = "{}";
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => !session.IsActive && session.ResponseJson.Contains("\"tags\"", StringComparison.Ordinal), "the default echo");
        var defaults = JsonNode.Parse(session.ResponseJson)!.AsObject();
        Assert.Equal("", (string?)defaults["text"]);
        Assert.NotNull(defaults["tags"]);
        Assert.NotNull(defaults["scores"]);
        Assert.Equal("COLOR_UNSPECIFIED", (string?)defaults["color"]);
    }

    [Fact]
    public async Task ProtoFilesSavedAsARelativePathLoadTheSameSchemaAndTheRequestFileHasTheGrpcSection()
    {
        Directory.CreateDirectory(_fx.PathOf("protos"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "EndToEnd", "lab.proto"), _fx.PathOf("protos", "lab.proto"));
        var (tab, session, shell) = await NewAsync();
        session.Source = GrpcSchemaSource.Files;
        session.ProtoFiles.Add("protos/lab.proto");
        await SelectAsync(session, "Echo");
        session.Message = Request("from-files");
        Assert.True(await shell.Tabs.SaveAsync(tab));

        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitFinishedAsync(session);

        Assert.Equal("OK (0)", session.StatusText);
        Assert.Equal("from-files", (string?)JsonNode.Parse(session.ResponseJson)!["text"]);

        var file = await File.ReadAllTextAsync(Directory.GetFiles(_fx.PathOf("requests"), "*.request.yaml", SearchOption.AllDirectories).Single(), Ct);
        Assert.Contains("protocol: grpc", file, StringComparison.Ordinal);
        Assert.Contains("grpc:", file, StringComparison.Ordinal);
        Assert.Contains("protos/lab.proto", file, StringComparison.Ordinal);
        Assert.Contains("lab.Lab/Echo", file, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheBearerTokenFromAVariableReachesTheServerAndItsAbsenceIsUnauthenticated()
    {
        var (_, session, _) = await NewAsync();
        await SelectAsync(session, "Echo");
        session.Message = Request("hi");
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitFinishedAsync(session);
        Assert.Equal("OK (0)", session.StatusText);

        var (_, anonymous, _) = await NewAsync(bearer: false);
        await SelectAsync(anonymous, "Echo");
        anonymous.Message = Request("hi");
        await anonymous.PrimaryCommand.ExecuteAsync(null);
        await WaitFinishedAsync(anonymous);
        Assert.Equal("UNAUTHENTICATED (16)", anonymous.StatusText);
    }

    [Fact]
    public async Task ServerStreamingFillsTheLogAndClientStreamingSumsWhatWasSent()
    {
        var (_, session, _) = await NewAsync();
        await SelectAsync(session, "Count");
        session.Message = "{\"value\":4}";
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitFinishedAsync(session);

        Assert.Equal("OK (0)", session.StatusText);
        var received = Received(session);
        Assert.Equal(4, received.Length);
        Assert.Equal(["#1", "#2", "#3", "#4"], received.Select(r => r.Label));
        Assert.Equal(4, (int?)JsonNode.Parse(received[3].Message.Text!)!["value"]);

        session.SelectedMethod = session.Methods.Single(m => m.Method.Name == "Sum");
        session.Message = "";
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => session.CanSend, "the request stream");
        foreach (var value in new[] { 10, 20, 30 })
        {
            session.Message = "{\"value\":" + value + "}";
            await session.SendCommand.ExecuteAsync(null);
            Assert.Equal("", session.ComposerError);
        }

        await session.EndStreamCommand.ExecuteAsync(null);
        await WaitFinishedAsync(session);
        Assert.Equal("OK (0)", session.StatusText);
        Assert.Equal(60, (int?)JsonNode.Parse(session.ResponseJson)!["total"]);
    }

    [Fact]
    public async Task BidiInterleavesSendsAndReceives()
    {
        var (_, session, _) = await NewAsync();
        await SelectAsync(session, "Chat");
        session.Message = "";
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => session.CanSend, "the request stream");

        foreach (var (word, index) in new[] { "one", "two", "three" }.Select((w, i) => (w, i + 1)))
        {
            session.Message = Request(word);
            await session.SendCommand.ExecuteAsync(null);
            await WaitUntilAsync(
                () => Received(session).Length == index && Received(session)[^1].Message.Text!.Contains(word, StringComparison.Ordinal),
                "the reply to " + word);
        }

        await session.EndStreamCommand.ExecuteAsync(null);
        await WaitFinishedAsync(session);
        Assert.Equal("OK (0)", session.StatusText);
        Assert.Equal(3, Rows(session).Count(r => r.Direction == MessageDirection.Sent));
    }

    [Fact]
    public async Task ADeadlineGivesDeadlineExceeded()
    {
        var (tab, session, _) = await NewAsync();
        await SelectAsync(session, "Slow");
        session.Message = Request("zzz");
        tab.TimeoutSeconds = 1;
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitFinishedAsync(session);
        Assert.Equal("DEADLINE_EXCEEDED (4)", session.StatusText);
    }

    [Fact]
    public async Task CancelGivesCancelled()
    {
        var (tab, session, _) = await NewAsync();
        await SelectAsync(session, "Slow");
        session.Message = Request("zzz");
        tab.TimeoutSeconds = 0;
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => session.IsActive, "the running call");
        await session.PrimaryCommand.ExecuteAsync(null);
        await WaitFinishedAsync(session);
        Assert.Equal("CANCELLED (1)", session.StatusText);
    }

    private sealed class LabService : Lab.Lab.LabBase
    {
        public override async Task<Note> Echo(Note request, ServerCallContext context)
        {
            if (context.RequestHeaders.GetValue("authorization") != "Bearer " + Token)
            {
                throw new RpcException(new Status(StatusCode.Unauthenticated, "token required"));
            }

            await context.WriteResponseHeadersAsync([new("x-reply", "yes")]);
            context.ResponseTrailers.Add("x-served-by", "lab");
            return request;
        }

        public override async Task Count(Number request, IServerStreamWriter<Number> responseStream, ServerCallContext context)
        {
            for (var i = 1; i <= request.Value; i++)
            {
                await responseStream.WriteAsync(new Number { Value = i });
            }
        }

        public override async Task<Total> Sum(IAsyncStreamReader<Number> requestStream, ServerCallContext context)
        {
            var total = 0;
            await foreach (var n in requestStream.ReadAllAsync())
            {
                total += n.Value;
            }

            return new Total { Total_ = total };
        }

        public override async Task Chat(IAsyncStreamReader<Note> requestStream, IServerStreamWriter<Note> responseStream, ServerCallContext context)
        {
            await foreach (var note in requestStream.ReadAllAsync())
            {
                await responseStream.WriteAsync(note);
            }
        }

        public override async Task<Note> Slow(Note request, ServerCallContext context)
        {
            await Task.Delay(Timeout.Infinite, context.CancellationToken);
            return request;
        }
    }
}
