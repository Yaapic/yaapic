using CommunityToolkit.Mvvm.ComponentModel;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Requests;

/// <summary>The form of a plugin authentication method, generated from its manifest, or plain rows when the plugin is missing.</summary>
public sealed class PluginAuthViewModel : ObservableObject
{
    private readonly List<KeyValueEntry> _unknown = [];

    internal PluginAuthViewModel(string pluginId, string methodId, AuthMethodContribution? method, IReadOnlyList<KeyValueEntry> saved, Action changed)
    {
        PluginId = pluginId;
        MethodId = methodId;
        IsAvailable = method is not null;
        var fields = new List<PluginAuthFieldViewModel>();
        if (method is null)
        {
            fields.AddRange(saved.Select(f => new PluginAuthFieldViewModel(f.Key, f.Key, PluginFieldKind.Text, [], f.Value, changed)));
        }
        else
        {
            foreach (var f in method.Fields)
            {
                var value = saved.FirstOrDefault(s => s.Key == f.Name)?.Value ?? DefaultOf(f);
                fields.Add(new PluginAuthFieldViewModel(f.Name, f.Label, f.Kind, f.Choices, value, changed));
            }

            _unknown.AddRange(saved.Where(s => method.Fields.All(f => f.Name != s.Key)));
        }

        Fields = fields;
    }

    /// <summary>Gets the plugin id.</summary>
    public string PluginId { get; }

    /// <summary>Gets the method id inside the plugin.</summary>
    public string MethodId { get; }

    /// <summary>Gets a value indicating whether the plugin that signs the request is installed and enabled.</summary>
    public bool IsAvailable { get; }

    /// <summary>Gets the warning shown when the plugin is not available, empty otherwise.</summary>
    public string UnavailableText => IsAvailable ? "" : Strings.AuthPluginUnavailable(PluginId);

    /// <summary>Gets the fields, in manifest order (or in saved order when the plugin is missing).</summary>
    public IReadOnlyList<PluginAuthFieldViewModel> Fields { get; }

    internal PluginAuthSettings ToSettings() =>
        new(PluginId, MethodId, [.. Fields.Select(f => new KeyValueEntry(f.Name, f.Value)), .. _unknown]);

    private static string DefaultOf(PluginAuthField f) => f.Default.Length > 0 || f.Choices.Count == 0 ? f.Default : f.Choices[0];
}
