namespace Yaapic.Core.Plugins.Runtime;

/// <summary>The limits a runtime enforces on one plugin call (ADR 0034, "Limits").</summary>
/// <param name="Timeout">The wall-clock limit of the call.</param>
/// <param name="MemoryLimitBytes">The memory limit of the call.</param>
/// <param name="MaxHttpCalls">The number of <c>http.send</c> calls allowed.</param>
/// <param name="MaxResultBytes">The size limit of the result JSON, in UTF-8 bytes.</param>
/// <param name="MaxConsoleEntries">The console entries kept.</param>
/// <param name="MaxConsoleEntryLength">The characters kept per console entry.</param>
public sealed record PluginLimits(
    TimeSpan Timeout,
    long MemoryLimitBytes,
    int MaxHttpCalls,
    int MaxResultBytes,
    int MaxConsoleEntries = 200,
    int MaxConsoleEntryLength = 8192)
{
    /// <summary>The largest input JSON a call accepts, in bytes (20 MiB).</summary>
    public const int MaxInputBytes = 20 * 1024 * 1024;

    /// <summary>The largest <c>http.send</c> response body read, in bytes (5 MiB).</summary>
    public const int MaxHttpBodyBytes = 5 * 1024 * 1024;

    /// <summary>Gets the limits of a call kind.</summary>
    /// <param name="kind">The kind of call.</param>
    /// <returns>The ADR 0034 limits for that kind.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    public static PluginLimits For(PluginCallKind kind) => kind switch
    {
        PluginCallKind.CodeGenerator => new(TimeSpan.FromSeconds(2), 64L * 1024 * 1024, 0, 1024 * 1024),
        PluginCallKind.Sniff => new(TimeSpan.FromSeconds(1), 64L * 1024 * 1024, 0, 1024),
        PluginCallKind.Import or PluginCallKind.Export => new(TimeSpan.FromSeconds(15), 128L * 1024 * 1024, 0, 20 * 1024 * 1024),
        PluginCallKind.Auth => new(TimeSpan.FromSeconds(10), 64L * 1024 * 1024, 10, 64 * 1024),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
