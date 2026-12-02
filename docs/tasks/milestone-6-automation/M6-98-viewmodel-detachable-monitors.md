# M6-98: ViewModel: detach and re-dock state for the Monitors view

Status: todo
Platform: any
Depends on: M6-97

## Goal

The shell knows which automation sections are detached into their own window and tells the platform when to open, activate or close
that window, and closing Yaapic asks about unsaved monitor edits, so the WinUI and Avalonia cards (M6-99, M6-100) only host and bind.

## Design decisions

- Read first: [ADR 0029](../../adr/0029-detachable-automation-views.md) (every rule below comes from it), ADR 0023,
  `src/Yaapic.ViewModels/Shell/ShellViewModel.Automation.cs` (`Section`, `Request*`, `Show*Command`, `AttachAutomation`, `Forward`),
  `ShellViewModel.cs` (`RequestCloseAsync`: the mock prompt added by M6-94), `src/Yaapic.ViewModels/Monitors/MonitorsViewModel.cs`
  (`SelectMonitorAsync`, `SaveEditedAsync`, `IsDirty`), M6-94 (`MockServersViewModel.ConfirmLeaveAsync`, the pattern to copy).
- In `ShellViewModel.Automation.cs` (all public members get XML docs):
  - `private readonly HashSet<ShellSection> _detached = [];`
  - `public static bool CanDetach(ShellSection section) => section == ShellSection.Monitors;` (doc: "only Monitors for now; ADR 0029
    lets the other tools join later").
  - `public bool IsDetached(ShellSection section) => _detached.Contains(section);`
  - `public bool IsMonitorsDetached => IsDetached(ShellSection.Monitors);`
  - `public string MonitorsRailText => IsMonitorsDetached ? Strings.MonitorDetachedRail : Strings.MonitorTitle;` (tooltip and accessible
    name of the rail entry).
  - `public event EventHandler<ShellSection>? DetachedWindowRequested;` (doc: "the platform opens the window of the section, or activates
    it when it is open") and `public event EventHandler<ShellSection>? Redocked;` (doc: "the platform closes the window of the section
    when it is still open").
  - `public void Detach(ShellSection section)`: `ArgumentException` when `!CanDetach(section)`; does nothing when `!CanAutomate`. When
    not yet detached: add it, raise the property changes (`IsMonitorsDetached`, `MonitorsRailText`), and when `Section == section` set
    `Section = ShellSection.Requests` (the active tab is unchanged). In every case then raise `DetachedWindowRequested(section)` (so a
    second call only activates the window).
  - `public void Redock(ShellSection section, bool show)`: does nothing when not detached. Remove it, raise the same property changes,
    raise `Redocked(section)`, then `Section = section` when `show`. The platform calls `Redock(section, show: false)` when the user closes
    the window; the "Back to the main window" button uses `show: true`.
  - Guard, the single place that keeps a detached section out of the main area: `partial void OnSectionChanged(ShellSection oldValue,
    ShellSection newValue)`: when `IsDetached(newValue)`, set `Section = oldValue` and raise `DetachedWindowRequested(newValue)`.
    `oldValue` is never detached (`Detach` moves `Section` away first), so this does not loop. Every existing path (rail
    `ShowMonitorsCommand`, palette, `MonitorFolderCommand`, status bar item, `RequestMonitors`) goes through `Section` and needs no change.
    If the generated `OnSectionChanged` partial already exists, extend it.
  - Commands: `[RelayCommand(CanExecute = nameof(CanAutomate))] private void DetachMonitors() => Detach(ShellSection.Monitors);` and
    `[RelayCommand] private void RedockMonitors() => Redock(ShellSection.Monitors, show: true);`. Add
    `DetachMonitorsCommand.NotifyCanExecuteChanged()` in `AttachAutomation` next to the other commands.
- `MonitorsViewModel`: extract the Save / Discard / Cancel `switch` of `SelectMonitorAsync` into a public `Task<bool> ConfirmLeaveAsync()`
  (doc: "asks about unsaved edits of the selected monitor; `true` when the caller may go on"): returns `true` at once when not dirty or no
  monitor is selected, `false` on Cancel or a failed save. `SelectMonitorAsync` calls it; behaviour unchanged.
- `ShellViewModel.RequestCloseAsync`: right after the mock block, `if (Monitors is { IsDirty: true }) { Section = ShellSection.Monitors; if
  (!await Monitors.ConfirmLeaveAsync()) return false; }`. When Monitors is detached the guard above turns this into a
  `DetachedWindowRequested` (the platform activates the detached window, so the prompt is about what the user sees). Today unsaved monitor
  edits are lost silently on close (the gap M6-94 left open).
- Strings (`src/Yaapic.Localization/strings.en.json` and `strings.fr.json`, keep the key order of the neighbours):
  - `monitor.detachedRail`: "Monitors (separate window)" / "Monitors (fenêtre séparée)" (the French catalogue keeps "Monitors").
  - `shell.detachView` (`Strings.ShellDetachView`): "Open in a separate window" / "Ouvrir dans une fenêtre séparée".
  - `shell.redockView` (`Strings.ShellRedockView`): "Back to the main window" / "Revenir dans la fenêtre principale".
  The last two are generic so the other tools can reuse them later. The window title is composed by the platform as
  `$"{Strings.MonitorTitle} - Yaapic"` (no key).
- No change to `MonitorScheduler`, the stores or the session file: nothing about detaching is saved (ADR 0029, "Persistence").

## Out of scope

Views and windows (M6-99 WinUI, M6-100 Avalonia), docs (M6-93), detaching the other tools, persisting the detached state.

## Acceptance criteria

- [ ] Tests in `tests/Yaapic.ViewModels.Tests/AutomationShellTests.cs` (tools attached as in the existing tests), each event counted with a
  handler:
  - `CanDetach` is true for `Monitors` only; `Detach(ShellSection.Runner)` throws `ArgumentException`; without the tools attached
    `Detach(Monitors)` does nothing and raises nothing, and `DetachMonitorsCommand.CanExecute` is false.
  - From `Section == Monitors`, `Detach(Monitors)` sets `IsMonitorsDetached`, `Section == Requests`, the active tab unchanged, one
    `DetachedWindowRequested(Monitors)`, `MonitorsRailText == Strings.MonitorDetachedRail`; a second `Detach` raises the event again and
    changes nothing else. From `Section == Runner`, `Detach(Monitors)` keeps `Runner`.
  - While detached, `ShowMonitorsCommand`, `RequestMonitors()`, `MonitorFolderCommand` (a folder node) and `Section = Monitors` each leave
    `Section` unchanged (Requests, or Runner when it was Runner) and raise `DetachedWindowRequested(Monitors)`; `MonitorFolderCommand` still
    creates the monitor.
  - `Redock(Monitors, show: true)` clears `IsMonitorsDetached`, raises `Redocked(Monitors)` and sets `Section == Monitors`;
    `Redock(Monitors, show: false)` keeps the section; `Redock` when not detached raises nothing; `RedockMonitorsCommand` equals
    `Redock(Monitors, show: true)`.
  - `RequestCloseAsync` with a dirty monitor (the fake dialog service): asks once, returns false on Cancel, saves the monitor on Save
    (store updated) and returns true, returns true on Discard; while detached it raises `DetachedWindowRequested(Monitors)` and `Section`
    is not `Monitors`; docked it sets `Section == Monitors`; no prompt when the monitor is clean.
- [ ] Tests in `tests/Yaapic.ViewModels.Tests/Monitors/MonitorsViewModelTests.cs`: `ConfirmLeaveAsync` returns true without a prompt when
  clean or with no selection, and follows Save / Discard / Cancel when dirty (a failed save returns false and keeps `IsDirty`).
- [ ] Both string files have the three keys; the localization generator and its tests pass.
- [ ] Architecture tests green, 0 warnings, XML docs on the new public members, all tests green.

## Suggested commit message

`feat(viewmodels): detach and re-dock the Monitors view`
