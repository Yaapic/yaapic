# Architecture decision records

| ADR | Title | Status |
|---|---|---|
| [0001](0001-script-engines.md) | Script engines | Accepted |
| [0002](0002-code-editor.md) | Code editor control | Proposed |
| [0003](0003-dynamic-grpc.md) | Dynamic gRPC calls | Accepted, detailed by ADR 0027 |
| [0004](0004-http3-and-sdk.md) | HTTP/3 and .NET SDK version | Accepted (SDK), Accepted (HTTP/3 scope, confirmed in M4) |
| [0005](0005-storage-format.md) | Storage format | Accepted |
| [0006](0006-shared-design-tokens.md) | Shared design tokens | Accepted |
| [0007](0007-git-client.md) | Git client | Accepted |
| [0008](0008-collections-globals-history-storage.md) | Collections, globals and history storage | Accepted |
| [0009](0009-scripting.md) | Scripting architecture, host protocol and file format | Accepted |
| [0010](0010-secret-vault.md) | Secret vault | Accepted |
| [0011](0011-distribution-and-updates.md) | Distribution and automatic updates | Accepted |
| [0012](0012-localization-and-accent.md) | Localization (FR/EN) and accent colour | Accepted |
| [0013](0013-advanced-authentication.md) | Advanced authentication | Accepted |
| [0014](0014-transport-certificates-timings.md) | Transport, client certificates, timings and HTTP version | Accepted |
| [0015](0015-response-diff-and-code-generation.md) | Response diff and code generation | Accepted |
| [0016](0016-import-export-architecture.md) | Import and export architecture | Accepted |
| [0017](0017-import-export-formats.md) | Import and export formats, mappings and losses | Accepted |
| [0018](0018-collection-runner.md) | Collection runner, iteration data and run reports | Accepted |
| [0019](0019-load-tests.md) | Load tests | Accepted |
| [0020](0020-mock-servers.md) | Mock servers | Accepted |
| [0021](0021-monitors.md) | Monitors | Accepted |
| [0022](0022-command-line-runner.md) | Command-line runner | Accepted |
| [0023](0023-automation-views-in-main-window.md) | Automation views in the main window | Accepted |
| [0024](0024-protocol-requests.md) | Protocol requests | Accepted |
| [0025](0025-graphql-and-soap.md) | GraphQL and SOAP over HTTP | Accepted |
| [0026](0026-realtime-protocols.md) | WebSocket, SSE, Socket.IO and MQTT | Accepted |
| [0027](0027-grpc.md) | gRPC | Accepted |
| [0028](0028-mock-route-conditions.md) | Conditional matching for mock routes | Accepted |
| [0029](0029-detachable-automation-views.md) | Detachable automation views (Monitors first) | Accepted |
| [0030](0030-user-wiki.md) | User documentation as a GitHub wiki | Accepted |
| [0031](0031-flows.md) | Flows: model, file format and canvas editor | Accepted |
| [0032](0032-flow-execution.md) | Flow execution, results, reports and command line | Accepted |
| [0033](0033-plugins.md) | Plugins | Accepted |
| [0034](0034-plugin-security.md) | Plugin security: sandbox, permissions, trust and secrets | Accepted |
| [0035](0035-ai-assistant.md) | Optional AI assistant | Accepted |
| [0036](0036-ai-privacy-and-providers.md) | AI assistant privacy, providers and API keys | Accepted |
| [0037](0037-sub-flows.md) | Sub-flows: a flow used as a node of another flow | Accepted |
| [0038](0038-ai-in-ci.md) | AI in CI: `yaapic-cli ai` and the CLI agent provider | Accepted |

Each ADR has a status, the options considered, the Native AOT risks and the decision. A "Proposed" ADR is confirmed by
the card that first needs it.
