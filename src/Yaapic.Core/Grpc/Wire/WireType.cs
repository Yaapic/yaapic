namespace Yaapic.Core.Grpc.Wire;

/// <summary>The protobuf wire types.</summary>
public enum WireType
{
    /// <summary>Variable-length integer.</summary>
    Varint = 0,

    /// <summary>Eight little-endian bytes.</summary>
    Fixed64 = 1,

    /// <summary>A length prefix followed by that many bytes.</summary>
    LengthDelimited = 2,

    /// <summary>Start of a (deprecated) group.</summary>
    StartGroup = 3,

    /// <summary>End of a (deprecated) group.</summary>
    EndGroup = 4,

    /// <summary>Four little-endian bytes.</summary>
    Fixed32 = 5,
}
