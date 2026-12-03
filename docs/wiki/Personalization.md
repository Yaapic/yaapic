# Personalization

Yaapic follows the Windows theme and lets you choose the language and the accent colour. These choices belong to you, not to a workspace:
they are never saved in the workspace files, so they do not travel with the workspace through Git.

![The Appearance section of the Settings dialog with the language list and the accent colour presets](images/24-personalization-settings.png)

## Open Settings

Use either way:

- Select the gear icon at the bottom of the rail on the left, then **Settings...**.
- Open the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>) and choose **Settings**, **Change language** or **Change accent colour**. All three
  open the same dialog, see [Keyboard shortcuts and command palette](Keyboard-Shortcuts-and-Command-Palette).

The **Appearance** section holds the language and the accent colour. The **Updates** section is described in
[Installation and updates](Installation-and-Updates). Select **Close** to leave the dialog.

## Language

**Language** offers **System default**, **English** and **Français**.

1. Open **Settings**.
2. Open the **Language** list and choose a language.
3. A note says **The language changes the next time Yaapic starts.** Select **Restart now** to restart Yaapic at once, or keep working and
   the new language applies the next time you start it.

**System default** uses French when Windows is set to French, and English otherwise. The command palette, the menus and the messages follow
the language. Some text stays in English: the names of the script API, the log lines of the script engines, the release notes, the error
messages that Windows or a library produces, and this wiki.

## Accent colour

The accent colour is the colour of the main buttons, the selected items, the focus marks and the highlighted parts of the interface. It is
teal by default.

1. Open **Settings**.
2. Select a preset circle: teal, blue, purple, pink, red, orange, green or grey. The last circle, **System accent**, uses the accent colour
   of Windows. The change applies at once.
3. To use another colour, type it in **Custom colour (#RRGGBB)**, for example `#D4A017`, and select **Apply**. The preset circles show no
   selection while a custom colour is in use.

![The List books request with the purple accent colour applied to the Send button, the selected tab and the rail](images/24-personalization-accent.png)

Yaapic adjusts the colour for you: the text on a coloured button is dark or light, whichever reads better, and coloured text is nudged until
it is easy to read on the background of the current theme. A very light or very dark custom colour therefore looks a little different from
the value you typed. Invalid text such as `zzz` is not accepted; the dialog asks for a colour like `#1FC7D4`.

## Theme

Yaapic has a light and a dark theme. By default it follows the Windows setting, so it changes when you change Windows between light and dark
mode. To change the Windows setting, open **Settings** in Windows, then **Personalization**, **Colors**, and choose **Choose your mode**.

The gear menu of the rail also lists **Dark theme**, **Light theme** and **System theme**. Choosing one changes the theme of the open
windows at once. The choice is not saved: the next time you start Yaapic it follows Windows again.

## Pane widths

Yaapic remembers the width of three resizable panes: the sidebar of the main window (requests, collections, history), the request list of
the [Collection runner](Collection-Runner) and the request list of the [Load tests](Load-Tests) view.

| Pane | Default width | Smallest | Largest |
|---|---|---|---|
| Sidebar | 272 | 200 | 440 |
| Runner request list | 360 | 280 | 520 |
| Load test request list | 360 | 280 | 520 |

Widths are in device-independent units, so they do not depend on your screen scaling.

- Drag the thin splitter at the edge of the pane.
- Or select the splitter with <kbd>Tab</kbd>, then press <kbd>Left</kbd> and <kbd>Right</kbd>. Each press moves it by 16 units.
- Double-click the splitter to go back to the default width.

The width is saved when you finish a drag or a key press. On a small window Yaapic shows less than the saved width so that the editor keeps
enough room, and the saved width comes back when the window grows.

## Where preferences are stored

The language, the accent colour, the pane widths and the target you last chose in **Generate code** are stored in a file named
`preferences.json`:

| System | Folder |
|---|---|
| Windows | `%APPDATA%\Yaapic` |
| macOS | `~/Library/Application Support/Yaapic` |
| Linux | `$XDG_DATA_HOME/Yaapic`, or `~/.local/share/Yaapic` when that variable is not set |

Delete the file to go back to the defaults. The vault, the update settings and the history are other files of the same kind, see
[Workspace and files](Workspace-and-Files).

## Platform notes

The **System accent** circle is available on Windows only. On macOS and Linux the gear menu offers **Dark**, **Light** and **System** for the
theme; the language and the accent colour work as described above. The screenshots of this wiki are taken on Windows.

## See also

- [Keyboard shortcuts and command palette](Keyboard-Shortcuts-and-Command-Palette)
- [Installation and updates](Installation-and-Updates)
- [Getting started](Getting-Started)
- [Workspace and files](Workspace-and-Files)
