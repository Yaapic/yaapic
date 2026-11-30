using Yaapic.Core.Auth;
using Yaapic.Core.Grpc.Calls;
using Yaapic.Core.Grpc.Proto;
using Yaapic.Core.Realtime.Mqtt;
using Yaapic.Core.Realtime.Sse;
using Yaapic.Core.Realtime.WebSockets;

namespace Yaapic.ViewModels.Protocols;

/// <summary>What the protocol sessions of the request editor need to talk to a server.</summary>
/// <param name="WebSockets">Opens WebSocket connections.</param>
/// <param name="Sse">Opens Server-Sent Events streams.</param>
/// <param name="Mqtt">Opens MQTT connections.</param>
/// <param name="Grpc">Invokes gRPC methods.</param>
/// <param name="Protos">Reads <c>.proto</c> files.</param>
/// <param name="Authenticator">Applies the pending authentication of a request.</param>
/// <param name="Time">The clock stamping the messages.</param>
/// <param name="WorkspaceRoot">The workspace folder that relative <c>.proto</c> paths are resolved against.</param>
public sealed record ProtocolServices(
    IWebSocketConnector WebSockets,
    ISseConnector Sse,
    IMqttConnector Mqtt,
    IGrpcInvoker Grpc,
    IProtoSourceReader Protos,
    IRequestAuthenticator Authenticator,
    TimeProvider Time,
    string WorkspaceRoot);
