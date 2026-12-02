namespace Yaapic.Core.Mocks;

/// <summary>The outcome of selecting a mock route for a request.</summary>
/// <param name="Match">The selected route, or <see langword="null"/> when none was selected.</param>
/// <param name="UnmetRouteNames">The names of the routes that matched method and path but failed on conditions; empty when a route was selected.</param>
public sealed record MockSelection(MockMatch? Match, IReadOnlyList<string> UnmetRouteNames);
