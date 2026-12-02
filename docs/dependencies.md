# Dependencies

Every third-party dependency needs a written justification here before it is added to `Directory.Packages.props`.

| Package | Version | Used by | Justification |
|---|---|---|---|
| xunit.v3 | 4.0.2 | Yaapic.Architecture.Tests | Test framework with native Microsoft.Testing.Platform support, required by `dotnet test --solution`. Test-only, never shipped. |
| VYaml | 1.5.0 | Yaapic.Infrastructure | YAML serialisation for the workspace file format (ADR 0005). MIT, source-generated `[YamlObject]` formatters, no reflection, Native AOT. Verified in M1-10, see below. |
| Velopack | 1.2.161 | Yaapic.Infrastructure | Installer hooks and automatic updates from GitHub Releases on Windows, macOS and Linux (ADR 0011). MIT. Native AOT publish verified with no warnings (R-01 spike and R-04). The `vpk` pack tool is pinned in the release workflow (R-08), not a package reference. |
| CommunityToolkit.Mvvm | 8.4.2 | Yaapic.ViewModels | `ObservableObject`, `[ObservableProperty]` and `[RelayCommand]` source generators for ViewModels. MIT, first-party .NET Foundation; generated code is reflection-free on the paths we use (`ObservableValidator` and `Messenger.RegisterAll` are forbidden). |
| Microsoft.WindowsAppSDK | 2.6.5 | Yaapic.App.WinUI | WinUI 3 runtime and XAML compiler; first-party, Native AOT supported. Target `net11.0-windows10.0.26100` (M2-68); verified with `LoomEditor.WinUI` 0.4.0 and `FluentIcons.WinUI` 2.2.344 (restore, build, AOT publish without IL2xxx/IL3xxx). Minimum OS stays Windows 10 2004 (`10.0.19041.0`). |
| LoomEditor.WinUI | 0.6.0 | Yaapic.App.WinUI | Code editor of the request and response bodies behind `ICodeEditor` (ADR 0002): syntax colours from the Yaapic tokens, line numbers and large text on WinUI, where no other mature editor exists. MIT. Restore, build and Native AOT publish with Windows App SDK 2.6.5 give 0 warnings and 0 IL2xxx/IL3xxx; the AOT exe renders, edits and recolours on theme change (M2-69). |
| LoomEditor.Avalonia | 0.6.0 | Yaapic.App.Avalonia | Code editor of the request and response bodies behind `ICodeEditor` (ADR 0002), the Avalonia twin of LoomEditor.WinUI: syntax colours from the Yaapic tokens, line numbers, folding and large text, with no TextMate registry or grammar files to bundle. MIT. Requires `Avalonia >= 12.1.5` (the Avalonia packages moved from 12.1.4 to 12.1.5 for it). Restore, build and Native AOT publish give 0 new IL2xxx/IL3xxx (only the two existing `Avalonia.Win32` ILC messages); the publish ships `onig.dll` (native regex engine of the grammars). The AOT exe renders, edits, folds and recolours on theme change (M2-70). |
| Microsoft.Windows.SDK.BuildTools | 10.0.26100.7463 | Yaapic.App.WinUI | Build-time tooling required by Windows App SDK projects. Not shipped. |
| QuickJS-NG | v0.18.0 | Yaapic.Scripting | JavaScript engine (ADR 0001, ADR 0009). MIT. Native library built from source by `native/Build-Natives.ps1`, shipped next to the exe, loaded with `LibraryImport`. |
| Lua | 5.4.8 | Yaapic.Scripting | Lua engine (ADR 0001, ADR 0009). MIT. Native library built from source by `native/Build-Natives.ps1`, shipped next to the exe, loaded with `LibraryImport`. |
| Lua shim (`native/lua/yaapic_lua.c`) | in repo | Yaapic.Scripting | Not a package: our own C file compiled into the `lua54` library (M3-24). A Lua error is a `longjmp`, which must not cross a managed frame under Native AOT, so the bindings call only its non-raising `yl_*` functions. |
| Grpc.Net.Client | 2.85.0 | Yaapic.Infrastructure | gRPC client behind `IGrpcInvoker` with byte-array marshallers (ADR 0003, ADR 0027, M7-39). Apache-2.0. Native AOT checked in the M7-02 spike: 0 IL2xxx/IL3xxx, a unary call ran in an AOT exe, about 4.4 MiB added. |
| Grpc.AspNetCore | 2.85.0 | Yaapic.Infrastructure.Tests | Kestrel gRPC test server (with the `Microsoft.AspNetCore.App` framework reference and Grpc.Tools compiling a test `.proto` for the server only) for the invoker tests (M7-39). Apache-2.0. Test-only, never shipped. |
| MQTTnet | 5.2.0.1603 | Yaapic.Infrastructure | MQTT 3.1.1 and 5.0 client behind `IMqttConnector` (ADR 0026, M7-26). MIT. Native AOT checked in the M7-02 spike (`docs/spikes/m7-protocols.md`): 0 IL2xxx/IL3xxx, connect, subscribe, publish and receive ran in an AOT exe, about 4.7 MiB added. No managed client: no automatic reconnection. |
| MQTTnet.Server | 5.2.0.1603 | Yaapic.Infrastructure.Tests | In-process loopback broker for the MQTT connector tests (M7-26). MIT. Test-only, never shipped. |
| System.Security.Cryptography.ProtectedData | 10.0.14 | Yaapic.Infrastructure | Windows DPAPI key protector of the secret vault (ADR 0010, M3-48). MIT, first-party. See "Secret vault" below. |

