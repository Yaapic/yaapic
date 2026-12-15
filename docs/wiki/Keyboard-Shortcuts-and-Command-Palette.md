# Keyboard shortcuts and command palette

Yaapic has a short list of keyboard shortcuts for the actions you repeat all day, and a command palette that finds every other action, request
and environment by typing a few letters.

![The command palette with book typed: matching requests are listed first, then a command](images/25-shortcuts-palette.png)

## Keyboard shortcuts

These shortcuts are for Windows. On macOS and Linux see [Platform notes](#platform-notes).

### Tabs

| Shortcut | Action |
|---|---|
| <kbd>Ctrl</kbd>+<kbd>T</kbd> | **New request**: opens a new request tab |
| <kbd>Ctrl</kbd>+<kbd>W</kbd> | **Close tab**: closes the active request tab |
| <kbd>Alt</kbd>+<kbd>Down</kbd> | **Next tab** |
| <kbd>Alt</kbd>+<kbd>Up</kbd> | **Previous tab** |

### Requests

| Shortcut | Action |
|---|---|
| <kbd>Ctrl</kbd>+<kbd>Enter</kbd> | **Send** the request of the active tab |
| <kbd>Esc</kbd> | **Cancel request** while a request is being sent |
| <kbd>Ctrl</kbd>+<kbd>S</kbd> | **Save** the active request. It works only while a request tab is showing |
| <kbd>Ctrl</kbd>+<kbd>Space</kbd> | In a field that accepts variables, such as the URL: opens the list of variables to insert. It writes the `{{` for you when the caret is not in a variable yet |
| <kbd>Ctrl</kbd>+<kbd>.</kbd> | With the caret in a `{{variable}}`: opens the variable popup with its value and the **Edit** and **Open** links |

<kbd>Ctrl</kbd>+<kbd>Enter</kbd> and <kbd>Ctrl</kbd>+<kbd>S</kbd> are also shown on the **Send** and **Save** buttons, and <kbd>Ctrl</kbd>+<kbd>T</kbd>
on the empty state of the tab area.

### Navigation

| Shortcut | Action |
|---|---|
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>F</kbd> | Moves the focus to **Filter requests** at the top of the sidebar, so that you can type a filter |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>E</kbd> | **Manage environments**: opens the Environments dialog |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>I</kbd> | Shows or hides the [AI assistant](AI-Assistant) panel |
| <kbd>Ctrl</kbd>+<kbd>`</kbd> | **Toggle console**: shows or hides the console at the bottom of the window. The key is the one below <kbd>Esc</kbd> on a US keyboard; the shortcut may not work on layouts where that key is a dead key |

### Command palette

| Shortcut | Action |
|---|---|
| <kbd>Ctrl</kbd>+<kbd>P</kbd>, <kbd>Ctrl</kbd>+<kbd>K</kbd> or <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>P</kbd> | Open the command palette. The three shortcuts do the same |
| <kbd>Down</kbd> and <kbd>Up</kbd> | Move through the results |
| <kbd>Enter</kbd> | Run the selected result |
| <kbd>Esc</kbd> | Close the palette |

### Resizing panes with the keyboard

Select a splitter with <kbd>Tab</kbd>, then use the arrow keys. A press moves it by 16 units.

| Splitter | Keys |
|---|---|
| Between the request and the response | <kbd>Up</kbd> and <kbd>Down</kbd> (side by side layout: <kbd>Left</kbd> and <kbd>Right</kbd>), <kbd>Home</kbd> to reset |
| Console height | <kbd>Up</kbd> grows it, <kbd>Down</kbd> shrinks it, <kbd>Home</kbd> resets it |
| Sidebar, Runner list and Load test list | <kbd>Left</kbd> and <kbd>Right</kbd>, see [Personalization](Personalization#pane-widths) |

## The command palette

The palette is the quickest way to reach an action without knowing where it lives in the interface.

1. Press <kbd>Ctrl</kbd>+<kbd>K</kbd>. You can also select the magnifier at the top right of the window, named **Command palette**; its tooltip
   reads **Command palette (Ctrl+P)**.
2. Type a few letters. The palette matches them against the title of each result, ignoring case, so `nsr` finds **New SOAP request**. The
   letters must appear in that order, but not next to each other. The letters that matched are shown in the accent colour.
3. Press <kbd>Down</kbd> until the result you want is selected, then press <kbd>Enter</kbd>.

**No matching commands** shows when nothing matches. The palette lists at most 50 results. With nothing typed, it lists the five results you
ran last, then everything else. Results that match equally well are sorted by how recently you used them.

Each result carries a label on the right that tells what it is, and the shortcut of the action when it has one:

| Label | What it lists |
|---|---|
| **Request** | Every request of the workspace, with its method and URL and its folder below the name. Selecting one opens it in a tab |
| **Command** | The actions of the table below |
| **Environment** | **No environment** and **Use environment: ...** for each environment. The current one is marked **Active**. Selecting one makes it the active environment |
| **Tab** | **Go to tab: ...** for each open tab |

If a command fails, the error shows in a bar at the top of the window.

### Commands

Some commands show only when they make sense, for example **Save request** needs an open request. The last column says when.

| Command | Shortcut | Shows when |
|---|---|---|
| **New request** | <kbd>Ctrl</kbd>+<kbd>T</kbd> | Always |
| **New GraphQL request**, **New SOAP request**, **New WebSocket request**, **New Socket.IO request**, **New SSE request**, **New MQTT request**, **New gRPC request** | | Always. See [GraphQL and SOAP](GraphQL-and-SOAP), [WebSocket, SSE and Socket.IO](WebSocket-SSE-and-Socket-IO), [MQTT](MQTT) and [gRPC](gRPC) |
| **Save request** | <kbd>Ctrl</kbd>+<kbd>S</kbd> | A request tab is open |
| **Close tab** | <kbd>Ctrl</kbd>+<kbd>W</kbd> | A request tab is open |
| **Send request** | <kbd>Ctrl</kbd>+<kbd>Enter</kbd> | The active request can be sent |
| **Cancel request** | <kbd>Esc</kbd> | The active request is being sent |
| **Generate code for this request** | | The active request supports it, see [Code generation and JWT decoder](Code-Generation-and-JWT-Decoder) |
| **Compare response with previous**, **Pin response as baseline** | | The active request has a response to compare, see [Working with responses](Working-with-Responses) |
| **Next tab**, **Previous tab** | <kbd>Alt</kbd>+<kbd>Down</kbd>, <kbd>Alt</kbd>+<kbd>Up</kbd> | Two tabs or more are open |
| **New collection** | | Always |
| **Manage environments** | <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>E</kbd> | Always |
| **Toggle assistant** | <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>I</kbd> | Always |
| **AI assistant settings...** | | Always |
| **New request from description...** | | When the [AI assistant](AI-Assistant) is on and ready |
| **Plugins**, **Install plugin from file...** | | Always, see [Plugins](Plugins) |
| **Show collections**, **Show history** | | Always. They switch the sidebar |
| **Clear history** | | The history is not empty |
| **Toggle request layout (side by side or stacked)** | | Always |
| **Toggle console**, **Clear console** | <kbd>Ctrl</kbd>+<kbd>`</kbd> for the first | Always |
| **Decode JWT** | | Always. See [Code generation and JWT decoder](Code-Generation-and-JWT-Decoder) |
| **Client certificates...** | | Always. See [Authentication](Authentication) |
| **Import a collection or request...**, **Export a collection...** | | A workspace is open. See [Import and export](Import-and-Export) |
| **Export collection "..."...** | | The active tab belongs to a collection |
| **Run collection...**, **Load test...** | | Runner and load tests are available. See [Collection runner](Collection-Runner) and [Load tests](Load-Tests) |
| **Mock servers**, **Monitors** | | Same. See [Mock servers](Mock-Servers) and [Monitors](Monitors) |
| **Clear OAuth 2.0 tokens** | | The app keeps OAuth 2.0 tokens. See [Authentication](Authentication) |
| **Set up the secret vault...**, **Unlock the vault...**, **Lock the vault** | | One of them, depending on the state of the vault. See [Secrets and the vault](Secrets-and-the-Vault) |
| **Settings**, **Change language**, **Change accent colour** | | Always. All three open the Settings dialog, see [Personalization](Personalization) |
| **Check for updates** | | In the installed app only. It opens Settings and checks at once |
| **Restart to update** | | An update is downloaded and ready |

## Platform notes

On macOS the shortcuts that use <kbd>Ctrl</kbd> in the tables above use <kbd>Cmd</kbd> instead (<kbd>Cmd</kbd>+<kbd>T</kbd>,
<kbd>Cmd</kbd>+<kbd>K</kbd> and so on). <kbd>Alt</kbd> stays <kbd>Alt</kbd> (the <kbd>Option</kbd> key), and <kbd>Esc</kbd> is unchanged. On
Linux the shortcuts are the same as on Windows. The palette shows the Windows spelling of the shortcuts (<kbd>Ctrl</kbd>) on every system.

In the macOS and Linux app, <kbd>Esc</kbd> does not cancel a request that is being sent: select **Cancel** next to the **Send** button instead.
<kbd>Ctrl</kbd>+<kbd>.</kbd> was not found in the macOS and Linux app. The shortcuts are the same otherwise.

This comes from the source of the macOS and Linux app. It was not tried on those systems for this wiki. The protocol requests, the mock server
route conditions and the detached Monitors window are Windows only in 0.6.0, so their commands do not apply there.

## See also

- [Getting started](Getting-Started)
- [Personalization](Personalization)
- [Sending HTTP requests](Sending-HTTP-Requests)
- [Environments and variables](Environments-and-Variables)
