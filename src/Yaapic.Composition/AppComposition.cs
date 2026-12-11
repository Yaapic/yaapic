using System.Reflection;
using Yaapic.Core.Ai;
using Yaapic.Core.Auth;
using Yaapic.Core.Auth.OAuth2;
using Yaapic.Core.CodeGeneration;
using Yaapic.Core.Export;
using Yaapic.Core.Export.Bruno;
using Yaapic.Core.Export.Insomnia;
using Yaapic.Core.Export.OpenApi;
using Yaapic.Core.Export.Postman;
using Yaapic.Core.Flows;
using Yaapic.Core.Http;
using Yaapic.Core.Import;
using Yaapic.Core.Import.Bruno;
using Yaapic.Core.Import.Curl;
using Yaapic.Core.Import.Har;
using Yaapic.Core.Import.Insomnia;
using Yaapic.Core.Import.OpenApi;
using Yaapic.Core.Import.Postman;
using Yaapic.Core.LoadTesting;
using Yaapic.Core.Mocks;
using Yaapic.Core.Plugins;
using Yaapic.Core.Plugins.Catalog;
using Yaapic.Core.Monitors;
using Yaapic.Core.Runner;
using Yaapic.Core.Scripting;
using Yaapic.Core.Secrets;
using Yaapic.Core.Storage;
using Yaapic.Core.Updates;
using Yaapic.Domain.Scripting;
using Yaapic.Infrastructure.Ai;
using Yaapic.Infrastructure.Auth;
using Yaapic.Infrastructure.Certificates;
using Yaapic.Infrastructure.Grpc;
using Yaapic.Infrastructure.Http;
using Yaapic.Infrastructure.Import;
using Yaapic.Infrastructure.Mocks;
using Yaapic.Infrastructure.Realtime;
using Yaapic.Infrastructure.Secrets;
using Yaapic.Infrastructure.Storage;
using Yaapic.Infrastructure.Updates;
using Yaapic.Localization;
using Yaapic.Scripting.Lua;
using Yaapic.Scripting.QuickJs;
using Yaapic.UI.Abstractions;
using Yaapic.ViewModels.Ai;
using Yaapic.ViewModels.Collections;
using Yaapic.ViewModels.Console;
using Yaapic.ViewModels.Environments;
using Yaapic.ViewModels.Flows;
using Yaapic.ViewModels.History;
using Yaapic.ViewModels.Import;
using Yaapic.ViewModels.LoadTesting;
using Yaapic.ViewModels.Mocks;
using Yaapic.ViewModels.Monitors;
using Yaapic.ViewModels.Palette;
using Yaapic.ViewModels.Plugins;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Requests;
using Yaapic.ViewModels.Scripting;
using Yaapic.ViewModels.Runner;
using Yaapic.ViewModels.Settings;
using Yaapic.ViewModels.Shell;
using Yaapic.ViewModels.Tabs;
using Yaapic.ViewModels.Tools;
using Yaapic.ViewModels.Updates;
using Yaapic.ViewModels.Vault;

namespace Yaapic.Composition;

/// <summary>Wires the application object graph shared by every App project.</summary>
public static class AppComposition
{
    /// <summary>Reads the version of the running application from the entry assembly (<c>0.0.0-dev</c> when it carries none).</summary>
    /// <returns>The application information.</returns>
    public static IAppInfo CreateAppInfo() => CreateAppInfo(Assembly.GetEntryAssembly() ?? typeof(AppComposition).Assembly);

    internal static IAppInfo CreateAppInfo(Assembly assembly) =>
        new AppInfo(AppVersion.TryParse(assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion, out var version)
            ? version
            : AppVersion.Parse("0.0.0-dev"));

    /// <summary>Creates the shell view model on top of a workspace folder, creating the folder when needed.</summary>
    /// <param name="workspaceRoot">The workspace root directory.</param>
    /// <param name="dialogs">The platform dialog implementation.</param>
    /// <param name="platformProtectors">The platform key protectors; <see langword="null"/> offers the passphrase protector only.</param>
    /// <param name="userDataDirectory">Another per-user data directory for the vault file (screenshot captures); <see langword="null"/> for the real one.</param>
    /// <param name="updateDemo">Screenshot tooling only: a scripted update mode (see <see cref="UpdateDemoService"/>); <see langword="null"/> for the real update service.</param>
    /// <returns>The shell; call <see cref="ShellViewModel.InitializeAsync"/> before showing it.</returns>
    /// <exception cref="Yaapic.Core.Storage.StorageException">The workspace cannot be created.</exception>
    public static ShellViewModel CreateShell(string workspaceRoot, IDialogService dialogs, IKeyProtectorFactory? platformProtectors = null, string? userDataDirectory = null, string? updateDemo = null) =>
        updateDemo is null
            ? CreateShell(workspaceRoot, dialogs, platformProtectors, new DefaultVaultLocation(userDataDirectory), [new QuickJsEngine(), new LuaEngine()], updateSettings: new FileUpdateSettingsStore(userDataDirectory), userDataDirectory: userDataDirectory)
            : CreateShell(workspaceRoot, dialogs, platformProtectors, new DefaultVaultLocation(userDataDirectory), [new QuickJsEngine(), new LuaEngine()], updateService: new UpdateDemoService(updateDemo), updateSettings: new UpdateDemoService(updateDemo), userDataDirectory: userDataDirectory);

