# M6-100: Avalonia: detached Monitors window

Status: todo
Platform: unix
Depends on: M6-98, M6-99

## Goal

The Avalonia counterpart of M6-99: the Monitors view can be detached into its own window on macOS and Linux (and the Avalonia build on
Windows), with the same buttons, re-dock, close and dialog-owner rules (ADR 0029).

## Design decisions

- Read first: [ADR 0029](../../adr/0029-detachable-automation-views.md), M6-98, M6-99 (the WinUI behaviour to match, and its Notes),
  M6-50 (the former `ToolWindowHost` spec, deleted by M6-80), `src/Yaapic.App.Avalonia/MainWindow.axaml(.cs)` (`TitleBar` and its
  per-OS padding, `ExtendClientAreaToDecorationsHint`, `OnClosing`, `ApplyTheme`, the rail Monitors entry, the `views:MonitorsView`
  element), `App.axaml.cs` (`TopWindow`, the `AvaloniaDialogService` owner function, `desktop.MainWindow`),
  `Services/AvaloniaDialogService.cs`, `Views/MonitorsView.axaml(.cs)`.
- **Host window**, `src/Yaapic.App.Avalonia/Views/DetachedViewWindow.cs` (code only; generic like the WinUI one):
  `internal sealed class DetachedViewWindow : Window`, constructor `(string title, Control content, ICommand redock)`.
  - Same chrome as the main window: `ExtendClientAreaToDecorationsHint = true`, `ExtendClientAreaTitleBarHeightHint = 40`, a 40 px title
    `Border` (background `YaapicSurfaceAppBrush`, the main window's per-OS padding: 80 left on macOS, 140 right on Windows, else 12) with
    the title, then a 40 px toolbar with a right-aligned icon button (`Classes="icon"` as the other icon buttons), a `PathIcon` or
    `Path` drawing "back to window" (a 24 x 24 outline square with an arrow pointing into its lower-left corner; any simple equivalent),
    `Command = redock`, `ToolTip.Tip` and `AutomationProperties.Name` = `Strings.ShellRedockView`, `AutomationId` `RedockView`; then
    `content`. `Title = title`, `Icon` = the main window's icon when it has one.
  - The theme is application-wide on Avalonia (`MainWindow.ApplyTheme` sets the app's `RequestedThemeVariant`), so the window follows it
    without code; check it.
  - Size: `MinWidth = 800`, `MinHeight = 560`; first open 1000 x 700 at `WindowStartupLocation.CenterScreen`; a static
    `(PixelPoint Position, Size Size)?` saved on `Closing` and reapplied on the next open in the same run. Not saved to the preferences.
  - Shown with `Show()` and **no owner** (an owned window stays above the main window; ADR 0029). This also keeps `TopWindow` from
    picking it while the user works in the main window.
  - `internal bool ClosingForShutdown { get; set; }`.
- **Dialog owner.** `App` gets `internal Window DialogOwner` (the main window at start); every Yaapic window sets it to itself on
  `Activated`; the detached window sets it back to the main window on `Closed`; code that activates the detached window sets it before
  `Activate()`. The service becomes `new AvaloniaDialogService(() => TopWindow(DialogOwner))` (the existing `TopWindow` still walks the
  owned modal windows of that window).
- **MainWindow wiring**, same as M6-99 (subscribe where the other shell events are subscribed, unsubscribe on a shell change):
  `DetachedWindowRequested(Monitors)` creates the window once with `new Views.MonitorsView { DataContext = shell.Monitors }`
  (accessible name `Strings.MonitorTitle`), title `$"{Strings.MonitorTitle} - Yaapic"`, `shell.RedockMonitorsCommand`, then sets
  `DialogOwner` and `Activate()`s it and focuses the monitor list once opened; `Redocked(Monitors)` clears the field then closes the
  window; the window's `Closed` clears the field and calls `shell.Redock(ShellSection.Monitors, show: false)` unless
  `ClosingForShutdown`. `OnClosing`: after `RequestCloseAsync` returns true, set `ClosingForShutdown` and close the detached window
  (the default `ShutdownMode.OnLastWindowClose` would otherwise keep the app running).
- **Detach button** in `MainWindow.axaml`: wrap `views:MonitorsView` in a `Grid` (`RowDefinitions="Auto,*"`, the `IsVisible` binding moved
  to the wrapper) with the same 40 px toolbar as the detached window and a right-aligned icon button drawing "open in new window" (an
  outline square with an arrow leaving its upper-right corner), `Command="{Binding DetachMonitorsCommand}"`, tooltip and accessible name
  `Strings.ShellDetachView`, `AutomationId` `DetachMonitors`. Compiled bindings: keep the `x:DataType` the surrounding XAML uses.
- **Rail entry**: `ToolTip.Tip` and `AutomationProperties.Name` bind to `MonitorsRailText`.
- Native AOT: compiled bindings only, no reflection; the window is code-only.

## Out of scope

WinUI (M6-99), docs (M6-93), detaching the other tools, persisting the detached state or bounds, shortcuts.

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [ ] The runtime check list of M6-99 (items 1 to 8) on the Avalonia build, on macOS or Linux when available, else on the Windows
  Avalonia build; record each item PASS / not run and the OS in Notes. On macOS also check that the traffic lights do not cover the title
  and that the detached window is not kept above the main window.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): detach the Monitors view into its own window`
