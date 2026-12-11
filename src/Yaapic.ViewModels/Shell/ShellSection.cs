namespace Yaapic.ViewModels.Shell;

/// <summary>What the main area of the window shows.</summary>
public enum ShellSection
{
    /// <summary>The request tabs.</summary>
    Requests,

    /// <summary>The collection Runner.</summary>
    Runner,

    /// <summary>The load test tool.</summary>
    LoadTest,

    /// <summary>The mock servers.</summary>
    MockServers,

    /// <summary>The monitors.</summary>
    Monitors,

    /// <summary>The flows (ADR 0031).</summary>
    Flows,

    /// <summary>The plugins manager (ADR 0033).</summary>
    Plugins,
}