Milestone 2 (editor, collections, environments, history, command palette) added the two code editor packages above (`LoomEditor.WinUI`, `LoomEditor.Avalonia`). Both moved to 0.6.0 after milestone 3 for the bundled Lua grammar (script editors highlight JavaScript and Lua).

Milestone 3 (scripting, secret vault): added QuickJS-NG v0.18.0, Lua 5.4.8 (native libraries built from pinned sources, plus the Lua shim) and `System.Security.Cryptography.ProtectedData` 10.0.14. AES-GCM, PBKDF2 and `System.Text.Json` come from the framework. `LoomEditor.*` 0.6.0 is the Milestone 2 package at a newer version (bundled Lua grammar).

Milestone 4 (advanced authentication, mTLS, timings, diff, code generation): **no new package**. OAuth 2.0, JWT, Digest and AWS
Signature v4 use `System.Security.Cryptography`, `HttpClient` and `System.Text.Json` from the framework; the loopback redirect
receiver is a `TcpListener`; client certificates use `X509CertificateLoader`; timings use `SocketsHttpHandler` callbacks; the
diff is our own Myers implementation; the code generators build strings. The end-to-end tests may optionally use external tools
when present (`curl`, `node`, `python`, `pwsh`, `gofmt`) to check generated code; they are skipped when a tool is missing and
none is needed to build or run Yaapic. `LoomEditor.*` stays at 0.6.0 (no grammar for shell, PowerShell and Go, see
[ADR 0015](adr/0015-response-diff-and-code-generation.md)).

Milestone 5 (import and export): **no new package**. JSON reading and writing use `System.Text.Json` (`JsonDocument`,
`Utf8JsonWriter`), the Bruno zip export uses `System.IO.Compression`, and the importers' patterns use regex source
generation, all from the framework. VYaml (already referenced) reads YAML into the neutral `DataNode` tree; the YAML writer of
the OpenAPI export is our own code (see [ADR 0016](adr/0016-import-export-architecture.md) and the
[YAML spike](spikes/m5-yaml-tree.md)).

Milestone 6 (automation): **no new package**. The mock server uses `System.Net.Sockets` (`TcpListener` on the loopback address),
the JUnit report uses `XmlWriter`, the JSON reports use `Utf8JsonWriter`, the monitor history uses `System.Text.Json` source
generators and the scheduler uses `TimeProvider` and `PeriodicTimer`, all from the framework. VYaml (already referenced) reads and
writes the mock and monitor files. The load charts are polylines drawn by the views, with no chart library (see
[ADR 0018](adr/0018-collection-runner.md), [ADR 0019](adr/0019-load-tests.md), [ADR 0020](adr/0020-mock-servers.md) and
[ADR 0021](adr/0021-monitors.md)).

## Native libraries (M3-15)

`native/versions.json` pins, for QuickJS-NG and Lua, the source URL, the tag, the SHA-256 of the source archive and the
licence file. `native/Build-Natives.ps1` (PowerShell 7, Windows, Linux and macOS) downloads the archives into
`artifacts/native/_src` (the primary `url`, then the optional `mirrors`, a few attempts each: lua.org often times out
from hosted runners; a mirror can only serve the pinned archive), fails on a hash mismatch, builds them with CMake (MSVC on Windows, clang elsewhere) and writes
`quickjs-ng` and `lua54` to `artifacts/native/<rid>/` (`win-x64`, `linux-x64`, `osx-arm64`). A second run does nothing.
`Yaapic.Scripting` runs the script when that folder is missing and copies the libraries and
`native/THIRD-PARTY-NOTICES.md` next to every app build and publish. No binary is committed.

`native/lua/yaapic_lua.c` (M3-24) is compiled into the `lua54` library. A Lua error is a `longjmp`, which must never cross a managed frame under Native AOT, so the bindings call only the non-raising `yl_*` shim (`yl_new`, `yl_close`, `yl_open_libs`, `yl_set_host`, `yl_set_limits`, `yl_last_abort`, `yl_run`, `yl_alloc`, `yl_free`, `yl_now_ms`), never the Lua API itself. The shim owns the memory-limited allocator, the restricted library set, the deadline and cancel hook and the traceback handler. `Build-Natives.ps1` rebuilds when the shim changes.

