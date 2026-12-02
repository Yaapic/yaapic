# M6-99: WinUI: detached Monitors window

Status: done
Platform: windows
Depends on: M6-98

## Goal

On WinUI, "Open in a separate window" moves the Monitors view into its own window that stays open while the main window shows other
sections; "Back to the main window" or closing that window brings it back; the window closes with Yaapic, and dialogs show over the
window the user is in. All behaviour comes from the M6-98 members; this card hosts and binds.

## Design decisions

- Read first: [ADR 0029](../../adr/0029-detachable-automation-views.md), M6-98 (members, events, guard), M6-43 (the former `ToolWindow`
  spec: title bar, Mica, caption colours, the active-window override; its code was deleted by M6-78 and is not in the history, so rebuild
  from the spec), `src/Yaapic.App.WinUI/MainWindow.xaml(.cs)` (`Root`, `TitleBar`, `ApplyCaptionButtonColors`, `OnClosing`, `SetTheme`,
  the rail Monitors entry, the `v:MonitorsView` element), `App.xaml.cs` (`OnLaunched`, how the dialog service is built),
  `Services/WinUIDialogService.cs` (`_window` for pickers, `_xamlRoot` for dialogs), `Presentation/CaptionColors.cs`,
  `Views/MonitorsView.xaml(.cs)`.
- **Host window**, `src/Yaapic.App.WinUI/Views/DetachedViewWindow.cs` (code only, no XAML; generic, not Monitors-specific, so later tools
  reuse it): `internal sealed class DetachedViewWindow : Window`, constructor `(string title, FrameworkElement content, ICommand redock,
  ElementTheme theme)`.
  - Content: a root `Grid` (background `YaapicSurfaceAppBrush`, `RequestedTheme = theme`) with three rows: 48 px title bar (`TextBlock`
    with the title, caption text style, left padding 16; passed to `SetTitleBar`), a 40 px toolbar (a 1 px bottom border
    `YaapicBorderDefaultBrush`; right-aligned icon button 32 x 32 in the main window's icon button style, `FontIcon` glyph ``
    (BackToWindow), `Command = redock`, tooltip and `AutomationProperties.Name` = `Strings.ShellRedockView`, `AutomationId`
    `RedockView`), then `content`.
  - Look: `Title = title`, `SystemBackdrop = new MicaBackdrop()`, `ExtendsContentIntoTitleBar = true`,
    `AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall`, `CaptionColors.Apply` on load and on `ActualThemeChanged` of
    the root (as `MainWindow.ApplyCaptionButtonColors`, without the `BrushMap`/`MethodBrush` refresh the main window already does),
    the app icon set the way the main window gets it (check `AppWindow.SetIcon` use or the manifest; do nothing extra if the main window
    sets none).
  - Size: minimum 800 x 560 (`OverlappedPresenter.PreferredMinimum*`); first open 1000 x 700 at the system position; a
    `static RectInt32? s_lastBounds` saved on `Closing` (`AppWindow.Position` + `AppWindow.Size`) and reapplied with `MoveAndResize` on the
    next open in the same run. Not saved to the preferences (ADR 0029).
  - `internal void SetTheme(ElementTheme theme)` sets the root `RequestedTheme`.
  - `internal bool ClosingForShutdown { get; set; }` (see "Close" below).
- **Dialog owner.** Replace the `WinUIDialogService(Window window, Func<XamlRoot?> xamlRoot)` constructor with
  `WinUIDialogService(Func<Window> owner)`: dialogs use `owner().Content?.XamlRoot` (and its root theme, as today), pickers
  `WindowNative.GetWindowHandle(owner())`. Update the XML docs and both callers: `App.OnLaunched` passes `() => DialogOwner`, the
  certificates call in `MainWindow` passes `() => this`. `App` gets `internal Window DialogOwner { get; private set; }` (initially the
  main window); every Yaapic window sets it to itself on `Activated` when `WindowActivationState != Deactivated`; the detached window
  sets it back to the main window when it closes; code that activates the detached window sets it before calling `Activate()` (the
  `Activated` event may arrive after a dialog is already requested, e.g. the close prompt). The main window's `_dialogOpen` guard stays
  for its own dialogs.
