# W-02: Sample workspace, sample API and the English launcher

Status: todo
Platform: windows
Depends on: W-01

## Goal

A committed, fictional "Bookstore API" workspace and a local sample API, plus `tools/wiki/Start-WikiApp.ps1`, which starts the published
WinUI app in English and the light theme against them. Every wiki screenshot and every step a page card writes is tried on this setup,
so screenshots are deterministic and contain no personal data.

## Design decisions

Read first: ADR 0030, `docs/wiki-style-guide.md`, `docs/file-format.md` (every file shape below must follow it: copy the shapes from
`tools/screenshots/workspace/` and the seeds of `Capture-WinUI.ps1`, which are known to load), `docs/automation.md` (mock and monitor
files), `docs/screenshots/m7/README.md` (the protocol servers).

**Sample API**, added to `tools/screenshots/ProtocolServers/Program.cs` (not a new project): one more Kestrel app on
`127.0.0.1:5200` (HTTP/1.1), ASP.NET Core minimal APIs (this tool is JIT, outside `Yaapic.sln`), started before `READY` is printed.
Data is in memory, reset at every start, and fixed (no random values, no current date in bodies):

| Route | Behaviour |
|---|---|
| `GET /api/books` | 6 books `{id, title, authorId, year, price, tags[]}`; `?authorId=` filters, `?page=&pageSize=` pages (default 1, 20) |
| `GET /api/books/{id}` | 200 with the book, 404 `{ "error": "Book 999 not found" }` |
| `POST /api/books` | 201, echoes the JSON body with `id: 101` and a `Location` header |
| `PUT /api/books/{id}` / `DELETE /api/books/{id}` | 200 echo / 204 |
| `GET /api/authors` | 3 authors `{id, name, country}` (invented names such as "Ada Example", "Marc Sample", "Lena Placeholder") |
| `POST /api/orders` | 201 when `Authorization: Bearer demo-token` (or a token issued by `/oauth/token`), else 401 `{ "error": "Missing or invalid token" }` |
| `POST /api/uploads` | multipart or binary: 200 with the field names, file names and sizes |
| `GET /api/books.xml` | the same books as XML |
| `GET /api/slow?ms=1500` | waits, then 200 (cap 10 000 ms) |
| `GET /api/status/{code}` | answers that status with `{ "status": code }` |
| `GET /api/stock` | `{ "bookId": 1, "inStock": n }` with `n` cycling 12, 9, 7, 12 on each call (for the Diff tab) |
| `GET /auth/basic` | 200 for Basic `demo` / `demo-password`, else 401 with `WWW-Authenticate: Basic` |
| `GET /auth/apikey` | 200 when header `X-Api-Key: demo-key`, else 401 |
| `GET /auth/digest` | RFC 7616 Digest (MD5 and SHA-256, `qop=auth`), realm `bookstore`, `demo` / `demo-password` |
| `GET /auth/echo` | 200 echoing the request headers (to show JWT, AWS Signature v4 and Bearer headers) |
| `POST /oauth/token` | `client_credentials` (`bookstore-client` / `demo-secret`), `password` (`demo` / `demo-password`) and `refresh_token` grants: `{access_token, token_type: "Bearer", expires_in: 3600, refresh_token}`; the access token is an unsigned JWT-shaped string with fixed fictional claims (`sub: "demo"`, `scope: "books:read"`) |

The existing servers (5201 to 5204) are unchanged.

**Sample workspace**, `tools/wiki/sample-workspace/` (file format v1, fixed GUIDs `aaaaaaaa-0000-0000-0000-00000000000n`, fixed
timestamps in 2026-11):

- `requests/bookstore-api/folder.yaml`: collection "Bookstore API" with collection variable `apiVersion: v1` and a collection
  pre-request script (JavaScript, one `console.log`).
- Folders under it: `books/` (List books, Get book, Get missing book, Create book, Update book, Delete book, Upload cover (form-data),
  Books as XML, Slow request, Stock level), `orders/` (Create order, bearer `{{token}}`, with a JavaScript post-response test script and
  a Lua one on a second request), `auth-demos/` (one request per auth type: Basic, API key, Bearer, Digest, OAuth 2.0 client
  credentials, OAuth 2.0 password, JWT signing with a throw-away HS256 secret `demo-jwt-secret`, AWS Signature v4 with access key
  `AKIDEXAMPLE` and secret `demo-aws-secret`, all against `/auth/*` or `/oauth/token`), `health/` (two GETs used by the Runner, load
  test, monitor and CLI pages: one passing test, one failing on purpose), `protocols/` (one request per protocol against 5201 to 5204,
  copied from the `m7` seed of `Capture-WinUI.ps1`: WebSocket echo, SSE, Socket.IO `/admin`, MQTT `sensors/#`, gRPC `lab.Lab` by
  reflection, GraphQL query with variables, SOAP fault).
