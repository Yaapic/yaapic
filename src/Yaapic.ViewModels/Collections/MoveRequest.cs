using Yaapic.ViewModels.Protocols;

namespace Yaapic.ViewModels.Collections;

/// <summary>A place a node can be moved to.</summary>
/// <param name="Id">The target folder; null for the top level.</param>
/// <param name="Path">The display path, such as <c>Collection / Folder</c>, or <c>Top level</c>.</param>
public sealed record FolderOption(Guid? Id, string Path);

/// <summary>The argument of the move command.</summary>
/// <param name="Node">The folder or request to move.</param>
/// <param name="Target">Where to move it.</param>
public sealed record MoveRequest(CollectionNodeViewModel Node, FolderOption Target);

/// <summary>The argument of the "new request of a kind" command.</summary>
/// <param name="Parent">The folder to create the request in; null for the top level.</param>
/// <param name="Kind">The kind of request.</param>
public sealed record NewRequestArgs(CollectionNodeViewModel? Parent, NewRequestChoice Kind);
