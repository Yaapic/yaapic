namespace Yaapic.ViewModels.Protocols;

/// <summary>Which messages of a protocol session the message log shows.</summary>
public enum MessageFilter
{
    /// <summary>Every message.</summary>
    All,

    /// <summary>Messages sent by Yaapic.</summary>
    Sent,

    /// <summary>Messages received from the server.</summary>
    Received,

    /// <summary>Lines Yaapic wrote about the session.</summary>
    System,
}
