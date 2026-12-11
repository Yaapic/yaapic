using Yaapic.Domain.Http;

namespace Yaapic.ViewModels.Requests;

/// <summary>One entry of the authentication type picker: a built-in kind, a plugin method, or the placeholder of a missing plugin.</summary>
public sealed class AuthChoiceViewModel
{
    internal AuthChoiceViewModel(string text, AuthKind kind, string pluginId = "", string methodId = "", bool isUnavailable = false)
    {
        Text = text;
        Kind = kind;
        PluginId = pluginId;
        MethodId = methodId;
        IsUnavailable = isUnavailable;
    }

    /// <summary>Gets the text shown in the picker.</summary>
    public string Text { get; }

    /// <summary>Gets the authentication kind; <see cref="AuthKind.Plugin"/> for plugin entries.</summary>
    public AuthKind Kind { get; }

    /// <summary>Gets the plugin id, empty for built-in kinds.</summary>
    public string PluginId { get; }

    /// <summary>Gets the method id inside the plugin, empty for built-in kinds.</summary>
    public string MethodId { get; }

    /// <summary>Gets a value indicating whether the entry is a plugin method.</summary>
    public bool IsPlugin => Kind == AuthKind.Plugin;

    /// <summary>Gets a value indicating whether the entry stands for a plugin method that is not installed or not enabled.</summary>
    public bool IsUnavailable { get; }

    internal bool Matches(string pluginId, string methodId) => PluginId == pluginId && MethodId == methodId;

    /// <inheritdoc/>
    public override string ToString() => Text;
}