    // The seam of the tests: another vault location, other engines and other script limits.
    internal static ShellViewModel CreateShell(
        string workspaceRoot,
        IDialogService dialogs,
        IKeyProtectorFactory? platformProtectors,
        IVaultLocation vaultLocation,
        IEnumerable<IScriptEngine> scriptEngines,
        ScriptLimits? limits = null,
        IUpdateService? updateService = null,
        IUpdateSettingsStore? updateSettings = null,
        string? userDataDirectory = null,
        IHttpTransport? transport = null,
        TimeProvider? time = null,
        ProtocolServices? protocolServices = null,
        HttpMessageHandler? aiHandler = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);
        ArgumentNullException.ThrowIfNull(dialogs);

        Workspace.EnsureCreated(workspaceRoot);
        var requestStore = new FileRequestStore(workspaceRoot);
        var sessionStore = new FileSessionStore(workspaceRoot);
        var protectors = platformProtectors ?? new PassphraseKeyProtectorFactory();
        var vault = new FileSecretVault(workspaceRoot, vaultLocation, protectors);

        time ??= TimeProvider.System;
        var certificateStore = new FileCertificateStore(userDataDirectory);
        var certificates = new ClientCertificateProvider(certificateStore, vault);
        var versionSupport = new QuicHttpVersionSupport();
        var realTransport = new HttpClientTransport(
            DefaultHttpClient.Create(), DefaultHttpClient.CreateNonRedirecting(), TimeSpan.FromSeconds(30), certificates, support: versionSupport);
        var httpTransport = transport ?? realTransport;
        var tokens = new OAuth2TokenService(httpTransport, new InMemoryOAuth2TokenCache(), time, new TcpLoopbackRedirectReceiver(), new SystemBrowserLauncher());
        var redactor = new SecretRedactor(vault);
        var console = new ConsoleViewModel(dialogs);
        // Plugins call out through their own transport: no client certificate, no cookie (ADR 0034).
        var pluginTransport = transport ?? new HttpClientTransport(DefaultHttpClient.Create(), DefaultHttpClient.CreateNonRedirecting(), TimeSpan.FromSeconds(30));
        var appInfo = CreateAppInfo();
        var plugins = PluginStack.Create(
            workspaceRoot, userDataDirectory, pluginTransport, redactor, time, appInfo, (entry, origin) => console.AppendEntries([entry], origin));
        var authenticator = RequestAuthenticator.CreateDefault(httpTransport, tokens, time, plugins.AuthMethod);
        var sender = new RequestSender(httpTransport, authenticator);
        var protocols = new ProtocolSessionFactory(
            protocolServices ?? new ProtocolServices(
                new ClientWebSocketConnector(certificates), new HttpClientSseConnector(certificates), new MqttNetConnector(certificates),
                new GrpcNetInvoker(certificates), new FileProtoSourceReader(workspaceRoot), authenticator, time, workspaceRoot),
            dialogs);
        var codeGeneration = new CodeGenerationServices(
            new CodeGeneratorRegistry(
            [
                new CurlCodeGenerator(), new JavaScriptFetchCodeGenerator(), new PythonRequestsCodeGenerator(),
                new CSharpHttpClientCodeGenerator(), new PowerShellCodeGenerator(), new GoCodeGenerator(),
            ],
            plugins.Contributions),
            AppPreferences.CreateStore(userDataDirectory),
            dialogs);
        var reloader = new DeferredReloader();
        var vaultViewModel = new VaultViewModel(vault, protectors, reloader);

        var engines = new ScriptEngineRegistry();
        foreach (var engine in scriptEngines)
        {
            engines.Add(engine);
        }

