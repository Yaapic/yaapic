namespace Yaapic.Domain.Flows;

/// <summary>Port names and the fixed ports of each node kind.</summary>
public static class FlowPorts
{
    /// <summary>The input port.</summary>
    public const string In = "in";

    /// <summary>The default output port.</summary>
    public const string Out = "out";

    /// <summary>The failure output port of request and script nodes.</summary>
    public const string Error = "error";

    /// <summary>The output taken when a condition holds.</summary>
    public const string True = "true";

    /// <summary>The output taken when a condition does not hold.</summary>
    public const string False = "false";

    /// <summary>The per-item output of a for-each node.</summary>
    public const string Item = "item";

    /// <summary>The output of a for-each node once every item is done.</summary>
    public const string Done = "done";

    /// <summary>The output of an assert node when every check passes.</summary>
    public const string Pass = "pass";

    /// <summary>The output of an assert node when a check fails.</summary>
    public const string Fail = "fail";

    private static readonly string[] None = [];
    private static readonly string[] OutOnly = [Out];
    private static readonly string[] OutError = [Out, Error];
    private static readonly string[] TrueFalse = [True, False];
    private static readonly string[] ItemDone = [Item, Done];
    private static readonly string[] PassFail = [Pass, Fail];

    /// <summary>Gets the output ports of a kind, in display order.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The port names.</returns>
    public static IReadOnlyList<string> OutputsOf(FlowNodeKind kind) => kind switch
    {
        FlowNodeKind.Start or FlowNodeKind.Delay or FlowNodeKind.SetVariable => OutOnly,
        FlowNodeKind.Request or FlowNodeKind.Script or FlowNodeKind.Flow => OutError,
        FlowNodeKind.Condition => TrueFalse,
        FlowNodeKind.ForEach => ItemDone,
        FlowNodeKind.Assert => PassFail,
        _ => None,
    };

    /// <summary>Tells whether a kind has an input port.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns><see langword="true"/> for every kind but <see cref="FlowNodeKind.Start"/>.</returns>
    public static bool HasInput(FlowNodeKind kind) => kind != FlowNodeKind.Start;
}
