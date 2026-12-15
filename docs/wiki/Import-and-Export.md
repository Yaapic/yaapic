# Import and export

Yaapic reads collections, environments and requests from other tools and writes your collections back out. Use it to move a Postman,
OpenAPI, Insomnia or Bruno collection into Yaapic, to turn a `curl` command into a request, or to hand a collection to someone who uses
another tool.

**Before you start:** to follow the examples, open the Bookstore API sample workspace ([Workspace and files](Workspace-and-Files)). The
examples import `bookstore-postman.postman_collection.json` and `create-book.curl.txt` from `tools/wiki/sample-imports/` in the Yaapic
source repository, two small fictional files. Any file of your own works the same way.

![The Import dialog before a source is chosen: Choose a file, Choose a folder, the paste box and the Format list](images/14-import-source.png)

## Import a collection

1. Open the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>) and choose **Import a collection or request...**. The **+** button of the
   sidebar also has an **Import...** item.
2. Choose the source:
   - **Choose a file...** opens the system file picker. Pick a JSON, YAML or HAR file.
   - **Choose a folder...** is for a Bruno collection folder.
   - Or paste text into the box and select **Preview**. This is how you import a `curl` command.
3. Yaapic detects the format and shows it next to the **Format** list, for example **Detected: Postman collection**. If the detection is
   wrong, open **Format** and choose the format yourself.
4. Read the preview. Nothing has been written yet.
5. Select **Import**. The dialog reports **Imported 3 requests in 2 folders and 0 environments.** and stays open so that you can import
   another source. Select **Close** and look in the sidebar for the new folder.

![The preview of the sample Postman collection: 2 folders, 3 requests, one warning and two notes](images/14-import-preview.png)

### Supported sources

| Source | What Yaapic reads |
|---|---|
| Postman | Collection v2.0 and v2.1 (also the `{"collection": ...}` wrapper), environment files and globals files |
| OpenAPI | 3.0 and 3.1, JSON or YAML, and Swagger 2.0. Only `$ref` inside the same file is followed |
| cURL | One or more `curl` commands in bash syntax, including the browser **Copy as cURL (bash)** text |
| HAR | HAR 1.2 files exported by a browser or a proxy |
| Insomnia | The v4 JSON export |
| Bruno | A collection folder (`bruno.json`, the `.bru` files and `environments/`) |

A [plugin](Plugins) can add a source. It then shows in the **Format** list too, and Yaapic can detect it from the file you choose.

Not supported: Insomnia 5 YAML, Postman v1, Bruno 3 YAML collections, WSDL, GraphQL schemas and gRPC `.proto` files. A Bruno
collection that comes as a `.zip` must be unzipped first: choose the unzipped folder.

### The preview

The preview shows the detected format, the counts (**folders, requests, environments, global variables**) and the report. The report
has three levels, and the **Notes**, **Warnings** and **Skipped** buttons show or hide each level.

| Level | Meaning |
|---|---|
| **Note** | Something was converted, or a detail was not kept |
| **Warning** | The item was imported with a loss or a risk. Read it before you send the request |
| **Skipped** | The item was not imported |

Each entry names the place in the source it comes from, such as `Books/List books` or `POST /api/uploads`. **Copy report** puts the whole
report on the clipboard.

### Where the import goes

- A collection becomes a new top-level folder named after the source: the Postman collection name, the OpenAPI `info.title`, the
  Insomnia workspace, the Bruno collection name or the HAR file name. If that name is taken, the new folder is called `Bookstore API (2)`
  and the report says so. Nothing is overwritten.
- Folders become nested folders. Each OpenAPI operation goes in a folder named after its first tag.
- Folders and requests are sorted by name. The order they had in the source is not kept, and the report says so once.
- A pasted `curl` command and each HAR entry become requests named `METHOD host/path`, for example `POST 127.0.0.1:5200/api/books`. They
  are not filed in a collection and appear at the top of the sidebar tree.
- `{{variable}}` is kept. An Insomnia `{{ _.name }}` becomes `{{name}}` and an OpenAPI path parameter `{id}` becomes `{{id}}`.
- Collection variables, the Insomnia base environment and the first OpenAPI server become variables of the new folder. Postman
  environment files and the Insomnia and Bruno environments become environments, and Postman globals files add to the globals. Only
  names that do not exist yet are added: existing globals keep their values ([Environments and variables](Environments-and-Variables)).

### What is lost

Yaapic reports every loss. Nothing is dropped silently. The ones you meet most often:

| Not imported | What you see |
|---|---|
| Request descriptions, saved response examples, tests written as assertions in the Postman UI | A note |
| Authentication that Yaapic does not have (NTLM, Hawk, OAuth 1, Akamai, WSSE) | A warning, and the request has no authentication |
| Cookies and cookie jars | A note |
| Proxy and TLS settings of a `curl` command (`-k`, `--cert`, `--proxy`) | A warning |
| Postman dynamic variables other than `$guid`, `$timestamp`, `$isoTimestamp` and `$randomInt` | A warning. The text is kept as it is |
| Requests with a method other than GET, POST, PUT, PATCH, DELETE, HEAD or OPTIONS | **Skipped** |

A request that cannot be saved is **Skipped** and the import goes on with the rest. There is no undo: to remove an import, delete the
new top-level folder.

