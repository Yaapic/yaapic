using Yaapic.Core.Grpc.Proto;
using Yaapic.ViewModels.Protocols;

namespace Yaapic.TestDoubles;

/// <summary>Builds <see cref="ProtocolServices"/> over the in-memory fakes, for view model tests that build a shell.</summary>
public sealed class FakeProtocolServices
{
    /// <summary>Gets the WebSocket connector fake.</summary>
    public FakeWebSocketConnector WebSockets { get; } = new();

    /// <summary>Gets the SSE connector fake.</summary>
    public FakeSseConnector Sse { get; } = new();

    /// <summary>Gets the MQTT connector fake.</summary>
    public FakeMqttConnector Mqtt { get; } = new();

    /// <summary>Gets the gRPC invoker fake.</summary>
    public FakeGrpcInvoker Grpc { get; } = new();

    /// <summary>Gets the in-memory <c>.proto</c> reader.</summary>
    public InMemoryProtoSourceReader Protos { get; } = new();

    /// <summary>Builds the services record over the fakes.</summary>
    /// <param name="workspaceRoot">The workspace root the proto paths resolve against.</param>
    /// <param name="time">The clock; the system clock when <see langword="null"/>.</param>
    /// <returns>The services.</returns>
    public ProtocolServices Build(string workspaceRoot = "", TimeProvider? time = null) =>
        new(WebSockets, Sse, Mqtt, Grpc, Protos, new FakeRequestAuthenticator(), time ?? TimeProvider.System, workspaceRoot);
}
