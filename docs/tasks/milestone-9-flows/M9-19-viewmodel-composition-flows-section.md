# M9-19: ViewModel and composition: Flows section, palette and wiring

Status: todo
Platform: any
Depends on: M9-18

## Goal

The shell knows the Flows section (rail command, palette entries, close prompts) and the app composition builds the flow store, runner
and `FlowsViewModel` (ADR 0031, "Main window section"; ADR 0023).

## Design decisions

- Read first: ADR 0023, ADR 0031; M6-41, M6-42, M6-76; `src/Yaapic.ViewModels/Shell/ShellSection.cs`, `ShellViewModel.cs`
  (`RequestCloseAsync`), `ShellViewModel.Automation.cs` (`AttachAutomation`, `Request*`, `Show*Command`, `Is*Section`),
  `src/Yaapic.ViewModels/Palette/CommandsPaletteSource.cs`, `src/Yaapic.Composition/AppComposition.cs`;
  `tests/Yaapic.ViewModels.Tests/AutomationShellTests.cs`.
- `ShellSection`: add `Flows` (documented). `ShellViewModel`: `Flows` (`FlowsViewModel?`, set by `AttachAutomation` or a new
  `AttachFlows` if the signature would grow unreasonably; follow the existing style), `IsFlowsSection`, `ShowFlowsCommand`
  (`CanExecute` when attached), `RequestFlows()` (sets the section, then `await Flows.EnsureLoadedAsync()`).
- `FlowsViewModel.OpenRequestRequested` -> the shell opens the request in a tab (the existing open path; `TabShown` brings the requests
  section back).
- Palette (`CommandsPaletteSource`): `flows` ("Flows", shows the section) and `new-flow` ("New flow", shows the section, then
  `NewFlowCommand`).
- Close (`RequestCloseAsync`): the running check also counts `Flows?.IsRunning == true`; then, before the tab prompts,
  `await Flows.ConfirmLeaveAsync()` (false cancels the close). Update `shell.closeRunning`: "A collection run, a flow run or a load test
  is still in progress. Closing Yaapic stops it and its results are lost." / "Une exécution de collection, un flux ou un test de charge
  est encore en cours. Fermer Yaapic l'arrête et ses résultats sont perdus.".
- `AppComposition`: `FileFlowStore` on the workspace, `FlowScriptRunner` and `FlowRunner` built on the same sender, chains, scope source
  and `TimeProvider` as the Runner, `FlowsViewModel` attached to the shell. Headless composition is M9-14.

## Out of scope

Views (M9-20 to M9-23).

## Acceptance criteria

- [ ] Tests in `Yaapic.ViewModels.Tests` (shell built as in `AutomationShellTests`): `ShowFlowsCommand` disabled when not attached,
  sets the section and loads the list when attached; the `flows` and `new-flow` palette entries; opening a request from the inspector
  shows the requests section with that tab; close during a flow run asks once; close with an unsaved flow asks Save/Discard/Cancel and
  Cancel keeps Yaapic open; Collections from Flows gives `Requests`.
- [ ] A composition test (or the existing composition smoke test) resolves `FlowsViewModel`.
- [ ] Localization tests green; architecture tests green, 0 warnings, XML docs, all tests green; both front-ends still build.

## Suggested commit message

`feat(viewmodels): add the Flows section to the shell`
