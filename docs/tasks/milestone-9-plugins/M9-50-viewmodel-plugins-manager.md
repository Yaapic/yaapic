# M9-50: ViewModel: plugins manager and consent

Status: todo
Platform: any
Depends on: M9-49

## Goal

`PluginsViewModel` drives the Plugins section: the list, the details, install from file, approve, enable, remove, reload, and the
consent request shown before any approval (ADR 0033, "Manager view", "Lifecycle"; ADR 0034, "Trust and consent").

## Design decisions

- Read first: ADRs 0033 and 0034, M9-49, `src/Yaapic.ViewModels/Monitors/MonitorsViewModel.cs` (master-detail, marshalling to the
  captured `SynchronizationContext`), `src/Yaapic.UI.Abstractions/IDialogService.cs` (default interface members).
- `src/Yaapic.UI.Abstractions/Plugins/PluginConsentRequest.cs` (UI.Abstractions references no other project, so plain data):
  `PluginConsentRequest(string Title, string PluginName, string Version, string Publisher, string LocationText,
  IReadOnlyList<PluginConsentLine> Contributions, IReadOnlyList<PluginConsentLine> NetworkHosts, string Warning, string ConfirmText)`
  with `PluginConsentLine(string Text, bool IsNew)`; `string PlainText` (every part as lines, for the fallback).
- `IDialogService.ConfirmPluginAsync(PluginConsentRequest request)` with a default implementation
  `ConfirmAsync(request.Title, request.PlainText)`, so both apps build and work before their dialogs (M9-54, M9-56).
- `src/Yaapic.ViewModels/Plugins/`:
  - `PluginItemViewModel`: `Id`, `Name` (manifest name, else the folder name), `Version`, `Publisher` (`Strings.PluginPublisherNotVerified(p)`
    = "{0} (not verified)"), `Description`, `Homepage`, `LocationText` ("For me" / "Workspace"), `FolderPath`, `State`, `StateText`
    (Enabled, Disabled, Needs review, Incompatible, Invalid, Conflict), `Reason`, `Problems`, `CompatibilityText` ("Yaapic {range}"),
    `Contributions` (rows: kind label "Code generator", "Importer", "Exporter", "Authentication", "Snippet" + name), `NetworkHosts`
    (rows, new ones flagged) or `NoNetworkText` "No network access", `IsEnabled` (two-way; setting it calls `SetEnabledAsync`; reverts
    on failure), `CanToggle` (`Enabled` or `Disabled`), `CanApprove` (`NeedsReview` with a manifest), `ApproveCommand`,
    `RemoveCommand`.
  - `PluginsViewModel(PluginManager manager, PluginCatalog catalog, IDialogService dialogs, ConsoleViewModel console,
    Func<bool> hasWorkspace)`: `Plugins`, `SelectedPlugin` (kept by id across reloads), `IsEmpty`, `EmptyText`, `IsBusy`,
    `InstallCommand`, `InstallForWorkspaceCommand` (can execute when `hasWorkspace()`), `ReloadCommand`, `Task LoadAsync()`; rebuilds
    on `catalog.Changed` (marshalled).
  - Install: `PickFileAsync(Strings.PluginInstallPick)` -> `PrepareInstallAsync` -> when `!CanInstall`, `ConfirmAsync("Cannot install this
    plugin", problems one per line)` with the answer ignored, and stop (`IDialogService` has no message box; no new member for this) ->
    plan warnings are appended to the consent `Warning` -> `ConfirmPluginAsync` with title "Install {0}?", "Update {0} from {1} to {2}?", "Downgrade {0} from {1} to {2}?" or
    "Reinstall {0}?" -> `InstallAsync` -> select the plugin -> console `Info` "Plugin {0} {1} installed.".
  - Approve: `ConfirmPluginAsync` with "Approve {0}?" and new hosts flagged -> `ApproveAsync`.
  - Remove: `ConfirmDeleteAsync(name)`; for a workspace plugin first `ConfirmAsync` with "This deletes the plugin from the workspace;
    commit the change to remove it for your team." -> `RemoveAsync`.
  - Errors from the manager -> console `Error` line and the item keeps its state.
  - Consent texts: `Warning` = the ADR 0034 consent text; `ConfirmText` = "Approve and enable".
- Strings (EN and FR, then regenerate `Strings.g.cs`): `plugins.title` "Plugins", `plugins.install` "Install from file...",
  `plugins.installWorkspace` "Install for this workspace...", `plugins.reload` "Reload", `plugins.empty` (ADR 0033 empty-state text),
  `plugins.approve` "Approve", `plugins.remove` "Remove", `plugins.enabled` "Enabled", the state texts, location texts, kind labels,
  titles and messages above.

## Out of scope

The shell section and palette (M9-52), the views (M9-54, M9-56).

## Acceptance criteria

- [ ] Tests in `Yaapic.ViewModels.Tests/Plugins/` with the in-memory stores, a fake reader and a recording dialog service: load lists
  plugins with every text; empty state; install new (consent shown with contributions and hosts; cancel changes nothing; confirm
  installs, selects and logs); update and downgrade titles; a package with problems shows them and does not install; install for the
  workspace disabled without a workspace; approve with a new host flagged; toggle enabled and its revert on failure; remove for me and
  for the workspace (extra confirmation); selection kept across reload; `ConfirmPluginAsync` default falls back to `ConfirmAsync`.
- [ ] Localization tests green; architecture tests green; 0 warnings, XML docs, all tests green; both apps still build.

## Suggested commit message

`feat(viewmodels): add the plugins manager view model`
