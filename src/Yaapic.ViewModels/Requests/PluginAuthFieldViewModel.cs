using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Plugins.Manifest;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Requests;

/// <summary>One field of a plugin authentication method, edited as a form row.</summary>
public sealed partial class PluginAuthFieldViewModel : ObservableObject
{
    private readonly Action _changed;
    private string _value;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RevealText))]
    private bool _isRevealed;

    internal PluginAuthFieldViewModel(string name, string label, PluginFieldKind kind, IReadOnlyList<string> choices, string value, Action changed)
    {
        Name = name;
        Label = label;
        Kind = kind;
        Choices = choices;
        _value = value;
        _changed = changed;
    }

    /// <summary>Gets the key given to the plugin function.</summary>
    public string Name { get; }

    /// <summary>Gets the label shown to the user.</summary>
    public string Label { get; }

    /// <summary>Gets the field kind.</summary>
    public PluginFieldKind Kind { get; }

    /// <summary>Gets the allowed values of a choice field.</summary>
    public IReadOnlyList<string> Choices { get; }

    /// <summary>Gets a value indicating whether the value is a secret, masked until revealed.</summary>
    public bool IsSecret => Kind == PluginFieldKind.Secret;

    /// <summary>Gets a value indicating whether the field is a multi-line text.</summary>
    public bool IsMultiline => Kind == PluginFieldKind.Multiline;

    /// <summary>Gets a value indicating whether the field is one value among <see cref="Choices"/>.</summary>
    public bool IsChoice => Kind == PluginFieldKind.Choice;

    /// <summary>Gets the text of the reveal button: "Reveal" while masked, "Hide" once shown.</summary>
    public string RevealText => IsRevealed ? Strings.EditorHide : Strings.EditorReveal;

    /// <summary>Gets or sets the value; a choice field ignores values outside its choices.</summary>
    public string Value
    {
        get => _value;
        set
        {
            if (IsChoice && !Choices.Contains(value))
            {
                OnPropertyChanged();
                return;
            }

            if (SetProperty(ref _value, value))
            {
                _changed();
            }
        }
    }

    /// <summary>Shows or hides a secret value.</summary>
    [RelayCommand]
    private void Reveal() => IsRevealed = !IsRevealed;
}
