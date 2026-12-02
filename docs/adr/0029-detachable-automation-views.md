# ADR 0029: Detachable automation views (Monitors first)

Status: Accepted

See also: [ADR 0023](0023-automation-views-in-main-window.md) (automation views in the main window, amended here),
[ADR 0021](0021-monitors.md) (monitors). Cards M6-98 to M6-100 implement this ADR for the Monitors view; M6-93 documents it.

## Context

Since ADR 0023 the Runner, Load test, Mock servers and Monitors views show in the main window in place of the request tabs, and
only one of them at a time. The product owner asked on 2026-12-02: "When on the Monitors screen, be able to undock (detach) it into
its own window, so it stays open while I go back to other screens in the main window." The view models already live for the whole
session (`ShellViewModel.AttachAutomation`, M6-41) and monitors run while Yaapic is open whatever is shown (ADR 0021), so only the
hosting changes. ADR 0023 removed the M6-43/M6-50 tool windows and the dialog services' active-window override and listed "open in
a separate window" as out of scope; this ADR brings back one secondary window, opt-in, for Monitors only.

## Options considered

1. **Do nothing; the user switches rail entries.** Rejected: the request is to watch monitors while editing requests.
2. **Show Monitors in a side panel of the main window.** Rejected: the main window is 900 dip wide at the minimum; the Monitors
   view needs about 800 dip (list + editor + history).
3. **Bring back the always-separate tool windows of M6-43/M6-50.** Rejected: ADR 0023 chose the main window on purpose.
4. **An opt-in detached window per view, sharing the same view model (chosen).** "Open in a separate window" on the view, "Back to
   the main window" in the detached window; the shell knows which sections are detached; the platform hosts a second view bound to
   the same view model.

## Native AOT risks

None new. The secondary window is a plain `Window` built in code (WinUI) or a plain `Window` subclass (Avalonia), as the M6-43 and
M6-50 hosts were (both passed the AOT publish). No reflection, no package.

## Decision

- **Which views.** `ShellViewModel.CanDetach(ShellSection section)` is `true` for `ShellSection.Monitors` only. The mechanism (the
  shell's detached set, the event, the platform host window) is generic over `ShellSection`, so Runner, Load test and Mock servers
  can be made detachable later by returning `true` for them and adding their buttons; that is **not** done now.
- **One view model.** The detached window shows a **new** view (`MonitorsView`) bound to the **same** `ShellViewModel.Monitors`. The
  main-window view stays in the tree, hidden. Selection, edits, the dirty state and the history are in the view model, so they carry
  over; the scroll position and column widths of the view do not (WinUI cannot move an element to another window's `XamlRoot`).
- **Shell state (ViewModels).** `IsDetached(ShellSection)`, `IsMonitorsDetached`, `Detach(ShellSection)`,
  `Redock(ShellSection, bool show)`, the commands `DetachMonitorsCommand` / `RedockMonitorsCommand`, and two events:
  `DetachedWindowRequested` (the platform opens the window of that section, or activates it when open) and `Redocked` (the platform
  closes it when open). A detached section is never the value of `Section`: setting `Section` to a detached section keeps the previous
  section and raises `DetachedWindowRequested` instead. So every entry point that shows Monitors (rail entry, palette, folder menu
  "Monitor folder...", status bar "Monitors: n failing") activates the detached window and leaves the main window as it is.
- **Detach.** "Open in a separate window" (icon button at the top right of the Monitors view in the main window). The main window
  goes back to `Requests` (the active tab as before) and the detached window opens and is activated.
- **Main window while detached.** No placeholder: the main area never shows Monitors. The Monitors rail entry stays, is never shown
  as selected, and its tooltip and accessible name become "Monitors (separate window)"; clicking it activates the detached window.
- **Re-dock.** "Back to the main window" (icon button at the top right of the detached window) closes the window and shows Monitors in
  the main window. Closing the detached window (caption button, Alt+F4) also re-docks but does **not** change the main window's
  section. Neither asks about unsaved monitor edits: they stay in the view model (as when switching rail sections, M6-94).
- **Closing Yaapic.** Only the main window's close ends the app. Its prompts run as before (run or load test in progress, unsaved
  tabs, unsaved mock server) plus a new one: unsaved monitor edits ask Save / Discard / Cancel (`MonitorsViewModel.ConfirmLeaveAsync`,
  the same extraction M6-94 made for mocks), after the mock prompt. Before that prompt the shell sets `Section = Monitors`, which
  activates the detached window when Monitors is detached, so the prompt shows over what the user edits. When the close is
  confirmed, the platform closes the detached window without re-docking; Cancel leaves both windows open.
- **Dialogs and pickers** (delete confirmation, unsaved prompt) are owned by the Yaapic window the user last activated: each platform
  tracks the last activated window (main or detached) and its dialog service uses it. It falls back to the main window when the
  detached window is closed.
- **Look.** The detached window copies the main window's look: Mica and the token caption-button colours on WinUI, the same title
  bar treatment on Avalonia, the same theme (it follows the main window's theme when it changes), the accent and the language (fixed
  at start-up). Title "Monitors - Yaapic". Default size 1000 x 700 dip, minimum 800 x 560, placed by the system the first time; within
  a session a new detach reuses the last size and position. On Avalonia the window has **no owner** (an owned window stays above the
  main window, which defeats the purpose).
- **Persistence.** None: Yaapic always starts with Monitors docked (as `Section` is not saved, ADR 0023), and the window bounds are not
  saved in the preferences.
- **Monitors keep running.** The scheduler is not touched; it runs while Yaapic is open, docked or detached.
- **Keyboard and accessibility.** Both buttons are reachable with Tab, have a tooltip and an accessible name equal to their text
  ("Open in a separate window", "Back to the main window"). The detached window has its title as accessible name, focuses the monitor
  list when it opens, and has no shortcuts of its own (the main window's shortcuts stay in the main window; ADR 0023 has no tool
  shortcuts either).
- **Both front-ends.** Same behaviour on WinUI (Windows) and Avalonia (macOS, Linux).

### Out of scope

Detaching the Runner, Load test or Mock servers views (the mechanism allows it, later cards wire it), more than one detached window per
view, saving the detached state or window bounds across launches, keyboard shortcuts for detach and re-dock, dragging a view out of the
main window.