        var scriptedSender = new ScriptedRequestSender(sender, engines, time, redactor);
        var environmentStore = new SecretAwareEnvironmentStore(new FileEnvironmentStore(workspaceRoot), vault);
        var globalsStore = new SecretAwareGlobalsStore(new FileGlobalsStore(workspaceRoot), vault);
        var collectionStore = new SecretAwareCollectionStore(new FileCollectionStore(workspaceRoot), vault);
        var environments = new EnvironmentsViewModel(environmentStore, dialogs, vaultViewModel);
        var globals = new GlobalsViewModel(globalsStore, vaultViewModel);
        VariableScopeProvider? scopes = null;
        HistoryViewModel? history = null;
        ScriptSendServices? scripting = null;
        var layout = new PaneLayoutViewModel();
        var tabs = new TabsViewModel(
            requestStore,
            dialogs,
            (definition, isNew) =>
            {
                var editor = RequestEditorViewModel.FromDefinition(definition, sender, scopes!, isNew, dialogs, scripting, tokens, codeGeneration, versionSupport, protocols);
                editor.Layout = layout;
                editor.Sent += (_, e) => _ = history!.RecordAsync(e.Request, e.Report);
                return editor;
            });
        history = new HistoryViewModel(new FileHistoryStore(workspaceRoot), TimeProvider.System, tabs, dialogs);
        var requests = new RequestListViewModel(requestStore, tabs, dialogs);
        var collections = new CollectionTreeViewModel(collectionStore, requestStore, tabs, dialogs, vaultViewModel);
        scopes = new VariableScopeProvider(environments, globals, collections);
        scripting = new ScriptSendServices(scriptedSender, new CollectionTreeScriptChainProvider(collections), console, scopes, limits);
        var updates = new UpdateViewModel(updateService ?? new VelopackUpdateService(), updateSettings ?? new FileUpdateSettingsStore(), CreateAppInfo(), TimeProvider.System, console);
        var shell = new ShellViewModel(tabs, requests, collections, history, environments, globals, sessionStore, dialogs, console, vaultViewModel, engines, updates, layout);
        reloader.Target = shell;
        shell.AttachTools(() => new CertificatesViewModel(certificateStore, vault, dialogs), () => new JwtDecoderViewModel(time));
        var importReader = AttachImportExport(shell, dialogs, vault, requestStore, collectionStore, environmentStore, globalsStore, plugins.Contributions);
        var runSource = new VariableScopeRunSource(scopes);
        var step = new RunStepExecutor(scriptedSender, new CollectionTreeScriptChainProvider(collections), runSource);
        AttachAutomation(shell, workspaceRoot, dialogs, importReader, step, runSource, scopes, console, collectionStore, environmentStore, time);
        shell.AttachFlows(new FlowsViewModel(
            new FileFlowStore(workspaceRoot), dialogs, console, step, new FlowScriptRunner(sender, engines, time, runSource, redactor), time, scopes,
            new FlowBundleSerializer(), importReader));
        shell.Own(realTransport);
        if (transport is null)
        {
            shell.Own((IDisposable)pluginTransport);
        }

