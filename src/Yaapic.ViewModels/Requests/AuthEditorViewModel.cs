using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Yaapic.Core.Auth.OAuth2;
using Yaapic.Core.Plugins;
using Yaapic.Domain.Http;
using Yaapic.Localization;

namespace Yaapic.ViewModels.Requests;

/// <summary>Editable authentication of a request, convertible to and from <see cref="RequestAuth"/>.</summary>
public sealed partial class AuthEditorViewModel : ObservableObject
{
    private bool _loading;

    private readonly IPluginContributions? _plugins;
    private readonly SynchronizationContext? _context = SynchronizationContext.Current;

    // The plugin forms typed in this session, so that switching away and back restores the values.
    private readonly Dictionary<(string, string), PluginAuthViewModel> _pluginForms = [];
    private PluginAuthViewModel? _pluginForm;
    private IReadOnlyList<AuthChoiceViewModel> _choices = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsActive), nameof(SelectedChoice))]
    private AuthKind _kind;

    [ObservableProperty]
    private string _username = "";

    [ObservableProperty]
    private string _password = "";

    [ObservableProperty]
    private string _token = "";

    [ObservableProperty]
    private string _key = "";

    [ObservableProperty]
    private string _value = "";

    [ObservableProperty]
    private ApiKeyLocation _location;

    /// <summary>Initializes a new instance of the <see cref="AuthEditorViewModel"/> class without OAuth 2.0 token features.</summary>
    /// <param name="plugins">The plugin authentication methods offered next to the built-in kinds; <see langword="null"/> offers none.</param>
    public AuthEditorViewModel(IPluginContributions? plugins = null)
        : this(new OAuth2EditorViewModel(), plugins)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="AuthEditorViewModel"/> class with the OAuth 2.0 token features.</summary>
    /// <param name="tokens">Gets, clears and reports the cached token.</param>
    /// <param name="resolveSettings">Substitutes the variables of the editor's request in the OAuth 2.0 settings.</param>
    /// <param name="time">The clock and time zone of the token status text.</param>
    /// <param name="plugins">The plugin authentication methods offered next to the built-in kinds; <see langword="null"/> offers none.</param>
    public AuthEditorViewModel(IOAuth2TokenService tokens, Func<OAuth2Settings, OAuth2Settings> resolveSettings, TimeProvider time, IPluginContributions? plugins = null)
        : this(new OAuth2EditorViewModel(tokens, resolveSettings, time), plugins)
    {
    }

    private AuthEditorViewModel(OAuth2EditorViewModel oauth2, IPluginContributions? plugins)
    {
        _plugins = plugins;
        OAuth2 = oauth2;
        RebuildChoices();
        if (plugins is not null)
        {
            plugins.Changed += (_, _) =>
            {
                if (_context is null || SynchronizationContext.Current == _context)
                {
                    RebuildChoices();
                }
                else
                {
                    _context.Post(_ => RebuildChoices(), null);
                }
            };
        }

        OAuth2.Changed += OnSubEditorChanged;
        Jwt.Changed += OnSubEditorChanged;
        AwsV4.Changed += OnSubEditorChanged;
    }

    /// <summary>Raised on every property change; never raised by <see cref="Load"/>.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the authentication kinds offered by the editor.</summary>
    public static IReadOnlyList<AuthKind> Kinds { get; } = [
        AuthKind.None, AuthKind.Basic, AuthKind.Bearer, AuthKind.ApiKey, AuthKind.OAuth2, AuthKind.Jwt, AuthKind.Digest, AuthKind.AwsV4,
    ];

    /// <summary>Gets the entries of the type picker: the built-in kinds, then one per plugin method, then the placeholder of a missing plugin method.</summary>
    public IReadOnlyList<AuthChoiceViewModel> Choices => _choices;

    /// <summary>Gets or sets the selected picker entry; choosing a plugin method creates its form with the manifest defaults.</summary>
    public AuthChoiceViewModel? SelectedChoice
    {
        get => Kind == AuthKind.Plugin && _pluginForm is { } form ? _choices.FirstOrDefault(c => c.IsPlugin && c.Matches(form.PluginId, form.MethodId)) : _choices.FirstOrDefault(c => !c.IsPlugin && c.Kind == Kind);
        set
        {
            if (value is null || value == SelectedChoice)
            {
                return;
            }

            if (!value.IsPlugin)
            {
                Kind = value.Kind;
                return;
            }

            if (!_pluginForms.TryGetValue((value.PluginId, value.MethodId), out var form))
            {
                var method = value.IsUnavailable ? null : _plugins?.FindAuthMethod(value.PluginId, value.MethodId, out _);
                form = new PluginAuthViewModel(value.PluginId, value.MethodId, method, [], OnPluginFieldChanged);
                _pluginForms[(value.PluginId, value.MethodId)] = form;
            }

            Plugin = form;
            Kind = AuthKind.Plugin;
            OnPropertyChanged();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Gets the form of the selected plugin method, or <see langword="null"/> when no plugin method is selected.</summary>
    public PluginAuthViewModel? Plugin
    {
        get => _pluginForm;
        private set => SetProperty(ref _pluginForm, value);
    }

    /// <summary>Gets the OAuth 2.0 editor.</summary>
    public OAuth2EditorViewModel OAuth2 { get; }

    /// <summary>Gets the JWT editor.</summary>
    public JwtEditorViewModel Jwt { get; } = new();

    /// <summary>Gets the AWS Signature v4 editor.</summary>
    public AwsV4EditorViewModel AwsV4 { get; } = new();

    /// <summary>Gets the API key locations offered by the editor.</summary>
    public static IReadOnlyList<ApiKeyLocation> Locations { get; } = [ApiKeyLocation.Header, ApiKeyLocation.Query];

    /// <summary>Gets a value indicating whether an authentication is configured.</summary>
    public bool IsActive => Kind != AuthKind.None;

    /// <summary>Replaces the state with <paramref name="auth"/> without raising <see cref="Changed"/>.</summary>
    /// <param name="auth">The authentication to show.</param>
    public void Load(RequestAuth auth)
    {
        ArgumentNullException.ThrowIfNull(auth);
        _loading = true;
        try
        {
            _pluginForms.Clear();
            Plugin = null;
            if (auth is { Kind: AuthKind.Plugin, Plugin: { } saved })
            {
                var method = _plugins?.FindAuthMethod(saved.PluginId, saved.MethodId, out _);
                Plugin = new PluginAuthViewModel(saved.PluginId, saved.MethodId, method, saved.Fields, OnPluginFieldChanged);
                _pluginForms[(saved.PluginId, saved.MethodId)] = Plugin;
            }

            Kind = Plugin is null ? auth.Kind : AuthKind.Plugin;
            RebuildChoices();
            Username = auth.Username;
            Password = auth.Password;
            Token = auth.Token;
            Key = auth.Key;
            Value = auth.Value;
            Location = auth.Location;
            OAuth2.Load(auth.OAuth2 ?? OAuth2Settings.Default);
            Jwt.Load(auth.Jwt ?? JwtSettings.Default);
            AwsV4.Load(auth.AwsV4 ?? AwsV4Settings.Default);
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>Builds the domain authentication from the current state.</summary>
    /// <returns>The authentication.</returns>
    public RequestAuth ToAuth() => new(Kind, Username, Password, Token, Key, Value, Location)
    {
        Plugin = Kind == AuthKind.Plugin ? Plugin?.ToSettings() : null,
        OAuth2 = Kind == AuthKind.OAuth2 ? OAuth2.ToSettings() : null,
        Jwt = Kind == AuthKind.Jwt ? Jwt.ToSettings() : null,
        AwsV4 = Kind == AuthKind.AwsV4 ? AwsV4.ToSettings() : null,
    };

    private void OnPluginFieldChanged() => Changed?.Invoke(this, EventArgs.Empty);

    // Built-in kinds, the enabled plugin methods, and the placeholder of the saved method when its plugin is missing.
    private void RebuildChoices()
    {
        List<AuthChoiceViewModel> choices = [.. Kinds.Select(k => new AuthChoiceViewModel(KindText(k), k))];
        foreach (var m in _plugins?.AuthMethods ?? [])
        {
            choices.Add(new(Strings.AuthPluginChoice(m.Method.Name, m.PluginName), AuthKind.Plugin, m.PluginId, m.Method.Id));
        }

        if (_pluginForm is { IsAvailable: true } gone && !choices.Any(c => c.IsPlugin && c.Matches(gone.PluginId, gone.MethodId)))
        {
            // The plugin was disabled while its form is open: keep the typed values as plain rows.
            var plain = new PluginAuthViewModel(gone.PluginId, gone.MethodId, null, gone.ToSettings().Fields, OnPluginFieldChanged);
            _pluginForms[(gone.PluginId, gone.MethodId)] = plain;
            _pluginForm = plain;
            OnPropertyChanged(nameof(Plugin));
        }

        if (_pluginForm is { } missing && !choices.Any(c => c.IsPlugin && c.Matches(missing.PluginId, missing.MethodId)))
        {
            choices.Add(new(Strings.AuthPluginUnavailableChoice(missing.PluginId, missing.MethodId), AuthKind.Plugin, missing.PluginId, missing.MethodId, isUnavailable: true));
        }

        _choices = choices;
        OnPropertyChanged(nameof(Choices));
        OnPropertyChanged(nameof(SelectedChoice));
    }

    private static string KindText(AuthKind kind) => kind switch
    {
        AuthKind.None => Strings.BodyNone,
        AuthKind.Basic => Strings.AuthKindBasic,
        AuthKind.Bearer => Strings.AuthKindBearer,
        AuthKind.ApiKey => "API Key",
        AuthKind.OAuth2 => Strings.AuthKindOAuth2,
        AuthKind.Jwt => Strings.AuthKindJwt,
        AuthKind.Digest => Strings.AuthKindDigest,
        AuthKind.AwsV4 => Strings.AuthKindAwsV4,
        _ => kind.ToString(),
    };

    private void OnSubEditorChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

    /// <inheritdoc />
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (!_loading && e.PropertyName is not (nameof(IsActive) or nameof(Choices) or nameof(SelectedChoice) or nameof(Plugin)))
        {
            if (e.PropertyName == nameof(Kind) && Kind != AuthKind.Plugin)
            {
                Plugin = null;
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
