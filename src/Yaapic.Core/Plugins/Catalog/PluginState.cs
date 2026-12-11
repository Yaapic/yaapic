namespace Yaapic.Core.Plugins.Catalog;

/// <summary>The state of an installed plugin, as computed by the <see cref="PluginCatalog"/>.</summary>
public enum PluginState
{
    /// <summary>Approved, unchanged and switched on.</summary>
    Enabled,

    /// <summary>Approved but switched off by the user.</summary>
    Disabled,

    /// <summary>Not approved yet, changed since its approval, or asking for new network hosts.</summary>
    NeedsReview,

    /// <summary>Needs another plugin API version or another Yaapic version.</summary>
    Incompatible,

    /// <summary>Broken: package problems, manifest errors or a missing entry script.</summary>
    Invalid,

    /// <summary>A workspace copy of a plugin the user also installed; the user copy is used.</summary>
    Conflict,
}
