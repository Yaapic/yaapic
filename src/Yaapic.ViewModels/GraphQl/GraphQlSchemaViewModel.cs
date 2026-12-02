using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.GraphQl;
using Yaapic.Core.Http;
using Yaapic.Core.Variables;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.ViewModels.GraphQl;

/// <summary>Fetches the schema of a GraphQL endpoint by introspection and lets the user browse it; the schema lives in memory only.</summary>
public sealed partial class GraphQlSchemaViewModel : ObservableObject
{
    private readonly Func<HttpRequestDefinition> _definition;
    private readonly Func<VariableScopes> _scopes;
    private readonly RequestSender _sender;
    private readonly List<GraphQlType> _history = [];
    private GraphQlSchema? _schema;
    private GraphQlTypeRowViewModel? _selectedType;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string _searchText = "";

    /// <summary>Creates the explorer of a request.</summary>
    /// <param name="definition">Returns the current request definition, whose URL, headers and auth are used for the introspection.</param>
    /// <param name="scopes">Returns the variable scopes of the request.</param>
    /// <param name="sender">The plain sender: no scripts, and nothing is recorded in the history.</param>
    public GraphQlSchemaViewModel(Func<HttpRequestDefinition> definition, Func<VariableScopes> scopes, RequestSender sender)
    {
        _definition = definition;
        _scopes = scopes;
        _sender = sender;
    }

    /// <summary>Gets a value indicating whether a schema is loaded.</summary>
    public bool HasSchema => _schema is not null;

    /// <summary>Gets the number of types, for example "12 types"; empty without a schema.</summary>
    public string SummaryText => _schema is null ? "" : Strings.GraphQlSchemaSummary(_schema.Types.Count);

    /// <summary>Gets the query, mutation and subscription root types that exist.</summary>
    public ObservableCollection<GraphQlTypeRowViewModel> Roots { get; } = [];

    /// <summary>Gets the types matching <see cref="SearchText"/>, sorted by name.</summary>
    public ObservableCollection<GraphQlTypeRowViewModel> Types { get; } = [];

    /// <summary>Gets the fields of the selected type.</summary>
    public ObservableCollection<GraphQlFieldRowViewModel> Fields { get; } = [];

    /// <summary>Gets the input fields of the selected type.</summary>
    public ObservableCollection<GraphQlFieldRowViewModel> InputFields { get; } = [];

    /// <summary>Gets the enum values of the selected type.</summary>
    public ObservableCollection<GraphQlFieldRowViewModel> EnumValues { get; } = [];

    /// <summary>Gets or sets the selected type; selecting from the list starts a new navigation.</summary>
    public GraphQlTypeRowViewModel? SelectedType
    {
        get => _selectedType;
        set
        {
            if (!ReferenceEquals(_selectedType, value))
            {
                _history.Clear();
                Select(value);
            }
        }
    }

    /// <summary>Gets a value indicating whether <see cref="BackCommand"/> can go back.</summary>
    public bool CanGoBack => _history.Count > 0;

    /// <summary>Fetches the schema; cancellable.</summary>
    [RelayCommand(IncludeCancelCommand = true)]
    private async Task FetchAsync(CancellationToken ct)
    {
        IsLoading = true;
        Error = null;
        try
        {
            var request = _definition() with { Method = HttpMethodKind.Post, Body = RequestBody.GraphQl(GraphQlIntrospection.Query) };
            var report = await _sender.SendAsync(request, _scopes(), ct);
            if (report.Result.Failure is { } failure)
            {
                Error = failure.Kind == SendFailureKind.Canceled ? null : failure.Message;
                return;
            }

            var response = report.Result.Response!;
            if (response.StatusCode is < 200 or > 299)
            {
                Error = Strings.GraphQlSchemaHttpError(response.StatusCode);
                return;
            }

            var read = GraphQlSchemaReader.Read(Encoding.UTF8.GetString(response.Body));
            if (read.Schema is null)
            {
                Error = Strings.GraphQlSchemaError(read.Error);
                return;
            }

            Load(read.Schema);
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>Selects the type of a field, keeping the current one for <see cref="BackCommand"/>.</summary>
    /// <param name="row">The field row.</param>
    [RelayCommand]
    private void OpenFieldType(GraphQlFieldRowViewModel? row)
    {
        var target = row is null ? null : _schema?.Find(row.NamedType);
        if (target is null)
        {
            return;
        }

        if (_selectedType is { } current)
        {
            _history.Add(current.Type);
        }

        Select(new GraphQlTypeRowViewModel(target));
    }

    /// <summary>Goes back to the previously selected type.</summary>
    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back()
    {
        var previous = _history[^1];
        _history.RemoveAt(_history.Count - 1);
        Select(new GraphQlTypeRowViewModel(previous));
    }

    partial void OnSearchTextChanged(string value) => RefreshTypes();

    private void Load(GraphQlSchema schema)
    {
        _schema = schema;
        _history.Clear();
        Roots.Clear();
        foreach (var name in new[] { schema.QueryType, schema.MutationType, schema.SubscriptionType })
        {
            if (name is not null && schema.Find(name) is { } root)
            {
                Roots.Add(new(root));
            }
        }

        RefreshTypes();
        Select(null);
        OnPropertyChanged(nameof(HasSchema));
        OnPropertyChanged(nameof(SummaryText));
    }

    private void RefreshTypes()
    {
        Types.Clear();
        if (_schema is null)
        {
            return;
        }

        var q = SearchText.Trim();
        foreach (var t in _schema.Types.OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            if (q.Length == 0 || Has(t.Name, q) || t.Fields.Any(f => Has(f.Name, q)))
            {
                Types.Add(new(t));
            }
        }
    }

    private static bool Has(string text, string q) => text.Contains(q, StringComparison.OrdinalIgnoreCase);

    private void Select(GraphQlTypeRowViewModel? row)
    {
        SetProperty(ref _selectedType, row, nameof(SelectedType));
        Fields.Clear();
        InputFields.Clear();
        EnumValues.Clear();
        if (row is not null)
        {
            foreach (var f in row.Type.Fields)
            {
                Fields.Add(new(f.Name, ArgsText(f.Args), f.Type, f.Description, f.IsDeprecated, f.DeprecationReason));
            }

            foreach (var i in row.Type.InputFields)
            {
                InputFields.Add(new(i.Name, "", i.Type, i.Description, false, null));
            }

            foreach (var e in row.Type.EnumValues)
            {
                EnumValues.Add(new(e.Name, "", null, e.Description, e.IsDeprecated, null));
            }
        }

        OnPropertyChanged(nameof(CanGoBack));
        BackCommand.NotifyCanExecuteChanged();
    }

    private static string ArgsText(IReadOnlyList<GraphQlInputValue> args) => args.Count == 0
        ? ""
        : "(" + string.Join(", ", args.Select(a => $"{a.Name}: {a.Type.Display()}" + (a.DefaultValue is null ? "" : " = " + a.DefaultValue))) + ")";
}
