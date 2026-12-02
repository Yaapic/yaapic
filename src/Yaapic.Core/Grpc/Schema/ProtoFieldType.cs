namespace Yaapic.Core.Grpc.Schema;

/// <summary>The 18 protobuf field types of <c>descriptor.proto</c>.</summary>
public enum ProtoFieldType
{
    /// <summary>64-bit float.</summary>
    Double,
    /// <summary>32-bit float.</summary>
    Float,
    /// <summary>Signed 64-bit varint.</summary>
    Int64,
    /// <summary>Unsigned 64-bit varint.</summary>
    UInt64,
    /// <summary>Signed 32-bit varint.</summary>
    Int32,
    /// <summary>Fixed 64-bit unsigned.</summary>
    Fixed64,
    /// <summary>Fixed 32-bit unsigned.</summary>
    Fixed32,
    /// <summary>Boolean.</summary>
    Bool,
    /// <summary>UTF-8 string.</summary>
    String,
    /// <summary>Proto2 group.</summary>
    Group,
    /// <summary>Embedded message.</summary>
    Message,
    /// <summary>Raw bytes.</summary>
    Bytes,
    /// <summary>Unsigned 32-bit varint.</summary>
    UInt32,
    /// <summary>Enumeration.</summary>
    Enum,
    /// <summary>Fixed 32-bit signed.</summary>
    SFixed32,
    /// <summary>Fixed 64-bit signed.</summary>
    SFixed64,
    /// <summary>ZigZag 32-bit.</summary>
    SInt32,
    /// <summary>ZigZag 64-bit.</summary>
    SInt64,
}
