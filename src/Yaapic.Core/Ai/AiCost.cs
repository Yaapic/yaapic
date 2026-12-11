namespace Yaapic.Core.Ai;

/// <summary>Estimates the cost of a conversation from the prices the user entered.</summary>
public static class AiCost
{
    /// <summary>Estimates a cost.</summary>
    /// <param name="input">The input token count.</param>
    /// <param name="output">The output token count.</param>
    /// <param name="inPrice">The input price per million tokens.</param>
    /// <param name="outPrice">The output price per million tokens.</param>
    /// <returns>The cost, or <see langword="null"/> unless both prices and both counts are known.</returns>
    public static decimal? Estimate(int? input, int? output, decimal? inPrice, decimal? outPrice) =>
        input is { } i && output is { } o && inPrice is { } ip && outPrice is { } op
            ? ((i * ip) + (o * op)) / 1_000_000m
            : null;
}
