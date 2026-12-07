# yaapic

Yaapic is a cross-platform API client (HTTP first) built with C# and Native AOT. It ships two front-ends over one shared
core: **WinUI 3** (Windows) and **Avalonia** (Windows, macOS, Linux).

## Install

Download the installer for your system from the [Releases](https://github.com/Yaapic/yaapic/releases) page (when a release is
published): `Yaapic-win-Setup.exe` on Windows, the macOS package, or the Linux AppImage. Each release lists SHA-256 checksums. The command-line runner is a separate `yaapic-cli-<version>-<rid>.zip` on the same page.
Builds are not code-signed unless the release notes say so, so Windows SmartScreen or macOS Gatekeeper may ask you to confirm.

The installed app updates itself: it checks GitHub Releases at every launch, then every hour while it runs, downloads a newer version in
the background and applies it when you restart. Choose the **stable** or **preview** channel, turn the automatic check off, or
check by hand in Settings > Updates and about (also in the command palette: "Check for updates"). Nothing is sent about you; the only
request is the one to GitHub for the release list. A copy built from source is never updated. How releases are cut:
[docs/releasing.md](docs/releasing.md).

## Quick start (about 15 minutes)

Prerequisites:

- Git and the **.NET 11 SDK** pinned in [global.json](global.json) (install at least that version, it is picked up automatically).
- Native AOT publishing needs a native toolchain: Visual Studio "Desktop development with C++" on Windows,
  `clang` and `zlib1g-dev` on Linux, Xcode command line tools on macOS.
- The script engines (QuickJS-NG and Lua 5.4) are native libraries built from pinned sources by `pwsh native/Build-Natives.ps1`
  (PowerShell 7, CMake and a C compiler: MSVC on Windows, clang on Linux and macOS). The first build of `Yaapic.Scripting` runs
  it for you when `artifacts/native/<rid>` is missing; no binary is committed (see [docs/dependencies.md](docs/dependencies.md)).
- The WinUI front-end builds on Windows only and needs the Windows 11 SDK 10.0.26100 (target `net11.0-windows10.0.26100`).

```bash
git clone https://github.com/Yaapic/yaapic.git
cd yaapic
dotnet build Yaapic.sln -c Release
dotnet test --solution Yaapic.sln -c Release
dotnet run --project src/Yaapic.App.WinUI -c Release
```

On macOS and Linux use the cross-platform solution filter and the Avalonia app instead:

```bash
dotnet build Yaapic.CrossPlatform.slnf -c Release
dotnet test --solution Yaapic.CrossPlatform.slnf -c Release
dotnet run --project src/Yaapic.App.Avalonia -c Release
```

The build must end with 0 warnings and 0 errors, and all tests must pass. To check what CI checks, also publish with
Native AOT and run the binary:

```bash
dotnet publish src/Yaapic.App.Avalonia -c Release -r <rid> -p:PublishAot=true -o publish
```

(`win-x64`, `linux-x64` or `osx-arm64`; use `src/Yaapic.App.WinUI` on Windows.) Any `IL2xxx` or `IL3xxx` warning is a
failure.

## Repository layout

| Path | Content |
|---|---|
| `src/Yaapic.Domain` | Plain models and enums, no dependencies |
| `src/Yaapic.Core` | Use cases and ports (HTTP, storage, variables, scripting, secrets) |
| `src/Yaapic.Infrastructure` | Port implementations (HTTP client, YAML workspace files, encrypted secret vault) |
| `src/Yaapic.Scripting` | Script engines (QuickJS-NG for JavaScript, Lua 5.4) and the `yaapic` / `yaapic` API preludes |
| `src/Yaapic.UI.Abstractions` | UI-facing interfaces (dialogs, code editor) |
| `src/Yaapic.ViewModels` | MVVM view models, shared by both front-ends |
| `src/Yaapic.Composition` | Wires the object graph for the App projects |
| `src/Yaapic.Cli` | The `yaapic-cli` command-line runner, ADR 0022 |
| `src/Yaapic.Design.Tokens` | Design token generator shared by the front-ends |
| `src/Yaapic.App.WinUI`, `src/Yaapic.App.Avalonia` | Front-ends: views only, no business logic |
| `tests/` | One test project per library, plus `Yaapic.Architecture.Tests` |
| `native/` | Build script and pinned sources for the native script engines |
| `design/`, `tools/` | Design assets and tokens; screenshot tooling |
| `docs/` | [Architecture](docs/architecture.md), [ADRs](docs/adr), [dependencies](docs/dependencies.md), [file format](docs/file-format.md), [authentication](docs/authentication.md), [response tools](docs/response-tools.md), [import and export](docs/import-export.md), [automation](docs/automation.md), [task cards](docs/tasks/README.md) |

## Scripts and secrets

Requests, folders and collections can have a pre-request and a post-response script, each in JavaScript or Lua, written
against the `yaapic.*` API (`yaapic.variables`, `yaapic.environment`, `yaapic.request`, `yaapic.response`, `yaapic.test`,
`yaapic.expect`, `yaapic.sendRequest`, `console`); scripts written for Postman use `pm` and need converting to `yaapic` (a converter is planned). A collection script runs first, then its folders, then the request, in both phases; a
pre-request error cancels the send, a post-response error keeps the response. Each block runs in its own sandbox (no file
system, no timers, 5 s and 64 MiB per block). The console panel and the response "Tests" tab show the output. What is
supported and what differs from Postman: [docs/scripting-compatibility.md](docs/scripting-compatibility.md); the design is
in [ADR 0009](docs/adr/0009-scripting.md).

