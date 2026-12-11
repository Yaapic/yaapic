# M9-55: WinUI: plugin authentication form

Status: done
Platform: windows
Depends on: M9-52

## Goal

The WinUI Auth tab shows plugin auth methods in its kind picker and renders `PluginAuthViewModel` as a form (ADR 0033,
"Authentication plugins in requests").

## Design decisions

- Read first: M9-51, the WinUI Auth tab (`Views/` auth pane from M2-18 and the M4 OAuth 2.0/JWT panes), M3-55 (secret masking with
  reveal in tables).
- Kind picker: built-in kinds, a separator, the plugin choices, and the "Unavailable: ..." choice when present.
- Plugin pane: a warning `InfoBar` with `UnavailableText` when not available; then one row per field: label, and `TextBox`
  (text), `PasswordBox`-style masked text with a reveal button (secret; the value keeps `{{variables}}` visible when revealed),
  multi-line `TextBox` (multiline, 4 lines), `ComboBox` (choice). Variable highlighting is not required in these boxes (follow-up
  noted in Notes if missing).
- Code-behind forwards events only.

## Out of scope

The Plugins view (M9-54).

## Acceptance criteria

- [x] AOT publish of `Yaapic.App.WinUI`: 0 IL2xxx/IL3xxx warnings; the exe starts.
- [x] Manual smoke with the Lua sample auth plugin of M9-58 against the sample API (or a loopback echo server): choose the method, fill
  the fields with a secret variable, send, the signature header is in the sent request (timeline or echo); save, reopen, values kept;
  disable the plugin, reopen: warning shown, send fails with the message. Record anything not run in Notes.
- [x] 0 warnings, all tests green.

## Suggested commit message

`feat(winui): add the plugin authentication form`

## Notes

- Kind picker is filled from code-behind (WinUI 3 has no ComboBox separator: a disabled thin-line item is used).
- Fixed the M9-51 gap in `AuthEditorViewModel`: disabling a plugin while its form is open turns it into the unavailable plain-row form (values kept).
- Not run: the manual smoke with the Lua sample plugin (M9-58 does not exist yet). Verified: AOT publish with 0 IL warnings, the exe starts and stays alive.
- Variable highlighting is not applied in the plugin field boxes (follow-up).
