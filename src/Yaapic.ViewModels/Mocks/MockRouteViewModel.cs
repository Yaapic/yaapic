using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Domain.Mocks;
using Yaapic.Localization;
using Yaapic.ViewModels.Editing;

namespace Yaapic.ViewModels.Mocks;

/// <summary>The editor of one mock route.</summary>
public sealed partial class MockRouteViewModel : ObservableObject
{
    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private bool _enabled;

    [ObservableProperty]
    private string _method;

    [ObservableProperty]
    private string _path;

    [ObservableProperty]
    private int _status;

    [ObservableProperty]
    private string _body;

    [ObservableProperty]
    private int _delayMs;

    [ObservableProperty]
    private string _issueText = "";

    /// <summary>Gets or sets a value indicating whether the route is new or differs from its saved version.</summary>
    [ObservableProperty]
    private bool _isModified;

    /// <summary>Initializes a new instance of the <see cref="MockRouteViewModel"/> class.</summary>
    /// <param name="route">The route to edit.</param>
    public MockRouteViewModel(MockRoute route)
    {
        ArgumentNullException.ThrowIfNull(route);
        Id = route.Id;
        _name = route.Name;
        _enabled = route.Enabled;
        _method = route.Method;
        _path = route.Path;
        _status = route.Status;
        _body = route.Body;
        _delayMs = route.DelayMs;
        Headers.Load(route.Headers);
        Headers.Changed += (_, _) => Touch();
        foreach (var condition in route.Conditions)
        {
            Conditions.Add(Watch(new MockConditionViewModel(condition)));
        }

        Conditions.CollectionChanged += (_, _) => ConditionsEdited();
    }

    /// <summary>Raised when an edited value changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the route identifier.</summary>
    public Guid Id { get; }

    /// <summary>Gets the methods to choose from.</summary>
    public IReadOnlyList<string> Methods => MockMethods.All;

    /// <summary>Gets the response header editor.</summary>
    public KeyValueEditorViewModel Headers { get; } = new();

    /// <summary>Gets the conditions of the route.</summary>
    public ObservableCollection<MockConditionViewModel> Conditions { get; } = [];

    /// <summary>Gets a value indicating whether the route has conditions.</summary>
    public bool HasConditions => Conditions.Count > 0;

    /// <summary>Gets the count of enabled conditions as text, empty when there is none.</summary>
    public string ConditionsSummary
    {
        get
        {
            var n = Conditions.Count(c => c.Enabled);
            return n == 0 ? "" : Strings.MockConditionCount(n);
        }
    }

    /// <summary>Builds the route from the edited values.</summary>
    /// <returns>The route.</returns>
    public MockRoute ToRoute() => new(Id, Name, Enabled, Method, Path, Status, Headers.ToEntries(), Body, DelayMs)
    {
        Conditions = [.. Conditions.Select(c => c.ToCondition())],
    };

    /// <inheritdoc/>
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is not (nameof(IssueText) or nameof(IsModified) or nameof(HasConditions) or nameof(ConditionsSummary)))
        {
            Touch();
        }
    }

    [RelayCommand]
    private void AddCondition() =>
        Conditions.Add(Watch(new MockConditionViewModel(new MockCondition(MockConditionSources.Header, "", MockConditionOperators.Equal, ""))));

    [RelayCommand]
    private void DeleteCondition(MockConditionViewModel condition) => Conditions.Remove(condition);

    private MockConditionViewModel Watch(MockConditionViewModel condition)
    {
        condition.Changed += (_, _) => ConditionsEdited();
        return condition;
    }

    private void ConditionsEdited()
    {
        OnPropertyChanged(nameof(HasConditions));
        OnPropertyChanged(nameof(ConditionsSummary));
        Touch();
    }

    private void Touch()
    {
        IssueText = "";
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
