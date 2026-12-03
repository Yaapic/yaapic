# ADR 0030: User documentation as a GitHub wiki

Status: Accepted

See also: [docs/wiki-style-guide.md](../wiki-style-guide.md) (how pages and screenshots are written), the task cards W-01 to
W-23 in [docs/tasks/README.md](../tasks/README.md#wiki-user-documentation).

## Context

The product owner asked on 2026-12-02 for user-facing documentation of Yaapic as a GitHub wiki, in English, with English
screenshots of the app. The existing `docs/*.md` files are written for contributors (architecture, file format, ADRs) and mix user
steps with implementation notes; the README is a contributor quick start. Earlier milestones built screenshot tooling that drives the
published WinUI Native AOT exe through UI Automation (`tools/screenshots/`), against a fixture workspace and loopback servers. The wiki
must describe v0.5.0 only, be reproducible (same screenshots on a rerun), contain no personal data, and be written by Sonnet sub-agents,
one task card per session.

## Options considered

1. **Write directly in the GitHub wiki repository (`yaapic.wiki.git`).** Rejected: no review through pull requests, no CI, the screenshot
   tooling lives in the main repository, and an agent would push to a public place on every card.
2. **A documentation site (DocFX, MkDocs, GitHub Pages).** Rejected for now: a build and hosting to maintain; the request is a wiki.
3. **Author the wiki in the main repository under `docs/wiki/`, publish by copying it to the wiki repository (chosen).** Pages are
   reviewed like code; a final card prepares the copy, and the push needs the product owner's explicit approval.

## Decision

### Location and file layout

- Pages live in `docs/wiki/`, flat (GitHub wikis ignore folders for page names): `Home.md`, `_Sidebar.md`, `_Footer.md` and one
  `Page-Name.md` per page. Images live in `docs/wiki/images/`.
- Page file names are Title-Case words joined by hyphens, no dots or other punctuation (`WebSocket-SSE-and-Socket-IO.md`, not
  `Socket.IO`). Links between pages use the GitHub wiki form without extension: `[Mock servers](Mock-Servers)`; a section link adds
  `#anchor` (`[route conditions](Mock-Servers#route-conditions)`).
- Images are referenced by relative path: `![Alt text](images/18-mock-servers-conditions.png)`. This works in the GitHub wiki
  (served from the wiki repository) and in the main repository preview of `docs/wiki/`. W-23 documents the check to make on the
  real wiki right after the first push; if GitHub does not resolve the path, the fallback is
  `https://raw.githubusercontent.com/wiki/Yaapic/yaapic/images/<file>`, applied by the publication script.
- The style guide is `docs/wiki-style-guide.md`, outside `docs/wiki/` so it is never published.

### Pages and order

| NN | Page file | Content (v0.5.0 only) |
|---|---|---|
| 01 | `Home.md` | What Yaapic is, feature tour with links, platform support, where to start |
| 02 | `Installation-and-Updates.md` | Installers per OS, SmartScreen/Gatekeeper, update channels, update banner, Settings > Updates and about, builds from source never update |
| 03 | `Getting-Started.md` | First launch, the main window (rail, sidebar, tabs, request and response panes, status bar), first request, save, layout toggle |
| 04 | `Workspace-and-Files.md` | What a workspace is, files on disk (YAML), Git-friendly, what stays per user (history, vault, preferences), default location |
| 05 | `Sending-HTTP-Requests.md` | Methods, URL and query params sync, headers, body kinds (raw, url-encoded, form-data, binary, GraphQL pointer), settings (redirects, timeout, HTTP version), send and cancel |
| 06 | `Working-with-Responses.md` | Status, Pretty and Raw, headers, copy and save, Timing tab, HTTP version, Diff tab, Tests tab pointer |
| 07 | `Code-Generation-and-JWT-Decoder.md` | Generate code (cURL, JavaScript, Python, C#, PowerShell, Go), Decode JWT |
| 08 | `Collections-Folders-and-History.md` | Collection tree, folders, context menus, move, folder and collection settings, history sidebar |
| 09 | `Environments-and-Variables.md` | Environments, globals, collection variables, `{{variable}}`, precedence, dynamic variables, inline highlighting and popup |
| 10 | `Secrets-and-the-Vault.md` | Secret variables, the vault file, key protectors per OS, what is never written or exported |
| 11 | `Authentication.md` | Basic, Bearer, API key, OAuth 2.0, JWT signing, Digest, AWS Signature v4, client certificates (mTLS) |
| 12 | `Scripting.md` | Pre-request and post-response scripts, JavaScript and Lua, run order, console, Tests tab, autocompletion, snippets, Postman/Bruno converter, limits |
| 13 | `Script-API-Reference.md` | The `yaapic` namespace by object, JavaScript and Lua side by side, differences from Postman |
| 14 | `Import-and-Export.md` | Import sources and preview, what is lost, export targets, secrets never exported |
| 15 | `Collection-Runner.md` | Run a folder, iterations, data files, flow control, results, JSON and JUnit reports |
| 16 | `Command-Line-Runner.md` | `yaapic-cli` install, `run` options, secrets through `YAAPIC_VAR_<name>`, reports, exit codes, CI examples |
| 17 | `Load-Tests.md` | Virtual users, fixed and ramp-up profiles, confirmation, live metrics and charts, JSON report |
| 18 | `Mock-Servers.md` | Create a mock (blank or from a folder), routes, templating, CORS, route conditions, selection headers, 404 explanation, unsaved edits bar, request log |
| 19 | `Monitors.md` | Schedule a folder, history, runs only while Yaapic is open, detached window |
| 20 | `WebSocket-SSE-and-Socket-IO.md` | Create, connect, send, message log, filters and detail, SSE events, Socket.IO namespace, auth, events and acknowledgements |
| 21 | `MQTT.md` | Connection, versions 3.1.1 and 5.0, publish, subscriptions, QoS |
| 22 | `gRPC.md` | Server reflection or `.proto` files, methods, example message, unary and streaming calls, status and metadata |
| 23 | `GraphQL-and-SOAP.md` | GraphQL body and variables, schema explorer by introspection, SOAP template and fault banner |
| 24 | `Personalization.md` | Language, accent colour, theme (follows the system), pane widths |
| 25 | `Keyboard-Shortcuts-and-Command-Palette.md` | Every shortcut of the app, the command palette and its sources |
| 26 | `Troubleshooting-and-FAQ.md` | Common problems collected from the docs, known limits of v0.5.0 per platform |

`NN` is the page number used in image names (`NN-page-topic.png`, see the style guide). `_Sidebar.md` groups the pages: Get started
(01 to 04), Requests (05 to 11), Scripting (12, 13), Import and export (14), Automation (15 to 19), Protocols (20 to 23), Settings and
help (24 to 26). `_Footer.md` holds the version the wiki describes (`Documentation for Yaapic 0.5.0`), a link to the Releases page and
to the issue tracker.

### Scope rules

- Document only what exists in v0.5.0 and was seen working in the published app. Blocked or `todo` cards are not features (for
  example WSDL import, GraphQL subscriptions, scripts on protocol requests, HAR export, Insomnia 5 import, auth inherited from folders,
  skipping TLS verification, paste cURL into the URL box). When a `docs/*.md` file and the app disagree, the app wins and the card's
  Notes list the difference.
- Screenshots come from the **WinUI** front-end on Windows only. Avalonia (macOS, Linux) screenshots cannot be produced on the Windows
  host that runs these cards; pages say in one line where the macOS and Linux app differs or lacks a view in 0.5.0 (the protocol views,
  mock route conditions and the detached Monitors window are Windows only in 0.5.0, see `RELEASE_NOTES.md`).

### Reproducible screenshots

- A committed sample workspace with fictional data (`tools/wiki/sample-workspace/`, W-02) and a local sample API added to
  `tools/screenshots/ProtocolServers` (port `5200`, W-02); everything runs on `127.0.0.1`.
- The app starts in English through a throw-away data directory whose `preferences.json` sets `"language": "english"` (the same
  mechanism as `Capture-WinUI.ps1 -Language english`); there is no environment variable or command-line option for the language, and the
  OS language is never changed. The theme is forced with `--theme light`.
- Captures are taken by `tools/wiki/Capture-Wiki.ps1` (W-03), a thin driver over `tools/screenshots/Capture-WinUI.ps1`, from the Native
  AOT build. `tools/wiki/Test-WikiLinks.ps1` (W-03) checks links and images.

### Publication

W-23 writes `tools/wiki/Publish-Wiki.ps1`, which clones the wiki repository into a temporary folder, mirrors `docs/wiki/` into it and
shows the diff. Pushing (`-Push`) is never done by an agent on its own: the product owner approves it explicitly in the session.

## Native AOT risks

None: no product code changes. The sample API is a JIT console tool outside `Yaapic.sln`, like `ProtocolServers` today.

## Consequences

- Every user-visible change after 0.5.0 should update the matching wiki page; the `_Footer.md` version tells readers which release a
  page describes.
- The wiki has no French version; the app's French UI is mentioned on the Personalization page only.
