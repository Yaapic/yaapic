using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Domain.Flows;
using Yaapic.Localization;
using Yaapic.ViewModels.Requests;

namespace Yaapic.ViewModels.Flows;

/// <summary>A key/value row of the initial variables of a flow.</summary>
public sealed partial class FlowVariableRowViewModel : ObservableObject
{
    private readonly Action<FlowVariableRowViewModel> _changed;

    [ObservableProperty]
    private string _key;

    [ObservableProperty]
    private string _value;

    /// <summary>Initializes a new instance of the <see cref="FlowVariableRowViewModel"/> class.</summary>
    /// <param name="key">The variable name.</param>
    /// <param name="value">The variable value.</param>
    /// <param name="changed">Called after an edit.</param>
    /// <param name="remove">Called by <see cref="RemoveCommand"/>.</param>
    public FlowVariableRowViewModel(string key, string value, Action<FlowVariableRowViewModel> changed, Action<FlowVariableRowViewModel> remove)
    {
        _key = key;
        _value = value;
        _changed = changed;
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    /// <summary>Gets the command that removes the row.</summary>
    public IRelayCommand RemoveCommand { get; }

    partial void OnKeyChanged(string value) => _changed(this);

    partial void OnValueChanged(string value) => _changed(this);
}

/// <summary>A check row of a condition or assert node.</summary>
public sealed partial class FlowCheckViewModel : ObservableObject
{
    private readonly Action<FlowCheckViewModel> _changed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNameEnabled))]
    [NotifyPropertyChangedFor(nameof(NameHint))]
    [NotifyPropertyChangedFor(nameof(NameContext))]
    private string _source;

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsValueEnabled))]
    private string _operator;

    [ObservableProperty]
    private string _value;

    [ObservableProperty]
    private bool _enabled;

    [ObservableProperty]
    private string _label;

    /// <summary>Initializes a new instance of the <see cref="FlowCheckViewModel"/> class.</summary>
    /// <param name="check">The check to edit.</param>
    /// <param name="changed">Called after an edit.</param>
    /// <param name="remove">Called by <see cref="RemoveCommand"/>.</param>
    /// <param name="context">Resolves and suggests the <c>{{variables}}</c> of the node; <see langword="null"/> keeps the boxes plain.</param>
    public FlowCheckViewModel(FlowCheck check, Action<FlowCheckViewModel> changed, Action<FlowCheckViewModel> remove, VariableContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(check);
        _source = check.Source;
        _name = check.Name;
        _operator = check.Operator;
        _value = check.Value;
        _enabled = check.Enabled;
        _label = check.Label;
        _changed = changed;
        ValueContext = context;
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    /// <summary>Gets the context of the value box, which is always a template.</summary>
    public VariableContext? ValueContext { get; }

    /// <summary>Gets the context of the name box: the text source reads it as a template, the variable source as a name that may be typed as <c>{{name}}</c>; the others take it literally.</summary>
    public VariableContext? NameContext => FlowTexts.NameTakesVariables(Source) ? ValueContext : null;

    /// <summary>Gets the hint of the name box for the current source.</summary>
    public string NameHint => FlowTexts.NameHint(Source);

    /// <summary>Gets the sources to choose from.</summary>
    public static IReadOnlyList<FlowChoice> Sources { get; } = [.. FlowValueSources.All.Select(s => new FlowChoice(s, FlowTexts.SourceName(s)))];

    /// <summary>Gets the operators to choose from.</summary>
    public static IReadOnlyList<FlowChoice> Operators { get; } = [.. FlowOperators.All.Select(o => new FlowChoice(o, FlowTexts.OperatorName(o)))];

    /// <summary>Gets a value indicating whether the name box applies (it does not for the status).</summary>
    public bool IsNameEnabled => Source != FlowValueSources.Status;

    /// <summary>Gets a value indicating whether the value box applies (it does not for <c>exists</c> and <c>missing</c>).</summary>
    public bool IsValueEnabled => FlowOperators.NeedsValue(Operator);

    /// <summary>Gets the command that removes the row.</summary>
    public IRelayCommand RemoveCommand { get; }

    /// <summary>Gets the check this row describes.</summary>
    /// <returns>The check.</returns>
    public FlowCheck ToCheck() => new(Source, Name, Operator, Value, Enabled, Label);

    partial void OnSourceChanged(string value) => _changed(this);

    partial void OnNameChanged(string value) => _changed(this);

    partial void OnOperatorChanged(string value) => _changed(this);

    partial void OnValueChanged(string value) => _changed(this);

    partial void OnEnabledChanged(bool value) => _changed(this);

    partial void OnLabelChanged(string value) => _changed(this);
}

/// <summary>An assignment row of a set-variable node.</summary>
public sealed partial class FlowAssignmentViewModel : ObservableObject
{
    private readonly Action<FlowAssignmentViewModel> _changed;