        shell.AttachPlugins(new PluginsViewModel(plugins.CreateManager(appInfo, workspaceRoot, time), plugins.Catalog, dialogs, console, () => true));
        _ = new PluginSnippetSync(plugins.Contributions);
        _ = ReloadPluginsAsync(plugins.Catalog, console);
        shell.Own(certificates);
        AttachAssistant(shell, workspaceRoot, dialogs, vault, redactor, tabs, scopes, console, aiHandler);
        shell.AttachPalette(new CommandPaletteViewModel(
        [
            new CommandsPaletteSource(shell, tokens),
            new RequestsPaletteSource(collections),
            new EnvironmentsPaletteSource(environments),
            new TabsPaletteSource(tabs),
        ]));
        return shell;
    }

    // Nothing reaches the network until the user turns the assistant on and sends a message; loading the settings only reads a file (ADR 0036).
    private static void AttachAssistant(
        ShellViewModel shell, string workspaceRoot, IDialogService dialogs, ISecretVault vault, ISecretRedactor secrets, TabsViewModel tabs,
        VariableScopeProvider scopes, ConsoleViewModel console, HttpMessageHandler? handler)
    {
        var settingsStore = new FileAiSettingsStore(workspaceRoot);
        var keys = new AiKeyStore(vault);
        var factory = new HttpAiProviderFactory(handler);
        var service = new AiAssistantService(settingsStore, keys, vault, factory, TimeProvider.System);
        var contextBuilder = new AiContextBuilder(new AiRedactor(secrets));
        var contexts = new AiTaskContext(contextBuilder);
        var generator = new AiRequestGenerator(contextBuilder);
        var target = new ShellProposalTarget(tabs, scopes, dialogs);
        var dialogHost = new AssistantDialogsHost(dialogs);
        var panel = new AssistantPanelViewModel(service, contexts, () => target.State(), dialogHost, target, TimeProvider.System);
        shell.AttachAssistant(panel, new AssistantEntryPoints(service, panel, contexts, target), () => new NewRequestFromTextViewModel(generator, tabs, panel, () => target.State()));
        shell.AttachAssistantUi(dialogHost, () => new AiSettingsViewModel(service, settingsStore, keys, dialogs, vault, TimeProvider.System));
        shell.Own(factory);
        _ = LoadAsync(async () =>
        {
            await service.ReloadSettingsAsync(CancellationToken.None);
            panel.Refresh();
        }, console);
    }

    // Importers register in tie-break order of ImporterRegistry.Detect; each dialog opening gets a new view model.
    private static FileImportInputReader AttachImportExport(
        ShellViewModel shell, IDialogService dialogs, ISecretVault vault, IRequestStore requestStore,
        ICollectionStore collectionStore, IEnvironmentStore environmentStore, IGlobalsStore globalsStore, IPluginContributions plugins)
    {
        var structured = new StructuredTextReader(new VYamlTreeReader());
        var importers = new ImporterRegistry(
        [
            new PostmanCollectionImporter(), new PostmanEnvironmentImporter(), new OpenApiImporter(structured),
            new InsomniaImporter(), new HarImporter(), new BrunoImporter(), new CurlImporter(),
        ], plugins);
        var service = new ImportService(importers, new ImportApplier(requestStore, collectionStore, environmentStore, globalsStore, () => vault.State == VaultState.Unlocked));
        var inputReader = new FileImportInputReader();
        var exporters = new ExporterRegistry(
        [
            new PostmanCollectionExporter(), new PostmanEnvironmentExporter(), new OpenApiJsonExporter(),
            new OpenApiYamlExporter(), new InsomniaExporter(), new BrunoExporter(),
        ], plugins);
        var sourceReader = new ExportSourceReader(collectionStore, environmentStore, globalsStore);
        shell.AttachImportExport(
            () => new ImportViewModel(service, importers, inputReader, dialogs, shell.ReloadAsync),
            () => new ExportViewModel(exporters, sourceReader, collectionStore, environmentStore, dialogs));
        return inputReader;
    }

    // One clock for every M6 service; nothing listens or runs until the user starts it (the scheduler only ticks over saved monitors).
    private static void AttachAutomation(
        ShellViewModel shell, string workspaceRoot, IDialogService dialogs, FileImportInputReader importReader,
        RunStepExecutor step, VariableScopeRunSource runSource, VariableScopeProvider scopes, ConsoleViewModel console,
        ICollectionStore collectionStore, IEnvironmentStore environmentStore, TimeProvider time)
    {
        var runner = new RunnerViewModel(new RunnerSetupViewModel(importReader, dialogs), new CollectionRunner(step, time), console, dialogs);
        var load = new LoadTestViewModel(new RunnerSetupViewModel(importReader, dialogs), new LoadTestRunner(step, runSource, time), scopes, dialogs);

        var mockService = new MockServerService(new FileMockServerStore(workspaceRoot), new TcpMockHttpHost(time), time);
        var mocks = new MockServersViewModel(mockService, dialogs);

        var monitorStore = new FileMonitorStore(workspaceRoot);
        var runStore = new FileMonitorRunStore(workspaceRoot);
        var scheduler = new MonitorScheduler(monitorStore, runStore, collectionStore, environmentStore, runSource, step, time);
        var monitors = new MonitorsViewModel(scheduler, monitorStore, runStore, collectionStore, environmentStore, console, dialogs, time);

        shell.AttachAutomation(runner, load, mocks, monitors);
        shell.OwnAsync(mockService);
        shell.OwnAsync(scheduler);
        _ = LoadAsync(mocks.LoadAsync, console);
        _ = LoadAsync(monitors.LoadAsync, console);
        scheduler.Start();
    }

    // Start-up never fails because of plugins.
    private static async Task ReloadPluginsAsync(PluginCatalog catalog, ConsoleViewModel console)
    {
        try
        {
            await catalog.ReloadAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            console.AppendSystem(ConsoleLevel.Warn, Strings.PluginsLoadFailed(ex.Message));
        }
    }

    private static async Task LoadAsync(Func<Task> load, ConsoleViewModel console)
    {
        try
        {
            await load();
        }
        catch (Exception ex)
        {
            console.AppendSystem(ConsoleLevel.Warn, ex.Message);
        }
    }

    // The vault view model needs the reloader before the shell exists.
    private sealed class DeferredReloader : IVaultReloader
    {
        public IVaultReloader? Target { get; set; }

        public Task ReloadAsync() => Target?.ReloadAsync() ?? Task.CompletedTask;
    }
}
