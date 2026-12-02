namespace Yaapic.Core.Grpc.Proto;

/// <summary>The kind of a <see cref="ProtoToken"/>.</summary>
public enum ProtoTokenKind
{
    /// <summary>A name, possibly dotted and possibly starting with a dot (<c>google.protobuf.Empty</c>).</summary>
    Identifier,

    /// <summary>A decimal, hexadecimal (<c>0x</c>) or octal (leading <c>0</c>) integer; the text is the raw literal.</summary>
    Integer,

    /// <summary>A floating-point literal; the text is the raw literal.</summary>
    Float,

    /// <summary>A quoted string; the text is the decoded value.</summary>
    String,

    /// <summary>One of <c>= ; { } [ ] ( ) &lt; &gt; , : - +</c>.</summary>
    Symbol,

    /// <summary>The end of the input.</summary>
    End,
}
