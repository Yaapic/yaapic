using Yaapic.Core.Grpc.Schema;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Protocols;

/// <summary>One method of the selected gRPC service, as listed by the method picker.</summary>
/// <param name="method">The resolved method.</param>
public sealed class GrpcMethodRowViewModel(ProtoMethod method)
{
    /// <summary>Gets the resolved method.</summary>
    public ProtoMethod Method { get; } = method;

    /// <summary>Gets the short method name.</summary>
    public string Name => Method.Name;

    /// <summary>Gets the full <c>pkg.Service/Method</c> name.</summary>
    public string FullName => Method.FullName;

    /// <summary>Gets the localized streaming kind.</summary>
    public string KindText => Method.Kind switch
    {
        MethodKind.ServerStreaming => Strings.GrpcServerStreaming,
        MethodKind.ClientStreaming => Strings.GrpcClientStreaming,
        MethodKind.Bidi => Strings.GrpcBidi,
        _ => Strings.GrpcUnary,
    };
}
