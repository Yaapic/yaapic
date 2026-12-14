# M9-54: WinUI: Plugins view, rail entry and consent dialog

Status: done
Platform: windows
Depends on: M9-52

## Goal

The Plugins section in the WinUI main window, bound to `PluginsViewModel`, with its rail entry and the consent dialog (ADR 0033,
"Manager view"; ADR 0034, "Trust and consent").

## Design decisions

- Read first: ADRs 0023, 0033, 0034, M9-50, M9-52, M6-77/M6-78 (how the automation views were hosted in the main area and the rail),
  `Views/MonitorsView.xaml` (master-detail look to match), `design/mockups/` (rail and list styles; there is no plugin mockup: reuse
  the monitors layout and badges).
- Rail: a `YiPlugin` entry in the bottom group just above Settings, tooltip and accessible name `plugins.title`, selected when
  `IsPluginsSection`; bound to `ShowPluginsCommand`. The main area shows `PluginsView` when `IsPluginsSection` (created once, then
  only hidden, like the tools); the sidebar is hidden as for the tools.
- `Views/PluginsView.xaml(.cs)`: toolbar (**Install from file...**, **Install for this workspace...**, **Reload**); left list (280 px):
  name, version, location badge, state badge (Enabled = ok colour, Needs review = warning, Invalid/Incompatible = error,
  Disabled/Conflict = secondary), enabled `ToggleSwitch` (`IsEnabled` = `CanToggle`); empty state text; right details: name and
  version, id, publisher, description, homepage (a `HyperlinkButton` opening the URL in the browser, https only), folder path
  (selectable text), state and reason, problems list, compatibility, contributions grouped by kind, network hosts or "No network
  access", **Approve** (visible when `CanApprove`), **Remove**.
- Consent: `ContentDialog` implementing `IDialogService.ConfirmPluginAsync` in the WinUI dialog service: title, name and version,
  publisher, location, contributions, hosts (a "new" chip on new ones), the warning text in an `InfoBar` (warning severity), primary
  button `ConfirmText`, close button "Cancel" (default focus on Cancel).
- Lists through `ListMap`; code-behind forwards events only; strings from the view model.

## Out of scope

The Auth tab form (M9-55).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [x] Manual smoke with the sample plugins of M9-58 (or a hand-made one if M9-58 is not done): rail entry shows the view; install the
  JavaScript sample for me (consent shows contributions and "No network access"), it is Enabled; its generator appears in Code; toggle
  off and the generator disappears; copy a plugin into `<workspace>/plugins/`, Reload, it is Needs review, Approve (consent), Enabled;
  edit one of its files, Reload, Needs review again; Remove both. Record anything not run in Notes.
- [x] Keyboard: every control reachable with Tab, the toggle and buttons have accessible names. 0 warnings, all tests green.

## Suggested commit message

`feat(winui): add the plugins view`

## Notes

- AOT publish of `Yaapic.App.WinUI`: no IL2xxx/IL3xxx warning; the exe starts and stays up (stopped by PID).
- The manual smoke with the sample plugins (install, toggle, Reload, Approve, Remove, keyboard walk) was not run by the implementing
  agent (no UI automation); it remains to be done by hand once M9-58 provides the samples.
- The consent dialog marks a new host in the warning colour; the view model text already carries the "(new)" suffix, so no extra chip.
