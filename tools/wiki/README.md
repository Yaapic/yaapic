# Wiki tooling

Everything the user wiki (`docs/wiki/`, see [ADR 0030](../../docs/adr/0030-user-wiki.md) and the
[style guide](../../docs/wiki-style-guide.md)) needs to try the app and take screenshots the same way every time.

| Path | What it is |
|---|---|
| `sample-workspace/` | A committed workspace (file format v1) for the fictional "Bookstore API": requests, two environments, globals, data files, a mock server, a monitor, a `.proto` file, a session and a history |
| `sample-imports/` | A small fictional Postman v2.1 collection and a cURL command, used only by the Import and export page |
| `Capture-Wiki.ps1` | Regenerates the screenshots of a wiki page into `docs/wiki/images` |
| `Test-WikiLinks.ps1` | Checks the links and images of `docs/wiki/` |
| `Publish-Wiki.ps1` | Publishes the committed `docs/wiki` pages and images to the GitHub wiki |
| `Start-WikiApp.ps1` | Starts the published WinUI app in English and the light theme on a throw-away copy of the sample workspace, with the local servers |
| `../screenshots/ProtocolServers/` | The local servers (not part of `Yaapic.sln`): `SampleApi.cs` is the Bookstore API |

## Sample data rules

Only fictional data: invented names (Ada Example, Marc Sample, Lena Placeholder), `@example.com` addresses, `127.0.0.1` and
`localhost`, and `demo-*` secrets (`demo-token`, `demo-password`, `demo-key`, `demo-secret`, `demo-jwt-secret`,
`demo-aws-secret`, `AKIDEXAMPLE`) that protect nothing. No real host, e-mail address, token or path. Fixed ids
(`aaaaaaaa-0000-0000-0000-...`) and fixed timestamps (2026-11) keep reruns identical.

## Ports

| Port | Server |
|---|---|
| 5200 | Bookstore API (`/api/*`, `/auth/*`, `/oauth/token`) |
| 5201 | HTTP: GraphQL (`/graphql`) and SOAP (`/soap`) |
| 5202 | WebSocket (`/ws/echo`), SSE (`/sse`), Socket.IO (`/socket.io/`, `/admin` namespace) |
| 5203 | MQTT broker |
| 5204 | gRPC (`lab.Lab`, reflection) |
| 3000 | The `Bookstore` mock server of the workspace, started from the app |

The Bookstore API keeps its data in memory and resets at every start. `GET /api/stock` returns 12, 9, 7, then 12 again on each call.

## Build and launch

```powershell
dotnet publish src/Yaapic.App.WinUI -c Release -r win-x64 -p:PublishAot=true
dotnet build tools/screenshots/ProtocolServers -c Release
pwsh tools/wiki/Start-WikiApp.ps1
```

Parameters: `-Exe`, `-Theme light|dark` (default `light`), `-Width 1920 -Height 1200`, `-Language english|french` (default
`english`), `-NoApp` (servers only: prints the ports and waits for Enter), `-KeepWorkspace` (prints the temp paths and keeps them),
`-TempRoot` (where the throw-away folders go; use a short root such as `C:\` when a screenshot shows a path).

The script copies the workspace to a temp folder, writes a throw-away data directory whose `preferences.json` holds the language (the
real `%APPDATA%\Yaapic` and the OS language are never touched), starts the servers, starts the app and waits for it to exit. Closing
the app stops the servers and deletes both folders. Run one launcher at a time: the ports are fixed.

The `Upload cover (form-data)` request holds the placeholder `__WORKSPACE__` in its file path (request files need an absolute path);
the launcher replaces it with the temp folder. The path therefore contains the temp folder, so crop it out of a screenshot unless
`-TempRoot` points at a short folder.

## Add a request to the sample

1. Add the route to `tools/screenshots/ProtocolServers/SampleApi.cs` if the Bookstore API lacks it, and rebuild the servers.
2. Add `requests/bookstore-api/<folder>/<slug>.request.yaml` copying the shape of a neighbour (see
   [file-format.md](../../docs/file-format.md)). Use a new id in the `aaaaaaaa-0000-0000-0000-...` range and `{{baseUrl}}` in the URL.
3. Check it with `pwsh tools/wiki/Start-WikiApp.ps1`, then run the whole folder with `yaapic-cli run <workspace> --folder "Bookstore API/<Folder>" --environment local`.

## Wiki

```powershell
pwsh tools/wiki/Capture-Wiki.ps1 -Page getting-started [-Only 03-getting-started-main-window] [-Exe <app exe>]   # or -All
pwsh tools/wiki/Test-WikiLinks.ps1 [-Strict]
```

**Capture-Wiki.ps1** runs one `pwsh` process per screenshot (up to three tries) of `tools/screenshots/Capture-WinUI.ps1` with
`-Workspace tools/wiki/sample-workspace -Servers -NoStub -Language english -Theme light -Width 1920 -Height 1200`, and writes
`docs/wiki/images/<screen>.png`. It fails when a PNG is over 300 KB (add `-Crop`). Build the AOT app and the servers first (see above);
`-Exe` points at another published exe (default: the project publish folder).

The `$pages` table in the script is `slug -> screen name (NN-page-topic) -> extra Capture-WinUI.ps1 arguments`. Add one entry per
screenshot:

```powershell
'mock-servers' = [ordered]@{
    '18-mock-servers-conditions' = @('-Request', 'list-books', '-Steps', 'wait:1500|invoke:Send|wait:2500', '-Crop', '490,140,1400,600')
}
```

`-Request <slug>` is the request file name without `.request.yaml`; without it the workspace session (`List books`) is kept. Steps are
documented in `tools/screenshots/README.md` and `docs/screenshots/m7/README.md` (`invoke:`, `clickitem:@Rows:-2`, `Name#2`, ...). To find
the coordinates for `click:x,y` steps and `-Crop x,y,w,h`, capture once without them, open the PNG (it is 1920 x 1200 and the window sits
at 0,0, so pixels in the PNG are the window pixels) and read the position of the element; `-Steps 'dump:<name part>'` prints element
names and their automation ids.

**Test-WikiLinks.ps1** reads every `*.md` of `docs/wiki/` (`-Dir` for another folder) and prints one line per finding with file and line.
Errors: missing, unreferenced, duplicated or badly named images, images without alt text, links to unknown pages or unknown anchors,
`.md` links, absolute wiki links. A link to a page listed in `_Sidebar.md` whose file does not exist yet is pending, and an error with
`-Strict`. External links are listed, not fetched. Exit code 0 without errors, 1 otherwise.

## Publish to the GitHub wiki

```powershell
git push                      # the script publishes the committed content of HEAD
pwsh tools/wiki/Publish-Wiki.ps1 -Message 'docs: publish wiki pages W-08'
```

**Publish-Wiki.ps1** clones `https://github.com/Yaapic/yaapic.wiki.git` into a temp folder, copies `*.md` and `images/` of `docs/wiki` (from
`git archive`, so only committed files) over it, signs the commit with the key of `user.signingkey` (`-Gpg` points at the `gpg.exe` that
holds it), pushes to `master` and deletes the clone. While `docs/wiki/Home.md` does not exist (until W-21) it writes a temporary Home that
lists the sidebar pages that exist. It never deletes a page from the wiki. `-Ref` publishes another commit and `-WikiUrl` accepts a local
bare repository for a dry run. After a push, open the new pages and check that their images return 200.
