namespace Yaapic.Core.Grpc.Calls;

/// <summary>The final status of a gRPC call.</summary>
/// <param name="Code">The numeric status code, 0 for <c>OK</c>.</param>
/// <param name="Detail">The status message sent by the server, possibly empty.</param>
public sealed record GrpcStatus(int Code, string Detail)
{
    private static readonly string[] Names =
    [
        "OK", "CANCELLED", "UNKNOWN", "INVALID_ARGUMENT", "DEADLINE_EXCEEDED", "NOT_FOUND", "ALREADY_EXISTS", "PERMISSION_DENIED",
        "RESOURCE_EXHAUSTED", "FAILED_PRECONDITION", "ABORTED", "OUT_OF_RANGE", "UNIMPLEMENTED", "INTERNAL", "UNAVAILABLE", "DATA_LOSS",
        "UNAUTHENTICATED",
    ];

    /// <summary>Gets the canonical name of <see cref="Code"/>, or <c>CODE_{n}</c> for an unknown number.</summary>
    public string Name => Code >= 0 && Code < Names.Length ? Names[Code] : $"CODE_{Code}";
}
