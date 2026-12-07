# Workspace and files

A workspace is a folder on disk that holds your collections, requests, environments, mock servers and monitors as plain YAML files.
You can keep the folder in Git, review changes to a request in a pull request, and share it with your team. Yaapic opens one workspace
at a time.

## Where the workspace is

The first time you start Yaapic, it creates the default workspace in your user folder:

| System | Default workspace |
|---|---|
| Windows | `C:\Users\<you>\Yaapic\Default` |
| macOS | `/Users/<you>/Yaapic/Default` |
| Linux | `/home/<you>/Yaapic/Default` |

Yaapic 0.6.0 has no menu to open another workspace. To open a different folder, start Yaapic with the `--workspace` option and the path
of the folder, for example from a shortcut or a terminal:

```
Yaapic.App.WinUI.exe --workspace D:\work\bookstore-api
```

If the folder does not exist or is empty, Yaapic creates the workspace files in it. The [command-line runner](Command-Line-Runner) takes
the workspace folder as its first argument.

## What is in a workspace

```
<workspace>/
  requests/                        your collections, folders and requests
    bookstore-api/                 a collection (a top-level folder)
      folder.yaml                  the name, description, variables and scripts of the collection
      books/                       a folder
        folder.yaml
        list-books.request.yaml    one request
        create-book.request.yaml
      health/
        folder.yaml
        catalogue-responds.request.yaml
    quick-test.request.yaml        a request outside any collection
  environments/
    local.env.yaml                 one environment per file
    staging.env.yaml
  globals.yaml                     global variables (optional)
  mocks/                           one file per mock server (optional)
  monitors/                        one file per monitor (optional)
  .gitignore                       contains .yaapic/
  .yaapic/                         your own state, not for Git
    session.yaml                   open tabs and the active environment
    history.jsonl                  the history of the requests you sent
    monitor-runs.jsonl             the results of monitor runs
    workspace.id                   the id of the workspace
```

- **Folders are real folders.** A collection or a folder is a directory with a `folder.yaml` file in it. A directory under `requests/`
  without `folder.yaml` is ignored, and Yaapic reports it as a listing error.
- **One request is one file.** The file name is the request name in lower case, with every run of other characters replaced by `-`
  (**List books** becomes `list-books.request.yaml`). Two requests with the same name get `-2`, `-3` and so on.
- **The order is alphabetical.** In every folder, Yaapic lists the folders first, then the requests, each sorted by name. Files hold no
  order of their own, so you cannot reorder items by hand.
- **Some parts are optional.** `globals.yaml`, `mocks/` and `monitors/` exist only when you have global variables, mock servers or
  monitors. The `requests/` and `environments/` folders, the `.yaapic/` folder and the `.gitignore` file are created with the workspace.

## A request file

This is the **Create book** request of the sample workspace. The comments are added here to explain the file. Yaapic does not write
comments, and it removes them when you save the request again.

```yaml
version: 1                       # the file format version
id: aaaaaaaa-0000-0000-0000-000000000010   # a stable id, never shown in the app
name: Create book                # the name in the collection tree
method: POST
url: "{{baseUrl}}/api/books"     # {{variables}} stay in the file as you typed them
params: []
headers:
  - key: Accept
    value: "application/json"
    enabled: true                # a row you switched off stays in the file with enabled: false
body:
  type: raw
  contentType: json
  text: |
    {
      "title": "The Sample Workspace",
      "authorId": 1
    }
auth:
  type: none
```

A request file can also hold the Settings tab values, the scripts and the options of the other protocols. The full format is described
in [file-format.md](https://github.com/Yaapic/yaapic/blob/main/docs/file-format.md) in the main repository.

## Files that are yours alone

Everything in `.yaapic/` belongs to the person who uses the workspace. Yaapic writes a `.gitignore` file with the line `.yaapic/` when
it creates the workspace, so these files stay out of Git:

| File | What it holds |
|---|---|
| `.yaapic/session.yaml` | The tabs you had open and the active environment, so the next start looks like the last one |
| `.yaapic/history.jsonl` | The history of the requests you sent, see [Collections, folders and history](Collections-Folders-and-History) |
| `.yaapic/monitor-runs.jsonl` | The results of the runs of your [monitors](Monitors) |
| `.yaapic/workspace.id` | The id of the workspace. It names your vault file, see below |

> **Warning:** The history keeps each request as you sent it. A password or token that you typed directly into a field (not as a
> `{{variable}}`) is stored there in clear text. Keep `.yaapic/` out of Git, and use secret variables for credentials.

If your workspace already has a `.gitignore` file, Yaapic leaves it as it is. Check that it ignores `.yaapic/`.

## Files outside the workspace

Some data is kept per user, not per workspace, in the Yaapic folder of your user data directory:

| System | Per-user folder |
|---|---|
| Windows | `%APPDATA%\Yaapic` |
| macOS | `~/Library/Application Support/Yaapic` |
| Linux | `$XDG_DATA_HOME/Yaapic`, or `~/.local/share/Yaapic` when `XDG_DATA_HOME` is not set |

| Path in that folder | What it holds |
|---|---|
| `vaults/<workspace id>.vault` | The encrypted values of your secret variables, one file per workspace |
| `preferences.json` | Your language, accent colour and pane widths, see [Personalization](Personalization) |
| `updates.json` | Your update channel and the automatic check setting, see [Installation and updates](Installation-and-Updates) |
| `certificates.json` | The list of your client certificates, which are paths on this computer |

## Secrets stay out of the files

The value of a secret variable is never written to a workspace file. The row in the YAML keeps `secret: true` and an empty value, and
the value lives in the vault file of your user folder. Teammates who clone the workspace see the variable names but not the values, and
enter their own. See [Secrets and the vault](Secrets-and-the-Vault).

Authentication fields such as a password, a bearer token or an API key value are plain text in the request file. Type a
`{{variable}}` in the field and make that variable secret instead.

## See also

- [Getting started](Getting-Started)
- [Collections, folders and history](Collections-Folders-and-History)
- [Environments and variables](Environments-and-Variables)
- [Import and export](Import-and-Export)
