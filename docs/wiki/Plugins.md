# Plugins

A plugin adds something to Yaapic that is not built in: a code generation target, an import or export format, an authentication method
or ready-made script snippets. A plugin is a small folder with a `plugin.yaml` file and, when it contains code, one JavaScript or Lua
script. Yaapic runs that code in a sandbox and asks you to approve each plugin before it runs.

**Before you start:** a plugin package (a `.yaapic-plugin` file) or a plugin folder. To try one, build a package from the samples
described in [Write a plugin](#write-a-plugin).

## What a plugin can add

| Kind | Shown in the consent dialog as | Where you use it |
|---|---|---|
| Code generator | **Code generator** | A new language in the **Language** list of the **Generate code** dialog ([Code generation](Code-Generation-and-JWT-Decoder)) |
| Importer | **Importer** | A new source in the import dialog, detected from the file you choose ([Import and export](Import-and-Export)) |
| Exporter | **Exporter** | A new entry in the **Format** list of the export dialog |
| Authentication method | **Authentication** | A new entry in the **Type** list of the **Auth** tab ([Authentication](Authentication#plugin-methods)) |
| Snippets | **Snippet** | Entries in the **Snippets** list of the script editor ([Scripting](Scripting#autocompletion-and-snippets)) |

A plugin entry in a list shows the plugin name in brackets, for example **HTTPie (HTTPie sample)** or **HMAC signature (HMAC sample)**.

A plugin cannot read your files, your variables or your vault, start a program, change the interface or run on its own. It runs only
when you use what it added. Plugins are written in JavaScript or Lua, the same two languages as [scripts](Scripting). This version has
no plugin registry, no signing, and no plugin that runs as a separate program.

## Open the Plugins view

Select **Plugins** in the rail at the left of the window, or open the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>) and choose
**Plugins**. The list shows every plugin found, with its version, where it is installed and a state. Select one to see its details:
id, publisher, description, homepage, folder, what it **Contributes**, its **Network access** and any **Problems**.

With no plugin installed the view reads **No plugins installed. Install a .yaapic-plugin file or add one to the workspace plugins
folder.** Select **Reload** to read the folders again after you changed a file by hand.

## Install a plugin

A plugin lives in one of two places:

| Location | Label | Where the folder is | Who gets it |
|---|---|---|---|
| For you | **For me** | `%APPDATA%\Yaapic\plugins\<plugin id>` | You, in every workspace |
| For a workspace | **Workspace** | `plugins/<plugin id>` inside the workspace folder | Everyone who clones the workspace, after each of them approves it |

1. Open the **Plugins** view.
2. Select **Install from file...** to install for yourself, or **Install for this workspace...** to put the plugin in the open
   workspace. The second button needs an open workspace.
3. Choose the `.yaapic-plugin` file in the **Choose a plugin package** window.
4. Read the dialog. Its title is **Install {name}?**, or **Update {name} from {old} to {new}?** or **Downgrade...** when the plugin is
   already installed. It lists the plugin name and version, the publisher with **(not verified)**, the location, what the plugin
   contributes and its network hosts (see [Approval and permissions](#approval-and-permissions)).
5. Select **Approve and enable** to install it, or **Cancel** to change nothing.

The palette command **Install plugin from file...** does the same as step 2 for the **For me** location.

A package is a ZIP file. Yaapic refuses a package with more than 200 files, more than 10 MiB in total, a file over 5 MiB, a missing
`plugin.yaml`, unsafe file names or symbolic links, and says why in the **Cannot install this plugin** dialog.

A plugin folder can also arrive without Yaapic installing it: you copied a folder into `plugins/`, or a `git pull` brought a plugin in
the workspace. Such a plugin does not run until you approve it.

## Approval and permissions

No plugin code runs before you approve it. Approval is stored per user and per workspace in `%APPDATA%\Yaapic\plugins.json`, outside
the workspace, so a workspace cannot approve its own plugins.

Approval is tied to the exact files of the plugin version. Change one byte, add or remove a file, and the plugin goes back to **Needs
review** until you approve it again.

The consent dialog warns: "Plugins run code inside Yaapic. Approve only plugins you trust." Every publisher shows as **(not
verified)**: Yaapic checks nothing about who made a plugin, so read what it asks for.

### Network access

A plugin has no network access by default. It can ask for one permission, `network`, with a list of hosts. The dialog shows **No
network access** or the hosts, and marks hosts that were not approved before with **(new)**. A host pattern is one of:

| Pattern | Matches |
|---|---|
| `api.example.com` | That host, any port |
| `api.example.com:8443` | That host on that port only |
| `*.example.com` | Any sub-domain of `example.com`, at any depth, but not `example.com` itself |
| `203.0.113.7` or `[2001:db8::1]` | An IP address |

Only an authentication method can use the network, to send a request to a host you approved. Code generators, importers and
exporters never have network access, even when the plugin lists hosts. Calls must use `https`; `http` works only for `localhost`,
`127.0.0.1` and `[::1]`. Redirects are not followed, and Yaapic's cookies and client certificates are not sent. A call to another host
fails with **The plugin {id} is not allowed to reach {host}.** and a warning in the **Console**.

**Warning:** an authentication plugin sees the request it signs and the values of its own fields, and can send them to the hosts you
approved. Approve such a plugin only when you trust its author.

## States

The state shows as a badge in the list and in the details.

| State | What it means | What to do |
|---|---|---|
| **Enabled** | Approved and on | Nothing |
| **Disabled** | Approved, but switched off | Turn **Enabled** on to use it |
| **Needs review** | Not approved yet, changed since you approved it, or asking for new network hosts. The details give the reason: **Not approved yet.**, **Changed since you approved it.**, **Asks for new network hosts.** or **Open the workspace to approve its plugins.** | Read it, then select **Approve** |
| **Incompatible** | The plugin needs another plugin API version or another Yaapic version (**Needs Yaapic {0}; this is {1}.**) | Update Yaapic or get another version of the plugin |
| **Invalid** | The folder or `plugin.yaml` breaks a rule. **Problems** lists each one | Fix the plugin, then **Reload** |
| **Conflict** | A workspace plugin has the same id as one installed for you. Your copy is used (**Also installed for you; your copy is used.**) | Remove one of them |

## Enable, disable and remove

- Turn the **Enabled** switch of a plugin off to stop using it without deleting it. What it added disappears from the lists. A
  request that is signed by a disabled authentication plugin fails with **The plugin {id} that signs this request is not installed or
  not enabled.**
- Select **Remove** and confirm to delete the plugin folder. Removing a workspace plugin deletes it from the workspace: commit the
  change to remove it for your team too.
- To update a plugin, install the newer package again with the same button. The dialog title says **Update**.

## Limits

Each call runs in a fresh sandbox on its own thread, with no file system, no module loader and no timers. A call that goes over a
limit ends with a failure and Yaapic keeps running.

| Call | Time | Memory | Network calls | Result size |
|---|---|---|---|---|
| Code generator | 2 s | 64 MiB | 0 | 1 MiB |
| Importer detection | 1 s | 64 MiB | 0 | 1 KiB |
| Import | 15 s | 128 MiB | 0 | 20 MiB |
| Export | 15 s | 128 MiB | 0 | 20 MiB |
| Authentication method | 10 s | 64 MiB | 10 | 64 KiB |

A plugin can write at most 200 console lines of 8,192 characters per call. It receives at most 20 MiB of input, and a network response
is read up to 5 MiB. A slow plugin delays the action that called it, up to its limit.

When a plugin fails, you see the failure where you used it: the code pane of the **Generate code** dialog shows it as a comment, an
import or export reports **The plugin {id} failed: {message}**, and a send reports **The plugin {id} could not sign the request:
{message}**.

## Use plugins in the command line

[`yaapic-cli`](Command-Line-Runner#plugins) has two commands for plugin authors, and its `run` command takes two plugin options:

```text
yaapic-cli plugin validate <folder|file.yaapic-plugin>
yaapic-cli plugin pack <folder> [--output <file>]
yaapic-cli run <workspace> --folder <path> --no-plugins
yaapic-cli run <workspace> --folder <path> --trust-workspace-plugins
```

`plugin validate` prints `OK <id> <version>` for a valid plugin, or one problem per line. `plugin pack` validates the folder, writes
`<id>-<version>.yaapic-plugin` (or the `--output` file) and prints the path and the content hash of the package.

## Write a plugin

The two samples of the repository are the shortest way in: `samples/plugins/httpie` (JavaScript) and `samples/plugins/hmac-auth`
(Lua). Each has a `README.md`.

### The folder

A plugin folder is named after the plugin id and holds `plugin.yaml` at its root, plus the script it names:

```text
dev.yaapic.samples.httpie/
  plugin.yaml
  main.js
```

### The manifest

This is the `plugin.yaml` of the HTTPie sample:

```yaml
apiVersion: 1
id: dev.yaapic.samples.httpie
name: HTTPie sample
version: 1.0.0
publisher: Yaapic samples
description: Generates HTTPie commands and adds two script snippets (JavaScript sample plugin).
license: MIT
engines:
  yaapic: ">=0.6.0"
runtime:
  language: javascript
  entry: main.js
contributes:
  codeGenerators:
    - id: httpie
      name: HTTPie
      editorLanguage: shell
      function: generateHttpie
  snippets:
    - prefix: statusok
      name: Test that the status is 200
      phase: postResponse
      javascript: |
        yaapic.test("Status is 200", () => {
            yaapic.response.to.have.status(200);
        });
      lua: |
        yaapic.test("Status is 200", function()
            yaapic.response.to.have.status(200)
        end)
```

| Key | Required | Rule |
|---|---|---|
| `apiVersion` | Yes | `1` |
| `id` | Yes | Lower-case reverse-DNS text such as `com.example.acme`, 3 to 100 characters. The folder has the same name |
| `name` | Yes | 1 to 60 characters |
| `version` | Yes | A version such as `1.0.0` |
| `publisher` | Yes | Text shown with **(not verified)** |
| `description` | No | Up to 300 characters |
| `homepage` | No | An absolute `https` URL |
| `license` | No | Up to 60 characters |
| `engines.yaapic` | Yes | The Yaapic versions it works with, such as `">=0.6.0"` |
| `runtime.language` | With code | `javascript` or `lua` |
| `runtime.entry` | With code | The script, a relative path ending in `.js` or `.lua` to match the language |
| `permissions.network` | No | Up to 20 host patterns. No other permission exists |
| `contributes` | No | `codeGenerators`, `importers`, `exporters`, `authMethods` and `snippets`, described below |

`runtime` is required when the plugin has a code generator, importer, exporter or authentication method, and not allowed when it has
only snippets. An unknown key is ignored with a warning; an unknown permission makes the plugin **Invalid**.

| Contribution | Keys |
|---|---|
| `codeGenerators` | `id`, `name`, `editorLanguage` (the highlighting of the code pane, such as `shell`), `function` |
| `importers` | `id`, `name`, `sniff` (optional function that says whether a file is yours), `function` |
| `exporters` | `id`, `name`, `fileExtension` (starts with a dot), `requiresCollection`, `function` |
| `authMethods` | `id`, `name`, `function`, `fields` |
| `snippets` | `prefix` (2 to 30 lower-case letters or digits, starting with a letter), `name`, `phase` (`any`, `preRequest` or `postResponse`), `javascript` and `lua` code (at least one) |

A contribution `id` is 1 to 40 lower-case letters, digits and dashes, and unique within its kind. An authentication method field has a
`name` (letters, digits and underscores), a `label`, a `kind` (`text`, `secret`, `multiline` or `choice`), and for a choice a list of
`choices` and a `default`.

### The script

The function named in the manifest receives one argument, the input of the call as a JavaScript object or a Lua table, and returns
the result. The plugin script has no `yaapic.request` and no test functions: it has its own, smaller `yaapic` object.

| Member (JavaScript and Lua) | What it does |
|---|---|
| `yaapic.plugin` | Information about the plugin |
| `yaapic.crypto.sha256(text)`, `sha512(text)` | A hash as hexadecimal text |
| `yaapic.crypto.hmac(algorithm, key, data)`, `hmacBase64(...)` | An HMAC (`sha256` or `sha512`) as hexadecimal or Base64 text |
| `yaapic.base64.encode(text)`, `decode(text)` | Base64 |
| `yaapic.uuid()` | A new UUID |
| `yaapic.time.now()` | The time in Unix milliseconds |
| `yaapic.http.send({ method, url, headers, body })` | Sends a request to an approved host. Authentication methods only. Returns `status`, `headers`, `body` and `truncated` |
| `console.log(...)` | Writes to the **Console** |

What each kind receives and returns:

| Kind | Input | Result |
|---|---|---|
| Code generator | `{ method, url, headers: [{ name, value }], body, authNote }` where `body.kind` is `none`, `text`, `form`, `multipart` or `file` | The code as text |
| Importer detection | `{ name, files: [{ path, text }] }` | `"certain"`, `"possible"` or `"none"` |
| Importer | `{ name, files: [{ path, text }] }` | `{ name, items: [...], warnings }`, where an item is a folder or a request with `name`, `method` and `url` |
| Exporter | `{ name, items: [...] }` (secret values are blanked) | `{ files: [{ name, text }], warnings }` |
| Authentication method | `{ request: { method, url, headers, body }, fields }` | `{ headers: [{ name, value }] }` and optionally `query`, or `{ error: "message" }` |

The samples show each of these in working code: `main.js` is a complete code generator, and `main.lua` holds a signing method, an
importer and an exporter.

### Try your plugin

1. Check it with `yaapic-cli plugin validate dev.yaapic.samples.httpie`. Fix every problem it prints.
2. Pack it with `yaapic-cli plugin pack dev.yaapic.samples.httpie`. The command prints the package path and its content hash.
3. In the **Plugins** view, select **Install from file...** and choose the package.
4. Open a request, then **Generate code for this request** from the palette. The **HTTPie (HTTPie sample)** language is in the list.

Write to the **Console** with `console.log` to see what your function receives. A line from a plugin carries the plugin id as its
origin.

Plugin code is readable on disk. Never put a secret in it.

## Troubleshooting

| Problem | What to do |
|---|---|
| A plugin appears as **Needs review** after `git pull` | The files changed. Read the plugin, then select **Approve** |
| **Needs review** with **Open the workspace to approve its plugins.** | Open the workspace that holds the plugin |
| **Conflict** | The same id is installed for you and in the workspace. Remove one |
| **Incompatible** | The plugin needs another plugin API version or a newer Yaapic. Get a version that matches |
| **Invalid** | Select the plugin and read **Problems**. Run `yaapic-cli plugin validate` on the folder to see the same list |
| **The call ran out of time.** or **The call used too much memory.** | The plugin went over a [limit](#limits). Simplify it or reduce its input |
| **The plugin {id} is not allowed to reach {host}.** | Add the host to `permissions.network`, pack it again and approve the new version |
| A request fails with **The plugin {id} that signs this request is not installed or not enabled.** | Install the plugin, or turn its **Enabled** switch on |
| The Plugins view says **Plugins could not be loaded** | Select **Reload**. If it persists, check that the plugin folder is readable |
| A CI run fails on a request signed by a plugin | See [Plugins in the command line](Command-Line-Runner#plugins) |

## Platform notes

Plugins are described and checked on the Windows app in this version. The macOS and Linux (Avalonia) views of the **Plugins** list
and of the consent dialog are not written up yet, and have not been run on those systems. The `plugin` and `run` commands of
`yaapic-cli` work on all three systems. On macOS and Linux the per-user plugin folder and `plugins.json` are in the Yaapic folder of
the user data directory of the system instead of `%APPDATA%`.

## See also

- [Authentication](Authentication)
- [Code generation and JWT decoder](Code-Generation-and-JWT-Decoder)
- [Import and export](Import-and-Export)
- [Scripting](Scripting)
- [Command-line runner](Command-Line-Runner)