### Secrets and credentials

Imported values that the source marks as secret (a Postman `secret` variable, a Bruno `vars:secret` entry) go to the vault only when
the vault is unlocked. Otherwise the value is dropped and the report tells you how many values to enter again. Unlock the vault and
import again, or type them by hand ([Secrets and the vault](Secrets-and-the-Vault)).

**Warning:** passwords, tokens and API keys that the source does not mark as secret are imported as plain text in the request files, like
any value you type yourself. The report says **Credentials of the imported requests are stored as plain text in the workspace files.
Move them to secret variables.** Review them and move them to secret variables.

### Files and scripts

- A multipart file, a binary body or a `curl` `@file` is imported as a path, and the report warns you. Yaapic reads that file and sends
  it when you send the request, so check the path first.
- Yaapic never follows a `$ref` that points to another file or a URL and never downloads anything during an import.
- Postman and Bruno scripts are converted to JavaScript with the same converter as the script editor. In the sample, the Postman
  line `pm.collectionVariables.set("isbn", ...)` becomes `yaapic.collectionVariables.set("isbn", ...)` in the pre-request script of
  **Create book**. The report adds one warning, **1 scripts were imported. Review them before sending**, because a script runs with
  access to your variables. Lines the converter cannot convert are reported with the line. See [Scripting](Scripting#convert-a-postman-or-bruno-script).
- Insomnia scripts are not converted. The report lists them.

### Limits

A file can be up to 50 MB. A Bruno folder can hold up to 5000 files and 200 MB. One import can hold up to 20000 requests. Text is read
as UTF-8.

## Import a curl command

1. Open **Import a collection or request...** as above.
2. Paste the command into the box. A command copied from the browser developer tools (**Copy as cURL (bash)**) works as it is.
3. Select **Preview**. The dialog shows **Detected: cURL command** and **0 folders, 1 requests**.
4. Select **Import**.

![A pasted curl command with POST, two headers and a JSON body, detected as a cURL command with one request](images/14-import-curl.png)

The request appears at the top of the sidebar tree, named after its method, host and path. Yaapic keeps the URL, the method, the headers
and the body. Pasting a command in the URL box of a request is not supported: use this dialog.

## Export a collection

1. Open the command palette and choose **Export a collection...**. You can also right-click a top-level folder in the sidebar and
   select **Export...**.
2. Open **Collection** and choose the collection, for example **Bookstore API**.
3. Open **Format** and choose the format. A [plugin](Plugins) can add formats to this list.
4. Select **Export...**. The system **Save** window opens. Choose a folder and a file name and save.
5. The dialog lists what could not be exported, and shows **Saved** with the file name at the bottom.

![The Export dialog for Bookstore API in Postman collection v2.1 format with its report: two warnings and three notes](images/14-export-dialog.png)

The **Save** window adds the extension of the format to the name you type. The **Saved** line can show the suggested name instead of the
one you typed: the file on disk has the name you typed.

| Format | What you get |
|---|---|
| **Postman collection (v2.1)** | A `.json` file that Postman and the Yaapic importer read back |
| **Postman environment** | Choose **Environments**, tick the environments and **Include global variables**. Two or more files are saved together in a `.zip` |
| **OpenAPI 3.0 (JSON)** or **(YAML)** | An OpenAPI 3.0.3 document built from your requests. Yaapic does not store responses or schemas, so the document is a best-effort outline and says so |
| **Insomnia (v4 JSON)** | A `.json` file that Insomnia and Yaapic read back |
| **Bruno collection (.zip)** | A `.zip` that holds a Bruno collection folder. Unzip it before you open it in Bruno or import it again |

What every export does:

- **Secret values are never exported.** The vault is not read. The value of each secret variable is left empty and the report says how
  many, for example **2 secret values were not exported**. Other values, such as a plain-text token, are written as they are.
- WebSocket, SSE, Socket.IO, MQTT and gRPC requests are not exported. The report counts them: **5 WebSocket, SSE, Socket.IO, MQTT or gRPC
  requests were not exported.**
- Scripts: Postman gets the scripts with `yaapic.` renamed to `pm.`, and the report tells you to check them. Insomnia and Bruno get the
  script text unchanged, which they cannot run, with a warning. A Lua script is left out of Postman and Bruno exports.
- Authentication with no equivalent in the target tool (for example JWT in Insomnia and Bruno) is left out, with a warning.
- Requests that use a local file keep the path as it is.
- The output is the same each time you export the same collection.

## Troubleshooting

| Message | What to do |
|---|---|
| **The format of this file was not recognized. Choose the format manually.** | Open **Format** and choose the format. If it still fails, the file is not one of the supported versions |
| **This import has N requests; the limit is 20000.** or a message about 50 MB | Split the source into smaller files |
| **The file is not valid JSON** or **not valid YAML** | The file is damaged. Export it again from the other tool |
| **N secret values were not imported because the vault is locked. Unlock the vault and enter them again.** | Unlock the vault and import again, or type the values by hand |

## See also

- [Scripting](Scripting)
- [Plugins](Plugins)
- [Secrets and the vault](Secrets-and-the-Vault)
- [Environments and variables](Environments-and-Variables)
- [Collections, folders and history](Collections-Folders-and-History)
- [Workspace and files](Workspace-and-Files)
