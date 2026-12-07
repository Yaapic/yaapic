using Yaapic.Domain.Flows;

namespace Yaapic.ViewModels.Flows;

/// <summary>What the flow inspector shows.</summary>
public enum FlowInspectorMode
{
    /// <summary>The flow itself: nothing, or several nodes, is selected.</summary>
    Flow,

    /// <summary>One selected node.</summary>
    Node,

    /// <summary>One selected edge.</summary>
    Edge,
}

/// <summary>A source or operator picker entry: the file value and its display name.</summary>
/// <param name="Value">The value stored in the flow file.</param>
/// <param name="Text">The localized display name.</param>
public sealed record FlowChoice(string Value, string Text)
{
    /// <summary>Gets the display text, which list items and combo boxes expose as their accessible name.</summary>
    /// <returns>The display text.</returns>
    public override string ToString() => Text;
}

/// <summary>A picker entry of the match mode of a condition node.</summary>
/// <param name="Value">The match mode.</param>
/// <param name="Text">The localized display name.</param>
public sealed record FlowMatchChoice(FlowMatch Value, string Text)
{
    /// <summary>Gets the display text, which list items and combo boxes expose as their accessible name.</summary>
    /// <returns>The display text.</returns>
    public override string ToString() => Text;
}

/// <summary>A saved request a request node can point to.</summary>
/// <param name="Id">The request id.</param>
/// <param name="Path">The display path, "Collection/Folder/Request".</param>
/// <param name="Method">The HTTP method text.</param>
public sealed record FlowRequestChoice(Guid Id, string Path, string Method)
{
    /// <summary>Gets the display text, which list items and combo boxes expose as their accessible name.</summary>
    /// <returns>The display text.</returns>
    public override string ToString() => Path;
}

/// <summary>A target of a "Next node" picker.</summary>
/// <param name="Id">The target node id, or <see langword="null"/> for "(none)".</param>
/// <param name="Title">The display title.</param>
public sealed record FlowLinkChoice(Guid? Id, string Title)
{
    /// <summary>Gets the display text, which list items and combo boxes expose as their accessible name.</summary>
    /// <returns>The display text.</returns>
    public override string ToString() => Title;
}

/// <summary>One validation issue as a row of the issues list.</summary>
/// <param name="Severity">The severity.</param>
/// <param name="Text">The localized message.</param>
/// <param name="NodeId">The node the issue is about, or <see langword="null"/>.</param>
public sealed record FlowIssueRow(FlowIssueSeverity Severity, string Text, Guid? NodeId)
{
    /// <summary>Gets the display text, which list items and combo boxes expose as their accessible name.</summary>
    /// <returns>The display text.</returns>
    public override string ToString() => Text;
}
