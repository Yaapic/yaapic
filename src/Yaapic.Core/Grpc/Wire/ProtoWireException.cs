namespace Yaapic.Core.Grpc.Wire;

/// <summary>Raised when protobuf wire data is malformed.</summary>
/// <param name="message">What is wrong with the data.</param>
public sealed class ProtoWireException(string message) : Exception(message);
