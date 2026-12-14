namespace Yaapic.Core.Plugins.Runtime;

/// <summary>How a plugin call ended.</summary>
public enum PluginCallStatus
{
    /// <summary>The function returned a result.</summary>
    Succeeded,

    /// <summary>The call failed (script error, missing function, oversized input or result).</summary>
    Failed,

    /// <summary>The time limit was hit.</summary>
    TimedOut,

    /// <summary>The memory limit was hit.</summary>
    MemoryLimit,

    /// <summary>The caller canceled the call.</summary>
    Canceled,

    /// <summary>No runtime is available for the language.</summary>
    Unavailable,
}
