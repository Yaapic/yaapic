namespace Yaapic.Core.Plugins.Runtime;

/// <summary>The kind of plugin function being called; it selects the <see cref="PluginLimits"/> (ADR 0034).</summary>
public enum PluginCallKind
{
    /// <summary>A code generator.</summary>
    CodeGenerator,

    /// <summary>The <c>sniff</c> function of an importer.</summary>
    Sniff,

    /// <summary>The <c>import</c> function of an importer.</summary>
    Import,

    /// <summary>An exporter.</summary>
    Export,

    /// <summary>An authentication method.</summary>
    Auth,
}