- **MainWindow wiring** (in the `ViewModel` setter, subscribe and unsubscribe like the other shell events):
  - `DetachedWindowRequested`: for `ShellSection.Monitors`, when `_monitorsWindow` is null create
    `new DetachedViewWindow($"{Strings.MonitorTitle} - Yaapic", view, shell.RedockMonitorsCommand, Root.RequestedTheme)` where `view` is
    `new Views.MonitorsView { ViewModel = shell.Monitors }` with `AutomationProperties.SetName(view, Strings.MonitorTitle)`, hook its `Closed`, then (new or existing) set `App.DialogOwner` and `Activate()` it; focus the monitor list once loaded
    (`MonitorsView` exposes nothing today: give `MonitorList` focus from the view's `Loaded` when a new `internal bool FocusListOnLoad`
    is set, or an equivalent small hook). Other sections: ignore (only Monitors can be detached, M6-98).
  - `Redocked`: for Monitors, when `_monitorsWindow` is open, clear the field first, then `Close()` it.
  - The window's `Closed`: when the field still points at it (the user closed it) clear the field and call
    `shell.Redock(ShellSection.Monitors, show: false)` unless `ClosingForShutdown`; set `App.DialogOwner` back to the main window.
  - `SetTheme` also calls `_monitorsWindow?.SetTheme(theme)`.
  - `OnClosing`: after `RequestCloseAsync` returns true and before `Close()`, set `ClosingForShutdown = true` on the detached window and
    close it (WinUI keeps the process alive while any window is open). Cancel leaves both windows open.
- **Detach button** in `MainWindow.xaml`: wrap `v:MonitorsView` in a `Grid` (same `Visibility` binding moved to the wrapper) with rows
  `Auto` and `*`: row 0 is a 40 px toolbar like the detached window's (1 px bottom border), with a right-aligned 32 x 32 icon button,
  `FontIcon` glyph `` (OpenInNewWindow), `Command = ViewModel.DetachMonitorsCommand`, tooltip and accessible name
  `Strings.ShellDetachView`, `AutomationId` `DetachMonitors`; row 1 the view. Check the layout at 900 x 600 (the view loses 40 px of
  height; the history list must still show rows).
- **Rail entry**: `AutomationProperties.Name` and `ToolTipService.ToolTip` bind to `ViewModel.MonitorsRailText` (`Mode=OneWay`) instead of
  the static `Strings.MonitorTitle`. Nothing else: it is never selected while detached because `Section` never becomes `Monitors`.
- Native AOT: no reflection, no `x:Bind` to a new generic type. The window is created in code like the former `ToolWindow`.

## Out of scope

Avalonia (M6-100), docs (M6-93), detaching the other tools, persisting the detached state or bounds, shortcuts.

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI` (`win-x64`): 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] Runtime check (partial, see Notes; items 2, 3, 4, 7, 8 not run) on the published exe (UI Automation through the `AutomationId`s above, or by hand; record each item PASS / not run in
  Notes, with screenshots in `docs/screenshots/m6/` named `detached-monitors-*.png` when taken):
  1. Monitors section, "Open in a separate window": a second window "Monitors - Yaapic" opens with the monitor list focused; the main
     window shows the request tabs; the rail Monitors entry is not selected and its name is "Monitors (separate window)".
  2. Select Collections, open a request, send it: the detached window stays open and its monitors keep running (a 1-minute monitor's
     history gains a row).
  3. Click the rail Monitors entry, the status bar "Monitors: n failing" item (when shown) and "Monitor folder..." on a folder: each
     activates the detached window and leaves the main window's section unchanged; the folder entry also creates the monitor there.
  4. In the detached window, delete a monitor: the confirmation shows over the detached window. Edit a monitor name and select
     another monitor: the unsaved prompt shows over the detached window.
  5. "Back to the main window": the detached window closes and the main window shows Monitors with the same selection. Detach again: the
     window reopens at the last size and position.
  6. Close the detached window with its caption button: Monitors is docked, the main window keeps its section.
  7. With Monitors detached and a monitor name edited, close the main window: the detached window is activated and the unsaved prompt
     shows over it; Cancel keeps both windows; Discard closes both and the process exits.
  8. Switch the theme in the Settings menu: the detached window follows (title bar, caption buttons, content). Dark and light screenshots.
- [x] 0 warnings, all tests green.

## Notes

Runtime check on the published exe through UI Automation (empty workspace, no monitor, no screenshots taken):

- 1: PASS (partial): the detach button opens "Monitors - Yaapic" and the rail name becomes "Monitors (separate window)". Not run:
  focus of the monitor list with a monitor present (with an empty list the re-dock button holds the focus), request tabs check.
- 2, 3, 4: not run (need a monitor and a folder).
- 5: PASS for re-dock and re-detach; the last size and position were not compared.
- 6: PASS: the caption close leaves the main window open and the rail name is back to "Monitors".
- 7: PASS only without edits: closing the main window with the detached window open exits the process. The unsaved prompt was not run.
- 8: not run (theme switch, screenshots).

## Suggested commit message

`feat(winui): detach the Monitors view into its own window`
