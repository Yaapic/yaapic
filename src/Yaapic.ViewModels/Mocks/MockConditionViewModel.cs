using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Yaapic.Domain.Mocks;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Mocks;

/// <summary>The editor of one mock route condition (ADR 0028).</summary>
public sealed partial class MockConditionViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NamePlaceholder), nameof(ErrorText))]
    private string _source;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorText))]
    private string _name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsesValue), nameof(ErrorText))]
    private string _operator;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorText))]
    private string _value;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorText))]
    private bool _enabled;

    /// <summary>Initializes a new instance of the <see cref="MockConditionViewModel"/> class.</summary>
    /// <param name="condition">The condition to edit.</param>
    public MockConditionViewModel(MockCondition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _source = condition.Source;
        _name = condition.Name;
        _operator = condition.Operator;
        _value = condition.Value;
        _enabled = condition.Enabled;
    }

    /// <summary>Raised when an edited value changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the sources to choose from.</summary>
    public static IReadOnlyList<MockConditionChoice> Sources { get; } =
    [
        new(MockConditionSources.Query, Strings.MockConditionSourceQuery),
        new(MockConditionSources.Header, Strings.MockConditionSourceHeader),
        new(MockConditionSources.Body, Strings.MockConditionSourceBody),
        new(MockConditionSources.Param, Strings.MockConditionSourceParam),
    ];

    /// <summary>Gets the operators to choose from.</summary>
    public static IReadOnlyList<MockConditionChoice> Operators { get; } =
    [
        new(MockConditionOperators.Equal, Strings.MockConditionOpEquals),
        new(MockConditionOperators.NotEqual, Strings.MockConditionOpNotEquals),
        new(MockConditionOperators.Contains, Strings.MockConditionOpContains),
        new(MockConditionOperators.NotContains, Strings.MockConditionOpNotContains),
        new(MockConditionOperators.Matches, Strings.MockConditionOpRegex),
        new(MockConditionOperators.Exists, Strings.MockConditionOpExists),
        new(MockConditionOperators.Missing, Strings.MockConditionOpMissing),
    ];

    /// <summary>Gets a value indicating whether the operator reads the value.</summary>
    public bool UsesValue => MockConditionOperators.UsesValue(Operator);

    /// <summary>Gets the placeholder of the name field for the current source.</summary>
    public string NamePlaceholder => Source switch
    {
        MockConditionSources.Query => Strings.MockConditionNameQuery,
        MockConditionSources.Body => Strings.MockConditionNameBody,
        MockConditionSources.Param => Strings.MockConditionNameParam,
        _ => Strings.MockConditionNameHeader,
    };

    /// <summary>Gets the live error of an enabled condition, empty when it is valid or disabled.</summary>
    public string ErrorText
    {
        get
        {
            if (!Enabled)
            {
                return "";
            }

            if (Operator == MockConditionOperators.Matches && !MockConditionRules.TryValidateRegex(Value, out var error))
            {
                return Strings.MockConditionRegexError(error);
            }

            return Source == MockConditionSources.Body && Name.Length > 0 && !MockBodyPath.TryParse(Name, out _)
                ? Strings.MockConditionPathError
                : "";
        }
    }

    /// <summary>Builds the condition from the edited values.</summary>
    /// <returns>The condition.</returns>
    public MockCondition ToCondition() => new(Source, Name, Operator, Value, Enabled);

    /// <inheritdoc/>
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is not (nameof(UsesValue) or nameof(NamePlaceholder) or nameof(ErrorText)))
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
