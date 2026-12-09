using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Domain.Flows;
using Yaapic.Localization;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Flows;

/// <summary>A flow a flow node can call.</summary>
/// <param name="Id">The flow id.</param>
/// <param name="Name">The flow name.</param>
public sealed record CalledFlowChoice(Guid Id, string Name)
{
    /// <summary>Gets the display text, which list items and combo boxes expose as their accessible name.</summary>
    /// <returns>The display text.</returns>
    public override string ToString() => Name;
}

/// <summary>An input row of a flow node: how one input of the called flow gets its value.</summary>
public sealed partial class FlowInputMappingViewModel : ObservableObject
{
    private readonly Action<FlowInputMappingViewModel> _changed;
    private readonly VariableContext? _context;
    private readonly string _unmappedHint;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMapped))]
    [NotifyPropertyChangedFor(nameof(IsValueEnabled))]
    [NotifyPropertyChangedFor(nameof(Placeholder))]
    [NotifyPropertyChangedFor(nameof(NameContext))]
    private string? _source;

    [ObservableProperty]
    private string _name;

    /// <summary>Initializes a new instance of the <see cref="FlowInputMappingViewModel"/> class.</summary>
    /// <param name="inputName">The input name of the called flow.</param>
    /// <param name="input">The declared input, or <see langword="null"/> for a stale row (an input no longer declared).</param>
    /// <param name="mapping">The stored mapping, or <see langword="null"/> when the input is not mapped.</param>
    /// <param name="changed">Called after an edit.</param>
    /// <param name="remove">Called by <see cref="RemoveCommand"/> (stale rows only).</param>
    /// <param name="context">Resolves and suggests the <c>{{variables}}</c> of the node; <see langword="null"/> keeps the box plain.</param>
    public FlowInputMappingViewModel(
        string inputName, FlowInput? input, FlowAssignment? mapping, Action<FlowInputMappingViewModel> changed, Action<FlowInputMappingViewModel> remove,
        VariableContext? context = null)
    {
        InputName = inputName;
        IsStale = input is null;
        IsRequired = input?.IsRequired ?? false;
        _unmappedHint = input is null ? "" : input.IsRequired ? Strings.FlowsInspectorRequired : input.Default!;
        _source = mapping?.Source;
        _name = mapping?.Name ?? "";
        _changed = changed;
        _context = context;
        RemoveCommand = new RelayCommand(() => remove(this), () => IsStale);
        var unmapped = input is { IsRequired: false } ? Strings.FlowsInspectorUseDefault(input.Default!.Length == 0 ? "\"\"" : input.Default) : Strings.FlowsInspectorNotMapped;
        SourceChoices = [new FlowChoice(UnmappedValue, unmapped), .. FlowCheckViewModel.Sources];
    }

    /// <summary>The choice value that means "no mapping"; the views write it to <see cref="Source"/>, which turns it into <see langword="null"/>.</summary>
    public const string UnmappedValue = "";

    /// <summary>Gets the choices of the source box: the unmapped choice (showing the default, or "Not mapped"), then the sources.</summary>
    public IReadOnlyList<FlowChoice> SourceChoices { get; }

    /// <summary>Gets a value indicating whether the value box applies (it does not while the input is unmapped).</summary>
    public bool IsValueEnabled => IsMapped;

    /// <summary>Gets the input name of the called flow.</summary>
    public string InputName { get; }

    /// <summary>Gets a value indicating whether the called flow requires the input.</summary>
    public bool IsRequired { get; }

    /// <summary>Gets the hint of the value box: what the chosen source expects, or while unmapped the default or "Required".</summary>
    public string Placeholder => Source is null ? _unmappedHint : FlowTexts.NameHint(Source);

    /// <summary>Gets the context of the value box: the text source reads it as a template, the variable source as a name that may be typed as <c>{{name}}</c>.</summary>
    public VariableContext? NameContext => FlowTexts.NameTakesVariables(Source) ? _context : null;

    /// <summary>Gets a value indicating whether the called flow no longer declares the input.</summary>
    public bool IsStale { get; }

    /// <summary>Gets the warning shown on a stale row.</summary>
    public string StaleText => IsStale ? Strings.FlowsInspectorStaleInput : "";

    /// <summary>Gets a value indicating whether a source is chosen, which stores the mapping.</summary>
    public bool IsMapped => Source is not null;

    /// <summary>Gets the command that removes a stale row.</summary>
    public IRelayCommand RemoveCommand { get; }

    /// <summary>Gets the assignment this row stores.</summary>
    /// <returns>The assignment, or <see langword="null"/> when no source is chosen.</returns>
    public FlowAssignment? ToAssignment() => Source is null ? null : new FlowAssignment(InputName, Source, Name);

    partial void OnSourceChanged(string? value)
    {
        if (value == UnmappedValue)
        {
            Source = null;
            Name = "";
            return;
        }

        _changed(this);
    }

    partial void OnNameChanged(string value) => _changed(this);
}

