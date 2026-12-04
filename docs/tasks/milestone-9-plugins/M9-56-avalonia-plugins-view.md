# M9-56: Avalonia: Plugins view, rail entry and consent dialog

Status: todo
Platform: unix
Depends on: M9-52, M9-54

## Goal

The Avalonia Plugins section, rail entry and consent dialog, matching the WinUI view of M9-54.

## Design decisions

- Read first: M9-54 (layout and behaviour), M9-50, M9-52, the Avalonia hosting of the automation views (M6-79/M6-80),
  `src/Yaapic.App.Avalonia/Views/MonitorsView.axaml` (master-detail look to match).
- Rail entry above Settings, `PluginsView.axaml(.cs)` with the same toolbar, list, badges, toggle, empty state and details; compiled
  bindings; code-behind forwards events only. Homepage opens with the platform launcher (https only).
- Consent: a modal window owned by the main window implementing `ConfirmPluginAsync` in the Avalonia dialog service, same content and
  default focus on Cancel.

## Out of scope

The Auth tab form (M9-57).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime smoke on macOS or Linux as in M9-54; if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): add the plugins view`
