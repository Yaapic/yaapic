using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Yaapic.Core.Auth.OAuth2;
using Yaapic.Core.Secrets;
using Yaapic.Localization;
using Yaapic.ViewModels.Protocols;
using Yaapic.ViewModels.Shell;

namespace Yaapic.ViewModels.Palette;

/// <summary>The fixed application commands of the palette; availability is evaluated each time the palette opens.</summary>
public sealed class CommandsPaletteSource : IPaletteSource
{
    private static string Category => Strings.PaletteCategoryCommand;

    private static readonly (NewRequestChoice Choice, string Slug)[] NewKinds =
    [
        (NewRequestChoice.GraphQl, "newGraphQl"),
        (NewRequestChoice.Soap, "newSoap"),
        (NewRequestChoice.WebSocket, "newWebSocket"),
        (NewRequestChoice.SocketIo, "newSocketIo"),
        (NewRequestChoice.Sse, "newSse"),
        (NewRequestChoice.Mqtt, "newMqtt"),
        (NewRequestChoice.Grpc, "newGrpc"),
    ];

    private readonly ShellViewModel _shell;
    private readonly IOAuth2TokenService? _oauth2Tokens;

    /// <summary>Creates the source.</summary>
    /// <param name="shell">The shell whose commands are offered.</param>
    /// <param name="oauth2Tokens">The OAuth 2.0 token service; the clear-tokens entry is offered only when set.</param>
    public CommandsPaletteSource(ShellViewModel shell, IOAuth2TokenService? oauth2Tokens = null)
    {
        ArgumentNullException.ThrowIfNull(shell);
        _shell = shell;
        _oauth2Tokens = oauth2Tokens;
    }

