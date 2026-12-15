# Troubleshooting and FAQ

Answers to the problems people meet most often, and the known limits of Yaapic 0.6.0. Each answer links to the page that explains more.

## Installing and updating

### Windows SmartScreen or macOS Gatekeeper blocks Yaapic on the first start

The builds are not code-signed unless the release notes say so, so the system asks you to confirm before the first start. On Windows,
select **More info** and then **Run anyway**. On macOS, allow the app in **System Settings**. If the app still does not open, download
it again from the Releases page and compare it with the SHA-256 checksums of the release. See
[Installation and updates](Installation-and-Updates).

### Updates do not arrive

Check these in order:

1. A copy built from source never updates, and it reports that updates are not available.
2. Open **Settings**, then **Updates**. Check that **Check for updates automatically** is on, and select **Check now**.
3. Check the **Update channel**. **Stable** offers released versions only; **Preview** also offers pre-releases.
4. Yaapic downloads an update in the background but applies it only when you restart. Select **Restart to update** in the banner.

If a check or a download fails, the banner shows the error and Yaapic keeps working with the current version. See
[Installation and updates](Installation-and-Updates#update-settings).

## Requests and variables

### A variable stays unresolved

When a variable is not defined, Yaapic still sends the request and leaves `{{name}}` as it is. A warning above the response lists the
names, for example **Unresolved variables: missingVar**. Check these:

- The names are case-sensitive: `{{baseurl}}` is not `{{baseUrl}}`.
- An environment is selected in the title bar. Without one, `{{baseUrl}}` of the sample workspace stays unresolved.
- The variable row is enabled and its name is not empty.
- The value is in the scope you expect. Point at the variable (it is amber) to create it from the popup.

See [Environments and variables](Environments-and-Variables).

### The vault is locked, or I lost my passphrase

While the vault is locked, a request that uses a secret still goes out, but the secret has no value, and a warning above the response
says **Vault is locked: secret variables are not available.** Select **Vault locked** in the status bar and enter the passphrase. A
wrong passphrase shows **Wrong passphrase** and keeps the vault locked. With the Windows account (DPAPI) option, the dialog accepts any
text, because the key comes from your Windows account.

Yaapic cannot read a vault without its key, so a lost passphrase cannot be recovered. Set up a new vault and type the secret values
again. Secrets never travel with the workspace: after you clone or copy it, the secret variables have empty values on the new computer.
See [Secrets and the vault](Secrets-and-the-Vault).

### An OAuth 2.0 request fails with a token error

Match the message to its cause:

| Message | What to do |
|---|---|
| **Get a token first: this grant needs an interactive sign-in.** | Authorization code: select **Get new token**. **Send** never opens a browser |
| **The token endpoint answered with an unexpected response (HTTP ...).** | Check the URL, client ID, secret, grant and scope. The answer must be JSON |
| **The loopback port ... is already in use.** | Free the port, or change the port of the redirect URI and of the provider registration |
| **No redirect was received within 3 minutes. Try again.** | Select **Get new token** again |

To forget a stored token, select **Clear token** in the **Auth** tab. See [Authentication](Authentication#troubleshooting).

### A client certificate is not used

Check these:

- The request is `https`. Only `https` requests use a certificate.
- The **Host pattern** matches the host (`api.example.com` or `*.example.com`, optionally with a port).
- The vault is unlocked. The certificate passphrase lives in the vault; with a locked vault the request fails with a message asking you
  to unlock it.
- The certificate list is saved in your user folder, not in the workspace, so a teammate has to add their own.

Yaapic checks the server certificate with the system trust store and has no option to skip the check. See
[Authentication](Authentication#client-certificates).

### A script times out or stops the request

One script block can run for 5 seconds and use 64 MiB. A pre-request script that fails stops the request, and the response pane says
**Pre-request script failed** with the block, the line and the message. A post-response error keeps the response. Scripts have no file
system, no timers, no `require` and no `pm` object, so a Postman script that calls `pm.environment.set(...)` stops with
`pm is not defined`. See [Scripting](Scripting#limits).

## Import, Runner and mocks

### An import loses items

The import preview lists what was not imported, with three levels: **Notes**, **Warnings** and **Skipped**. Read the warnings before you
send an imported request. Authentication that Yaapic does not have (NTLM, Hawk, OAuth 1, Akamai, WSSE), the proxy and TLS options of a
`curl` command, and requests with an unsupported method are lost or skipped. Secret values are not imported while the vault is locked.
There is no undo: to remove an import, delete the folder it created. See [Import and export](Import-and-Export#what-is-lost).

### The Runner or the command-line runner rejects my data file

A data file is CSV (a header row, commas, UTF-8) or JSON (an array of objects), up to 10 MiB, 100 000 rows and 1 000 columns. The format
comes from the extension, or from the first character when the extension is unknown. The command-line runner reports a file it cannot
read as `error: data file '<name>': ...` and exits with code 3. See [Collection runner](Collection-Runner#data-files) and
[Command-line runner](Command-Line-Runner#exit-codes).

### A secret is empty in the command-line runner

`yaapic-cli` never opens the vault. Set an environment variable named `YAAPIC_VAR_` followed by the variable name, for example
`YAAPIC_VAR_apiKey`. Without it the run starts with a warning on the standard error. See
[Command-line runner](Command-Line-Runner).

### A mock server answers 404

The `404` body names the cause. `No mock route matches GET /path` means no enabled route has that method and path. When the body lists
`unmetConditions`, a route matched the method and path but its conditions were not met: send the header or value the route expects.
If the server does not start, another program may use the port: the start fails with **Port 3000 is already in use.** Change the port.
After you select **Save** on an edited server, the app can ask **Save changes to ...?** even though the file is already saved: choose
**Don't save**. See [Mock servers](Mock-Servers).

### A monitor did not run

A monitor runs only while Yaapic is open on this computer. There is no background service. A monitor that is overdue when you open
Yaapic runs once; missed runs are not made up. Also check that the monitor is enabled and that its folder and environment still exist
(otherwise the run has the status **Error**). In 0.6.0 a monitor run does not fill in the `{{variables}}` of its environment, so a
request whose URL starts with `{{baseUrl}}` fails with `Invalid URL: http://{{baseUrl}}/...`. Use full URLs in the monitored folder.
See [Monitors](Monitors).

## Protocols

### A protocol request does not connect

- A WebSocket, SSE, Socket.IO or MQTT connection does not reconnect by itself: select **Connect** again after a drop.
- MQTT: `Could not connect: ...` means nothing answers at the address; `The broker refused the connection:` followed by a reason means
  the credentials or the client were refused. Use `mqtt://` or `tcp://` for plain TCP, and `mqtts://` or `ssl://` for TLS.
- gRPC: `http://` opens a plain connection and `https://` a TLS one, so a mismatch fails with `Server reflection failed:` and the reason.
  A server without reflection needs the `.proto` files. gRPC-Web is not supported.
- The protocol views exist on Windows only in 0.6.0.

See [WebSocket, SSE and Socket.IO](WebSocket-SSE-and-Socket-IO), [MQTT](MQTT) and [gRPC](gRPC).

## Plugins and the AI assistant

### A plugin shows Needs review

Yaapic does not run a plugin until you approve its exact files. After a `git pull`, or after a file of the plugin changed, the plugin
goes back to **Needs review**. Open **Plugins**, select it, read the reason and select **Approve**. See [Plugins](Plugins#states).

### A request signed by a plugin fails

The message names the plugin. Install it, or turn its **Enabled** switch on. In the command-line runner, a workspace plugin that you
did not approve on that machine does not run: pass `--trust-workspace-plugins` in CI. See [Plugins](Plugins#use-plugins-in-the-command-line).

### The AI assistant does nothing

It is off until you turn it on for the workspace, and it needs a model and, for a remote provider, an API key in an unlocked vault.
The panel and the settings dialog say which one is missing. See [AI assistant](AI-Assistant#turn-it-on) and
[its errors](AI-Assistant#errors).

## Your data

### Where is my data?

Your requests, environments and monitors are plain files in the workspace folder (by default `Yaapic\Default` in your user folder).
Per-user data lives outside it, in the Yaapic folder of your user data directory (`%APPDATA%\Yaapic` on Windows): the vault, your
preferences, the update settings and the client certificate list. See [Workspace and files](Workspace-and-Files#files-outside-the-workspace).

### How do I reset my preferences?

Close Yaapic and delete `preferences.json` in the Yaapic folder of your user data directory. Yaapic goes back to the defaults for the
language, the accent colour and the pane widths. To reset one pane, double-click its splitter. See
[Personalization](Personalization#where-preferences-are-stored).

### Some button states read in my Windows language

On Windows, the on and off text of a switch such as **Follow redirects** follows the language of Windows, not the language of Yaapic.
The text of a failed connection also comes from the system. Yaapic does not change either.

## Known limits in 0.6.0

- Monitors and mock servers run only while Yaapic is open.
- The macOS and Linux (Avalonia) views of the WebSocket, SSE, Socket.IO, MQTT, gRPC, GraphQL and SOAP requests, the mock route
  conditions and the detached Monitors window are not available yet. They have not been run on those systems.
- The macOS and Linux (Avalonia) [Flows](Flows) view and its run animations have not been run on those systems either.
- A monitor run does not substitute the `{{variables}}` of its environment (see above).
- There is no menu to open another workspace: start Yaapic with the `--workspace` option. See [Workspace and files](Workspace-and-Files).
- Yaapic has no option to skip TLS verification or to add your own certificate authority.
- A build from source never updates.
- [Plugins](Plugins) and the [AI assistant](AI-Assistant) are described for the Windows app only. The macOS and Linux (Avalonia) views
  of them have not been run on those systems yet. <kbd>Ctrl</kbd>+<kbd>Enter</kbd> in the assistant message box is not confirmed on
  a real keyboard.

## Not verified

These answers come from the app text and the reference pages, and were not reproduced on every system: the SmartScreen and Gatekeeper
wording, a failed update download, the authorization code sign-in, a real client-certificate (mutual TLS) request, and everything on
macOS and Linux.

## See also

- [Installation and updates](Installation-and-Updates)
- [Getting started](Getting-Started)
- [Workspace and files](Workspace-and-Files)