/// <summary>An output row of a flow node: the caller variable that receives one output of the called flow.</summary>
public sealed partial class FlowOutputMappingViewModel : ObservableObject
{
    private readonly Action<FlowOutputMappingViewModel> _changed;

    [ObservableProperty]
    private string _variable;

    /// <summary>Initializes a new instance of the <see cref="FlowOutputMappingViewModel"/> class.</summary>
    /// <param name="outputName">The output name of the called flow.</param>
    /// <param name="isStale">Whether the called flow no longer declares the output.</param>
    /// <param name="mapping">The stored mapping, or <see langword="null"/> (the variable then has the output name).</param>
    /// <param name="changed">Called after an edit.</param>
    /// <param name="remove">Called by <see cref="RemoveCommand"/> (stale rows only).</param>
    public FlowOutputMappingViewModel(string outputName, bool isStale, FlowOutputMapping? mapping, Action<FlowOutputMappingViewModel> changed, Action<FlowOutputMappingViewModel> remove)
    {
        OutputName = outputName;
        IsStale = isStale;
        _variable = mapping?.Variable ?? outputName;
        _changed = changed;
        RemoveCommand = new RelayCommand(() => remove(this), () => IsStale);
    }

    /// <summary>Gets the output name of the called flow.</summary>
    public string OutputName { get; }

    /// <summary>Gets a value indicating whether the called flow no longer declares the output.</summary>
    public bool IsStale { get; }

    /// <summary>Gets the warning shown on a stale row.</summary>
    public string StaleText => IsStale ? Strings.FlowsInspectorStaleOutput : "";

    /// <summary>Gets the command that removes a stale row.</summary>
    public IRelayCommand RemoveCommand { get; }

    partial void OnVariableChanged(string value) => _changed(this);
}

/// <summary>An input row of the interface of the edited flow.</summary>
public sealed partial class FlowInterfaceInputViewModel : ObservableObject
{
    private readonly Action<FlowInterfaceInputViewModel, string> _changed;
    private bool _syncing;

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private string? _default;

    [ObservableProperty]
    private bool _isRequired;

    /// <summary>Initializes a new instance of the <see cref="FlowInterfaceInputViewModel"/> class.</summary>
    /// <param name="input">The input to edit.</param>
    /// <param name="changed">Called after an edit, with the name of the field.</param>
    /// <param name="remove">Called by <see cref="RemoveCommand"/>.</param>
    public FlowInterfaceInputViewModel(FlowInput input, Action<FlowInterfaceInputViewModel, string> changed, Action<FlowInterfaceInputViewModel> remove)
    {
        ArgumentNullException.ThrowIfNull(input);
        _name = input.Name;
        _default = input.Default;
        _isRequired = input.IsRequired;
        _changed = changed;
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    /// <summary>Gets the command that removes the row.</summary>
    public IRelayCommand RemoveCommand { get; }

    /// <summary>Gets the input this row describes.</summary>
    /// <returns>The input.</returns>
    public FlowInput ToInput() => new(Name, IsRequired ? null : Default ?? "");

    partial void OnNameChanged(string value) => _changed(this, "name");

    // Required and default are one value (required = a null default), so editing one moves the other.
    partial void OnDefaultChanged(string? value)
    {
        if (_syncing)
        {
            return;
        }

        _syncing = true;
        IsRequired = value is null;
        _syncing = false;
        _changed(this, "default");
    }

    partial void OnIsRequiredChanged(bool value)
    {
        if (_syncing)
        {
            return;
        }

        _syncing = true;
        Default = value ? null : "";
        _syncing = false;
        _changed(this, "required");
    }
}

/// <summary>An output row of the interface of the edited flow.</summary>
public sealed partial class FlowInterfaceOutputViewModel : ObservableObject
{
    private readonly Action<FlowInterfaceOutputViewModel> _changed;

    [ObservableProperty]
    private string _name;

    /// <summary>Initializes a new instance of the <see cref="FlowInterfaceOutputViewModel"/> class.</summary>
    /// <param name="output">The output to edit.</param>
    /// <param name="changed">Called after an edit.</param>
    /// <param name="remove">Called by <see cref="RemoveCommand"/>.</param>
    public FlowInterfaceOutputViewModel(FlowOutput output, Action<FlowInterfaceOutputViewModel> changed, Action<FlowInterfaceOutputViewModel> remove)
    {
        ArgumentNullException.ThrowIfNull(output);
        _name = output.Name;
        _changed = changed;
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    /// <summary>Gets the command that removes the row.</summary>
    public IRelayCommand RemoveCommand { get; }

    partial void OnNameChanged(string value) => _changed(this);
}
