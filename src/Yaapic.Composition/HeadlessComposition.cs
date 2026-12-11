using Yaapic.Core.Auth;
using Yaapic.Core.Auth.OAuth2;
using Yaapic.Core.Http;
using Yaapic.Core.Scripting;
using Yaapic.Core.Secrets;
using Yaapic.Domain.Http;
using Yaapic.Domain.Scripting;
using Yaapic.Infrastructure.Auth;
using Yaapic.Infrastructure.Certificates;
using Yaapic.Infrastructure.Http;
using Yaapic.Infrastructure.Storage;
using Yaapic.Scripting.Lua;
using Yaapic.Scripting.QuickJs;

namespace Yaapic.Composition;

/// <summary>Wires what a headless run needs: no vault, no view model, no write to the workspace (ADR 0022).</summary>
public static class HeadlessComposition
{
    /// <summary>Creates the services of a headless run; nothing is checked on disk.</summary>
    /// <param name="workspaceRoot">The workspace root directory.</param>
    /// <param name="overrides">The <c>YAAPIC_VAR_</c> overrides; their values are redacted from script output.</param>
    /// <param name="userDataDirectory">Replaces the per-user data directory that holds user plugins and approvals; <see langword="null"/> for the real one.</param>
    /// <param name="pluginConsole">Receives the console lines of plugin calls with their origin; <see langword="null"/> drops them.</param>
    /// <returns>The services; dispose them after the run.</returns>
    /// <exception cref="ArgumentException"><paramref name="workspaceRoot"/> is blank.</exception>
    public static HeadlessRunServices Create(
        string workspaceRoot, IReadOnlyList<KeyValueEntry> overrides, string? userDataDirectory = null, Action<ConsoleEntry, string>? pluginConsole = null) =>
        Create(workspaceRoot, overrides, [new QuickJsEngine(), new LuaEngine()], null, null, userDataDirectory, pluginConsole);

    // The seam of the tests: other engines, transport and clock.
    internal static HeadlessRunServices Create(
        string workspaceRoot, IReadOnlyList<KeyValueEntry> overrides, IEnumerable<IScriptEngine> engines,
        IHttpTransport? transport = null, TimeProvider? time = null, string? userDataDirectory = null, Action<ConsoleEntry, string>? pluginConsole = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);
        ArgumentNullException.ThrowIfNull(overrides);
        ArgumentNullException.ThrowIfNull(engines);

        time ??= TimeProvider.System;
        var certificates = new ClientCertificateProvider(new FileCertificateStore(), new NoSecretVault());
        var realTransport = new HttpClientTransport(
            DefaultHttpClient.Create(), DefaultHttpClient.CreateNonRedirecting(), TimeSpan.FromSeconds(30), certificates, support: new QuicHttpVersionSupport());
        var httpTransport = transport ?? realTransport;
        IOAuth2TokenService tokens = new HeadlessTokenService(
            new OAuth2TokenService(httpTransport, new InMemoryOAuth2TokenCache(), time, new TcpLoopbackRedirectReceiver(), new HeadlessBrowser()));
                var redactor = new FixedSecretRedactor(overrides.Select(o => o.Value));
        // The plugins get their own transport (no client certificate); the catalog is not reloaded here.
        var pluginTransport = transport ?? new HttpClientTransport(DefaultHttpClient.Create(), DefaultHttpClient.CreateNonRedirecting(), TimeSpan.FromSeconds(30));
        var plugins = PluginStack.Create(workspaceRoot, userDataDirectory, pluginTransport, redactor, time, AppComposition.CreateAppInfo(), pluginConsole ?? ((_, _) => { }));
        var sender = new RequestSender(httpTransport, RequestAuthenticator.CreateDefault(httpTransport, tokens, time, plugins.AuthMethod));
        var registry = new ScriptEngineRegistry();
        foreach (var engine in engines)
        {
            registry.Add(engine);
        }

        var scripted = new ScriptedRequestSender(sender, registry, time, redactor);
        return new HeadlessRunServices(workspaceRoot, overrides, scripted, sender, registry, redactor, time, plugins.Catalog, transport is null ? [realTransport, certificates, (IDisposable)pluginTransport] : [realTransport, certificates]);
    }

    private const string NoBrowser =
        "yaapic-cli cannot open a browser: the OAuth 2.0 authorization code flow needs an interactive sign-in. "
        + "Use client credentials or password, or pass a token with YAAPIC_VAR_<name>.";

    private sealed class HeadlessBrowser : IExternalBrowser
    {
        public Task OpenAsync(Uri url, CancellationToken ct) => throw new InvalidOperationException(NoBrowser);
    }

    // A send only asks for a cached token ("get a token first" for the authorization code grant): say why none can be had here.
    private sealed class HeadlessTokenService(IOAuth2TokenService inner) : IOAuth2TokenService
    {
        public event EventHandler? TokensChanged
        {
            add => inner.TokensChanged += value;
            remove => inner.TokensChanged -= value;
        }

        public async Task<OAuth2TokenResult> GetTokenAsync(OAuth2Settings resolved, CancellationToken ct)
        {
            var result = await inner.GetTokenAsync(resolved, ct).ConfigureAwait(false);
            return result.Token is null && resolved.Grant == OAuth2Grant.AuthorizationCode ? OAuth2TokenResult.Fail(NoBrowser) : result;
        }

        public Task<OAuth2TokenResult> GetNewTokenAsync(OAuth2Settings resolved, CancellationToken ct) => inner.GetNewTokenAsync(resolved, ct);

        public OAuth2TokenStatus GetStatus(OAuth2Settings resolved) => inner.GetStatus(resolved);

        public void Clear(OAuth2Settings resolved) => inner.Clear(resolved);

        public void ClearAllTokens() => inner.ClearAllTokens();
    }

    private sealed class NoSecretVault : ISecretVault
    {
        private const string Unavailable = "The vault is not available in yaapic-cli.";

        public VaultState State => VaultState.NotCreated;

        public string? ProtectorId => null;

        public event EventHandler? StateChanged
        {
            add { }
            remove { }
        }

        public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;

        public Task CreateAsync(string protectorId, string? passphrase, CancellationToken ct) => throw new VaultException(Unavailable);

        public Task<bool> UnlockAsync(string passphrase, CancellationToken ct) => Task.FromResult(false);

        public void Lock()
        {
        }

        public bool TryGet(SecretRef secret, out string value)
        {
            value = "";
            return false;
        }

        public Task SetAsync(SecretRef secret, string value, CancellationToken ct) => throw new VaultException(Unavailable);

        public Task RemoveAsync(SecretRef secret, CancellationToken ct) => throw new VaultException(Unavailable);

        public Task RemoveOwnerAsync(SecretOwnerKind kind, Guid ownerId, CancellationToken ct) => throw new VaultException(Unavailable);

        public IReadOnlyList<string> GetSecretValues() => [];
    }
}