    /// <inheritdoc/>
    public IReadOnlyList<PaletteItem> GetItems()
    {
        var tabs = _shell.Tabs;
        var active = tabs.ActiveTab;
        List<PaletteItem> items = [Item("new-request", Strings.PaletteNewRequest, "Ctrl+T", () => tabs.NewTab())];
        foreach (var (choice, slug) in NewKinds)
        {
            items.Add(Item(slug, NewRequestFactory.Title(choice), null, () => tabs.NewTab(choice)));
        }

        if (active is not null)
        {
            items.Add(Item("save-request", Strings.PaletteSaveRequest, "Ctrl+S", tabs.SaveActiveCommand));
            items.Add(Item("close-tab", Strings.PaletteCloseTab, "Ctrl+W", tabs.CloseActiveCommand));
            if (active.SendCommand.CanExecute(null))
            {
                items.Add(Item("send-request", Strings.PaletteSendRequest, "Ctrl+Enter", active.SendCommand));
            }

            if (active.GenerateCodeCommand.CanExecute(null))
            {
                items.Add(Item("generate-code", Strings.PaletteGenerateCode, null, active.GenerateCodeCommand));
            }

            if (active.Response.Diff.Current is not null)
            {
                items.Add(Item("compare-response", Strings.PaletteCompareResponse, null, () => active.Response.RequestShowDiff()));
                items.Add(Item("pin-baseline", Strings.PalettePinBaseline, null, active.Response.Diff.PinCommand));
            }

            if (active.IsSending)
            {
                items.Add(Item("cancel-request", Strings.PaletteCancelRequest, "Esc", active.CancelCommand));
            }
        }

        if (tabs.Tabs.Count >= 2)
        {
            items.Add(Item("next-tab", Strings.PaletteNextTab, "Alt+Down", tabs.NextTabCommand));
            items.Add(Item("previous-tab", Strings.PalettePreviousTab, "Alt+Up", tabs.PreviousTabCommand));
        }

        items.Add(Item("new-collection", Strings.PaletteNewCollection, null, _shell.Collections.NewCollectionCommand));
        items.Add(Item("manage-environments", Strings.PaletteManageEnvironments, "Ctrl+Shift+E", () => _shell.RequestEnvironments()));
        items.Add(Item("show-collections", Strings.PaletteShowCollections, null, _shell.ShowCollectionsCommand));
        items.Add(Item("show-history", Strings.PaletteShowHistory, null, _shell.ShowHistoryCommand));
        if (!_shell.History.IsEmpty)
        {
            items.Add(Item("clear-history", Strings.PaletteClearHistory, null, _shell.History.ClearCommand));
        }

        items.Add(Item("toggle-layout", Strings.PaletteToggleLayout, null, _shell.Layout.ToggleCommand));
        items.Add(Item("toggle-console", Strings.PaletteToggleConsole, "Ctrl+`", _shell.ToggleConsoleCommand));
        items.Add(Item("clear-console", Strings.PaletteClearConsole, null, _shell.ClearConsoleCommand));
        items.Add(Item("decode-jwt", Strings.PaletteDecodeJwt, null, () => _shell.RequestJwtDecoder()));
        items.Add(Item("client-certificates", Strings.PaletteClientCertificates, null, () => _shell.RequestCertificates()));
        if (_shell.CanImportExport)
        {
            items.Add(Item("import", Strings.PaletteImport, null, () => _shell.RequestImport()));
            items.Add(Item("export-collection", Strings.PaletteExport, null, () => _shell.RequestExport(null)));
            if (active is not null && _shell.Collections.FindCollection(active.Id) is { } collection)
            {
                items.Add(Item("export-this-collection", Strings.PaletteExportThisCollection(collection.Name), null, () => _shell.RequestExport(collection.Id)));
            }
        }

        if (_shell.CanAutomate)
        {
            var node = _shell.ActiveCollectionNode();
            items.Add(Item("run-collection", Strings.PaletteRunCollection, null, () =>
            {
                if (node is not null)
                {
                    _shell.Runner!.Open(node);
                }

                _shell.RequestRunner();
            }));
            items.Add(Item("load-test", Strings.PaletteLoadTest, null, () =>
            {
                if (node is not null)
                {
                    _shell.LoadTest!.Open(node);
                }

                _shell.RequestLoadTest();
            }));
            items.Add(Item("mock-servers", Strings.PaletteMockServers, null, () => _shell.RequestMockServers()));
            items.Add(Item("monitors", Strings.PaletteMonitors, null, () => _shell.RequestMonitors()));
        }

        if (_shell.Flows is { } flows)
        {
            items.Add(new PaletteItem("command:flows", Strings.FlowsTitle, null, Category, null, _shell.RequestFlowsAsync));
            items.Add(new PaletteItem("command:new-flow", Strings.FlowsNew, null, Category, null, async () =>
            {
                await _shell.RequestFlowsAsync();
                if (flows.NewFlowCommand.CanExecute(null))
                {
                    await flows.NewFlowCommand.ExecuteAsync(null);
                }
            }));
        }

        if (_shell.Plugins is { } plugins)
        {
            items.Add(Item("plugins", Strings.PluginsTitle, null, () => _shell.RequestPlugins()));
            items.Add(new PaletteItem("command:plugins-install", Strings.PluginsInstallPalette, null, Category, null, () =>
            {
                _shell.RequestPlugins();
                return plugins.InstallCommand.ExecuteAsync(null);
            }));
        }

        if (_shell.Assistant is not null)
        {
            items.Add(Item("toggle-assistant", Strings.PaletteToggleAssistant, "Ctrl+Shift+I", _shell.ToggleAssistantCommand));
            items.Add(Item("ai-settings", Strings.PaletteAiSettings, null, () => _shell.RequestAiSettings()));
            if (_shell.IsAiReady)
            {
                items.Add(Item("new-request-from-description", Strings.PaletteNewRequestFromDescription, null, () => _shell.RequestNewRequestFromText()));
            }
        }

        if (_oauth2Tokens is not null)
        {
            items.Add(Item("clear-oauth-tokens", Strings.PaletteClearOAuthTokens, null, () => _oauth2Tokens.ClearAllTokens()));
        }

        var vault = _shell.Vault;
        switch (vault.State)
        {
            case VaultState.NotCreated:
                items.Add(Item("vault-setup", Strings.PaletteVaultSetup, null, vault.RequestSetupCommand));
                break;
            case VaultState.Locked:
                items.Add(Item("vault-unlock", Strings.PaletteVaultUnlock, null, vault.RequestUnlockCommand));
                break;
            default:
                items.Add(Item("vault-lock", Strings.PaletteVaultLock, null, vault.LockCommand));
                break;
        }

        var updates = _shell.Updates;
        // The dialog these open holds the language and accent pickers as well as the update settings.
        items.Add(Item("settings", Strings.PaletteSettings, null, updates.OpenSettingsCommand));
        items.Add(Item("change-language", Strings.PaletteChangeLanguage, null, updates.OpenSettingsCommand));
        items.Add(Item("change-accent", Strings.PaletteChangeAccent, null, updates.OpenSettingsCommand));
        if (updates.IsSupported)
        {
            items.Add(Item("check-updates", Strings.PaletteCheckUpdates, null, () =>
            {
                updates.OpenSettingsCommand.Execute(null);
                _ = updates.CheckNowCommand.ExecuteAsync(null);
            }));
        }

        if (updates.State == Updates.UpdateState.ReadyToRestart)
        {
            items.Add(Item("restart-to-update", Strings.PaletteRestartToUpdate, null, updates.RestartAndApplyCommand));
        }

        return items;
    }

    private static PaletteItem Item(string slug, string title, string? shortcut, Action action) =>
        new($"command:{slug}", title, null, Category, shortcut, () =>
        {
            action();
            return Task.CompletedTask;
        });

    private static PaletteItem Item(string slug, string title, string? shortcut, ICommand command) =>
        new($"command:{slug}", title, null, Category, shortcut, () =>
        {
            if (command is IAsyncRelayCommand asyncCommand)
            {
                return asyncCommand.ExecuteAsync(null);
            }

            command.Execute(null);
            return Task.CompletedTask;
        });
}
