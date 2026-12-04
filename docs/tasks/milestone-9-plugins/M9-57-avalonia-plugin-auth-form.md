# M9-57: Avalonia: plugin authentication form

Status: todo
Platform: unix
Depends on: M9-52, M9-55

## Goal

The Avalonia Auth tab shows plugin auth methods and their form, matching the WinUI form of M9-55.

## Design decisions

- Read first: M9-55 (layout and behaviour), M9-51, the Avalonia Auth tab (M2-23 and the M4 panes), M3-62 (secret masking).
- Same picker order and separator, warning banner, field controls (text, masked secret with reveal, multi-line, combo box); compiled
  bindings; code-behind forwards events only.

## Out of scope

The Plugins view (M9-56).

## Acceptance criteria

- [ ] AOT publish of `Yaapic.App.Avalonia` for the host RID: 0 IL2xxx/IL3xxx warnings; the exe starts and exits cleanly.
- [ ] Runtime smoke on macOS or Linux as in M9-55; if not possible, say so in Notes and tick only the build and AOT items.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`feat(avalonia): add the plugin authentication form`