    private readonly VariableContext? _context;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Reference))]
    [NotifyCanExecuteChangedFor(nameof(CopyReferenceCommand))]
    private string _variable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameHint))]
    [NotifyPropertyChangedFor(nameof(NameContext))]
    [NotifyPropertyChangedFor(nameof(IsNameEnabled))]
    private string _source;

    [ObservableProperty]
    private string _name;

    /// <summary>Initializes a new instance of the <see cref="FlowAssignmentViewModel"/> class.</summary>
    /// <param name="assignment">The assignment to edit.</param>
    /// <param name="changed">Called after an edit.</param>
    /// <param name="remove">Called by <see cref="RemoveCommand"/>.</param>
    /// <param name="context">Resolves and suggests the <c>{{variables}}</c> of the node; <see langword="null"/> keeps the box plain.</param>
    /// <param name="copy">Puts a text on the clipboard; <see langword="null"/> makes <see cref="CopyReferenceCommand"/> do nothing.</param>
    public FlowAssignmentViewModel(
        FlowAssignment assignment, Action<FlowAssignmentViewModel> changed, Action<FlowAssignmentViewModel> remove, VariableContext? context = null, Func<string, Task>? copy = null)
    {
        ArgumentNullException.ThrowIfNull(assignment);
        _variable = assignment.Variable;
        _source = assignment.Source;
        _name = assignment.Name;
        _changed = changed;
        _context = context;
        RemoveCommand = new RelayCommand(() => remove(this));
        CopyReferenceCommand = new AsyncRelayCommand(() => copy?.Invoke(Reference) ?? Task.CompletedTask, () => Reference.Length > 0);
    }

    /// <summary>Gets how later blocks and requests reference the variable, for example <c>{{token}}</c>; empty while the name is.</summary>
    public string Reference => FlowVariableNames.Normalize(Variable) is { Length: > 0 } name ? $"{{{{{name}}}}}" : "";

    /// <summary>Gets the command that copies <see cref="Reference"/> to the clipboard.</summary>
    public IAsyncRelayCommand CopyReferenceCommand { get; }

    /// <summary>Gets the context of the name box: the text source reads it as a template, the variable source as a name that may be typed as <c>{{name}}</c>.</summary>
    public VariableContext? NameContext => FlowTexts.NameTakesVariables(Source) ? _context : null;

    /// <summary>Gets the hint of the name box for the current source.</summary>
    public string NameHint => FlowTexts.NameHint(Source);

    /// <summary>Gets a value indicating whether the name box applies (it does not for the status).</summary>
    public bool IsNameEnabled => Source != FlowValueSources.Status;

    /// <summary>Gets the sources to choose from.</summary>
    public static IReadOnlyList<FlowChoice> Sources => FlowCheckViewModel.Sources;

    /// <summary>Gets the command that removes the row.</summary>
    public IRelayCommand RemoveCommand { get; }

    /// <summary>Gets the assignment this row describes.</summary>
    /// <returns>The assignment.</returns>
    public FlowAssignment ToAssignment() => new(Variable, Source, Name);

    partial void OnVariableChanged(string value) => _changed(this);

    partial void OnSourceChanged(string value) => _changed(this);

    partial void OnNameChanged(string value) => _changed(this);
}

/// <summary>The "Next node" picker of one output port.</summary>
public sealed partial class FlowPortLinkViewModel : ObservableObject
{
    private readonly Action<FlowPortLinkViewModel> _changed;

    [ObservableProperty]
    private FlowLinkChoice _selectedTarget;

    /// <summary>Initializes a new instance of the <see cref="FlowPortLinkViewModel"/> class.</summary>
    /// <param name="port">The output port name.</param>
    /// <param name="choices">The targets to choose from, "(none)" first.</param>
    /// <param name="selected">The current target, one of <paramref name="choices"/>.</param>
    /// <param name="edgeCount">How many edges leave the port.</param>
    /// <param name="changed">Called after the user picks a target.</param>
    public FlowPortLinkViewModel(string port, IReadOnlyList<FlowLinkChoice> choices, FlowLinkChoice selected, int edgeCount, Action<FlowPortLinkViewModel> changed)
    {
        Port = port;
        PortLabel = FlowTexts.PortLabel(port);
        Choices = choices;
        _selectedTarget = selected;
        EdgeCount = edgeCount;
        _changed = changed;
    }

    /// <summary>Gets the output port name.</summary>
    public string Port { get; }

    /// <summary>Gets the display label of the port.</summary>
    public string PortLabel { get; }

    /// <summary>Gets the targets to choose from, "(none)" first.</summary>
    public IReadOnlyList<FlowLinkChoice> Choices { get; }

    /// <summary>Gets how many edges leave the port.</summary>
    public int EdgeCount { get; }

    /// <summary>Gets a value indicating whether the port has several edges, which the picker cannot show.</summary>
    public bool HasSeveral => EdgeCount > 1;

    /// <summary>Gets the muted text shown when <see cref="HasSeveral"/>.</summary>
    public string SeveralText => HasSeveral ? Strings.FlowsSeveralLinks(EdgeCount) : "";

    partial void OnSelectedTargetChanged(FlowLinkChoice value) => _changed(this);
}