- `environments/local.env.yaml` (`baseUrl: http://127.0.0.1:5200`, `token: demo-token`, `bookId: 1`, `apiKey` marked secret with no
  value) and `environments/staging.env.yaml` (`baseUrl: http://localhost:5200`, same keys); `globals.yaml` (`userAgent:
  Yaapic-Docs`, `pageSize: 20`).
- `data/books.csv` (4 rows: `title,authorId,year,price`) and `data/books.json` (the same rows) for the Runner.
- `mocks/bookstore.mock.yaml`: port `3000`, CORS on, routes `GET /books` (templated list), `GET /books/:id` with two route conditions
  (path parameter `id` equals `1` answers the book; header `Authorization` equals `Bearer demo-token`), then an unconditional
  `GET /books/:id` returning 403 (the "else"), `POST /orders` 201. Use the condition shapes of ADR 0028 and `docs/file-format.md`.
- `monitors/health.monitor.yaml`: folder `Bookstore API/health`, environment `local`, every 5 minutes, disabled (a page card enables it
  while capturing).
- `protos/lab.proto`: a copy of the `lab.proto` the gRPC server uses, for the `.proto` file screenshots.
- `.yaapic/session.yaml`: `List books` open and active, environment `local`. `.yaapic/history.jsonl`: 8 entries copied in shape from
  the M2 fixture, fictional URLs on 127.0.0.1:5200, fixed timestamps.

**Launcher**, `tools/wiki/Start-WikiApp.ps1` (PowerShell 7):

- Parameters: `-Exe` (default: the AOT publish output, as in `Capture-WinUI.ps1`), `-Theme light|dark` (default `light`), `-Width 1920
  -Height 1200`, `-Language english|french` (default `english`), `-NoApp` (servers only, prints the ports and waits for Enter; used for
  the CLI page), `-KeepWorkspace` (prints the temp path and does not delete it).
- Steps: copy `sample-workspace/` to `%TEMP%\yaapic-wiki-<guid>`; create `<temp>-data\Yaapic\preferences.json` with
  `{ "language": "english" }` (the key and value written by `Capture-WinUI.ps1 -Language`; no environment variable exists and the OS
  language is never changed); start `ProtocolServers.exe` (path from its Release build output; fail with the build command if missing)
  and wait for `READY`; start the app with `--workspace <temp> --data-dir <temp>-data --theme <theme>`; resize the window as
  `Capture-WinUI.ps1` does; wait for the app to exit; in `finally`, kill the servers and the app and delete both temp folders.
- `tools/wiki/README.md`: what the folder holds, the sample data rules (fictional only: invented names, `@example.com`, `127.0.0.1`,
  `localhost`, `demo-*` secrets that are not secrets), the ports, the commands to build and launch, and how to add a request to the sample.

## Out of scope

The capture script and the link checker (W-03), wiki pages, any product code change.

## Acceptance criteria

- [ ] `dotnet build tools/screenshots/ProtocolServers -c Release` has 0 warnings; with it running, `curl` checks of each route of the
  table (including the 401/404 cases, Digest and the three OAuth grants) give the expected answers; the commands are in the Notes.
- [ ] `pwsh tools/wiki/Start-WikiApp.ps1` opens the published app in English and the light theme on the sample workspace: the tree shows
  the Bookstore API folders, both environments load, `List books` sends and returns 6 books, one request of each auth type succeeds,
  the mock server starts on port 3000 and `GET http://127.0.0.1:3000/books/2` without the token answers 403, each protocol request
  connects. Closing the app leaves no `Yaapic*` or `ProtocolServers` process and no temp folder.
- [ ] No real personal data, host or secret anywhere in `tools/wiki/` (search for `@`, `http`, user names of the machine).
- [ ] `Capture-M7.ps1 -Only websocket` still works (the protocol servers changed).
- [ ] 0 warnings, all tests green.

## Suggested commit message

`docs: add the wiki sample workspace, sample API and English launcher`

## Notes
