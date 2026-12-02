# Wiki tooling

Everything the user wiki (`docs/wiki/`, see [ADR 0030](../../docs/adr/0030-user-wiki.md) and the
[style guide](../../docs/wiki-style-guide.md)) needs to try the app and take screenshots the same way every time.

| Path | What it is |
|---|---|
| `sample-workspace/` | A committed workspace (file format v1) for the fictional "Bookstore API": requests, two environments, globals, data files, a mock server, a monitor, a `.proto` file, a session and a history |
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