Native AOT: `tools/NativeSmoke` and `Yaapic.App.WinUI` publish with 0 IL2xxx/IL3xxx and run the engines (M3-16, M3-24).
Only `win-x64` was built and run locally; the `linux-x64` and `osx-arm64` builds (clang, `libqjs.so`/`libqjs.dylib`,
`install_name_tool`) are covered by CI but were not verified by hand (M3-15 Notes).

To update a version: change `tag`, `url`, `archive`, `folder` and `sha256` in `native/versions.json` (compute the hash
with `Get-FileHash`), update `native/THIRD-PARTY-NOTICES.md` and the rows above, then run
`pwsh native/Build-Natives.ps1 -Force`. Delete `artifacts/native/<rid>` to make the next MSBuild build rebuild it.

## Secret vault (ADR 0010)

The vault adds one package, for Windows DPAPI; AES-GCM, PBKDF2 and `System.Text.Json` are part of the framework.

| Package | Version | License | Why | Native AOT |
|---|---|---|---|---|
| `System.Security.Cryptography.ProtectedData` | 10.0.14 | MIT (first-party) | DPAPI key protector (M3-48); referenced by `Yaapic.Infrastructure` on every OS, throws `PlatformNotSupportedException` off Windows, which the protector reports as unavailable | `Yaapic.App.WinUI` publishes with 0 IL2xxx/IL3xxx |

## Architecture tests: NetArchTest

NetArchTest was not adopted. The dependency rules are project-level, so `Yaapic.Architecture.Tests` checks the
`ProjectReference` items of each csproj directly (an unused reference is not emitted into the assembly, so a type-level
check would miss it). No extra package and no reflection-based tooling are needed. NetArchTest compatibility with
Native AOT was not evaluated; revisit if type-level rules (namespaces, naming) are needed.

## VYaml: Native AOT check (M1-10)

VYaml 1.5.0 (latest stable on nuget.org at the time). A scratch console project (not committed) referenced
`Yaapic.Infrastructure` and round-tripped a `[YamlObject]` type holding a string, a nested `[YamlObject]`, a `List<T>`
of objects and a multi-line string. `dotnet publish -c Release -r win-x64 -p:PublishAot=true` produced **0 IL2xxx/IL3xxx
warnings**, and the published binary ran and the round trip matched.

Multi-line strings are emitted as **literal block scalars** (`|`), so scripts and bodies stay readable in diffs.
Property names are emitted in camelCase by default (`openRequests`), matching the file format.

## Bundled assets

| Asset | Version | Licence | Used by | Source | Justification |
|---|---|---|---|---|---|
| JetBrains Mono (variable) | 2.304 | SIL OFL 1.1 (`Assets/Fonts/OFL.txt`) | Yaapic.App.WinUI, Yaapic.App.Avalonia | <https://github.com/JetBrains/JetBrainsMono/releases/tag/v2.304> | Code font of the design system (`type.code`): URLs, headers and bodies are always monospace. |

## History: LoomEditor.WinUI (M1-44, M2-68, M2-69)

Rejected by M1-44, unblocked by M2-68 (Windows App SDK 2.6.5, 26100 target), adopted by M2-69 (`LoomEditor.WinUI` 0.4.0,
see the table above). `LoomEditor.Avalonia` 0.5.0 followed on Avalonia in M2-70 (AvaloniaEdit + TextMate was planned and abandoned). The text below is the historical M1-44 finding.

`LoomEditor.WinUI` `0.2.0-alpha.5` (MIT, WinUI 3 code editor ported from Monaco, TextMate grammars, line numbers,
folding, `Theme` from a VS Code theme JSON, `IsReadOnly`, `ResetText`, `Model.ContentChanged`) was evaluated and
**rejected for now**: it does not resolve for `net11.0-windows10.0.19041.0` with the current Windows App SDK.

- The package ships its assemblies only under `lib/net11.0-windows10.0.26100`; at the project's `...19041.0`
  target NuGet restores it with no compile reference (`The type or namespace name 'LoomEditor' could not be found`).
- At target `...26100.0` the restore fails with `NU1605`: the package depends on `Microsoft.WindowsAppSDK >= 2.5.1`,
  the project uses 1.8.260921001.

Adopting it therefore means moving the whole WinUI app to Windows App SDK 2.x and a 26100 target, which is a platform
decision outside the card. The AOT and runtime checks were not run for that reason. The views use `CodeEditorView`
(ADR 0002) over a borderless `TextBox`, so switching later only changes that one control.

## System.Text.Json (history store, M2-55)

`FileHistoryStore` writes `.yaapic/history.jsonl` with source-generated `System.Text.Json` (`HistoryJsonContext`, no
reflection). `System.Text.Json` is part of the framework: no new package.

## Protobuf well-known types (M7-31)

`WellKnownProtos` embeds trimmed copies of `google/protobuf/{any,duration,empty,field_mask,struct,timestamp,wrappers}.proto`
from the protobuf repository so imports resolve offline. Copyright 2008 Google Inc. All rights reserved. BSD-3-Clause
(https://developers.google.com/open-source/licenses/bsd). The license header is kept in each embedded file. No package.