A variable can be marked secret. Its value is never written to the workspace: it lives in an encrypted vault file per user
and workspace, outside the workspace (`%APPDATA%\Yaapic\vaults\<workspace id>.vault` on Windows,
`~/Library/Application Support/Yaapic/vaults` on macOS, `$XDG_DATA_HOME/Yaapic/vaults` or `~/.local/share/Yaapic/vaults` on Linux), so it
never reaches Git. The vault key is protected by DPAPI (Windows), the Keychain (macOS), the Secret Service (Linux) or a
passphrase. See [ADR 0010](docs/adr/0010-secret-vault.md) and [docs/file-format.md](docs/file-format.md).

## Authentication and response tools

Besides Basic, Bearer and API key, a request can use **OAuth 2.0** (client credentials, authorization code with PKCE, password,
automatic refresh), **JWT** signing (HS, RS and ES algorithms), **Digest** and **AWS Signature v4**: see
[docs/authentication.md](docs/authentication.md). **Client certificates** (mTLS) are configured per host and kept outside the
workspace. Each response has a **Timing** tab (DNS, connect, TLS, waiting, download) and shows the HTTP version used, which you
can choose per request (HTTP/3 is experimental). A **Diff** tab compares the response with the previous one or a pinned baseline,
**Generate code** turns a request into cURL, JavaScript, Python, C#, PowerShell or Go, and **Decode JWT** inspects a token. See
[docs/response-tools.md](docs/response-tools.md).

## Import and export

**Import** collections, environments and requests from Postman (v2.0 and v2.1), OpenAPI 3.x and Swagger 2.0 (JSON or YAML), cURL
commands, HAR files, Insomnia v4 exports and Bruno collection folders; a preview lists what was converted, skipped or lost
before anything is written. **Export** to Postman v2.1, OpenAPI 3.0 (inferred), Insomnia v4 and Bruno (zip); secret values are
never exported. See [docs/import-export.md](docs/import-export.md).

## Automation

The **Runner** sends every request of a folder in order, for several iterations, optionally driven by a CSV or JSON data file
(`{{column}}` variables, `yaapic.iterationData`, `setNextRequest`, `skipRequest`), and exports JSON or JUnit reports. **Load tests**
run virtual users (fixed or ramp-up) against a folder with live metrics, charts and a JSON report. **Mock servers** answer with
canned, templated responses on `127.0.0.1` (routes kept in `mocks/*.mock.yaml`, CORS, request log, generation from a folder).
**Monitors** run a folder on a schedule while Yaapic is open and keep a per-user history. **Flows** chain saved requests and small logic blocks (conditions, loops, delays, variables, assertions, sub-flows) on a visual
canvas and run them with results and reports ([flows](docs/automation.md#flows)). **`yaapic-cli`** runs a folder or a flow from the command
line for CI and writes a JUnit or JSON report ([command line](docs/automation.md#command-line-yaapic-cli)). See [docs/automation.md](docs/automation.md).

## Language and accent colour

The interface is available in English and French, and the accent colour is yours to pick (presets or any `#RRGGBB`): open **Settings**. See [docs/personalization.md](docs/personalization.md).

## Architecture rules

Dependencies only point downwards; the table is in [docs/architecture.md](docs/architecture.md) and is enforced by
`tests/Yaapic.Architecture.Tests`. In short: `Domain` depends on nothing, `Core` only on `Domain`, `ViewModels` never on
`Infrastructure` or an App project, and App projects hold no business logic. Other rules:

- No reflection, `dynamic` or `Expression.Compile` (Native AOT); JSON only through `System.Text.Json` source generators.
- A new third-party package needs a justification in [docs/dependencies.md](docs/dependencies.md) first.
- Code, comments and docs are in English. Every public type and member has an XML doc comment (CS1591 is an error).
- Formatting is checked in CI with `dotnet format --verify-no-changes`.

## Work is split into task cards

Each unit of work is a card in [docs/tasks](docs/tasks/README.md) with a goal, design decisions, acceptance criteria
and a suggested commit message. The index lists status and dependencies.

With Claude Code, the `/next-task` skill ([.claude/skills/next-task](.claude/skills/next-task/SKILL.md)) picks the
first `todo` card whose dependencies are `done` (or the one you name, e.g. `/next-task M1-28`), implements it
tests-first, runs the build, tests and AOT checks, ticks the card, updates the index and makes one commit. Cards are
done on a single branch per phase, not one branch per card. Commits are GPG-signed and pushed.

## Continuous integration and dependencies

GitHub Actions ([.github/workflows/ci.yml](.github/workflows/ci.yml)) builds, tests, publishes with Native AOT and
smoke-runs the binary on Windows, Linux and macOS for every pull request. Dependabot is enabled
([.github/dependabot.yml](.github/dependabot.yml)): weekly NuGet and GitHub Actions updates. The .NET SDK itself is
pinned on purpose and not updated automatically.

## License

See [LICENSE](LICENSE).
