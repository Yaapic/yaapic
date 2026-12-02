namespace Yaapic.Domain.Mocks;

/// <summary>The request parts a <see cref="MockCondition"/> can inspect (file values).</summary>
public static class MockConditionSources
{
    /// <summary>A query-string parameter.</summary>
    public const string Query = "query";

    /// <summary>A request header.</summary>
    public const string Header = "header";

    /// <summary>The request body.</summary>
    public const string Body = "body";

    /// <summary>A path parameter captured by the route path.</summary>
    public const string Param = "param";

    /// <summary>Every accepted source.</summary>
    public static IReadOnlyList<string> All { get; } = [Query, Header, Body, Param];
}
