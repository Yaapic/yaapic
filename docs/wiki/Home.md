# Yaapic

Yaapic is a fast, local-first API client. No account, no telemetry. Your requests live as plain files in a folder on your computer, so
you can keep them in Git next to your code.

![Yaapic with the Bookstore API collection tree on the left, a Create order request in the middle and its response with two passed tests below](images/01-home-overview.png)

## Start here

1. [Installation and updates](Installation-and-Updates): download Yaapic and start it.
2. [Getting started](Getting-Started): the main window and your first request.
3. [Troubleshooting and FAQ](Troubleshooting-and-FAQ): when something does not work as expected.

## What you can do

**Get started**

- [Installation and updates](Installation-and-Updates): installers, the first start and updates.
- [Getting started](Getting-Started): the main window, a first request, saving it.
- [Workspace and files](Workspace-and-Files): the folder that holds your work, and what stays per user.

**Requests**

- [Sending HTTP requests](Sending-HTTP-Requests): methods, parameters, headers, bodies and settings.
- [Working with responses](Working-with-Responses): Pretty and Raw views, headers, timing and diff.
- [Code generation and JWT decoder](Code-Generation-and-JWT-Decoder): turn a request into code, read a token.
- [Collections, folders and history](Collections-Folders-and-History): organise requests and find past ones.
- [Environments and variables](Environments-and-Variables): `{{variables}}` and their scopes.
- [Secrets and the vault](Secrets-and-the-Vault): keep secret values out of your files.
- [Authentication](Authentication): Basic, Bearer, API key, OAuth 2.0, JWT, Digest, AWS Signature v4 and client certificates.

**Scripting**

- [Scripting](Scripting): pre-request and post-response scripts and tests in JavaScript or Lua.
- [Script API reference](Script-API-Reference): every member of the `yaapic` object.

**Import and export**

- [Import and export](Import-and-Export): bring in Postman, OpenAPI, Insomnia, Bruno, HAR or cURL, and export your collection.

**Automation**

- [Collection runner](Collection-Runner): run a folder, with data files and reports.
- [Flows](Flows): chain requests and logic blocks on a canvas.
- [Flow examples](Flows-Examples): worked flows and a sub-flow with the Star Wars API.
- [Command-line runner](Command-Line-Runner): run a folder or a flow from a terminal or a CI job.
- [Load tests](Load-Tests): many virtual users against a folder, with live charts.
- [Mock servers](Mock-Servers): serve your requests as a local fake API.
- [Monitors](Monitors): run a folder on a schedule while Yaapic is open.

**Extend and assist**

- [Plugins](Plugins): add code generators, importers, exporters, authentication methods and snippets, with your approval.
- [AI assistant](AI-Assistant): optional and off by default; explain responses, write tests, build requests from a description.

**Protocols**

- [WebSocket, SSE and Socket.IO](WebSocket-SSE-and-Socket-IO): connections with a message log.
- [MQTT](MQTT): connect to a broker, subscribe and publish.
- [gRPC](gRPC): call services by server reflection or from `.proto` files.
- [GraphQL and SOAP](GraphQL-and-SOAP): a schema explorer and a SOAP fault banner.

**Settings and help**

- [Personalization](Personalization): language, accent colour and pane widths.
- [Keyboard shortcuts and command palette](Keyboard-Shortcuts-and-Command-Palette): every shortcut of the app.
- [Troubleshooting and FAQ](Troubleshooting-and-FAQ): common problems and the known limits of 0.6.0.

## Platforms

| System | App | What this wiki covers |
|---|---|---|
| Windows | WinUI app | Everything. The screenshots are from this app |
| macOS and Linux | Avalonia app | The same features, except in 0.6.0: the Plugins and AI assistant views (written for Windows so far), the WebSocket, SSE, Socket.IO, MQTT and gRPC views, the GraphQL schema explorer and SOAP fault banner, the mock route conditions, the detached Monitors window and the Flows view (not run on those systems yet) |

Each page says where the macOS and Linux app differs. The command-line runner works on all three systems.

## Report a problem

Open an issue on the [issue tracker](https://github.com/Yaapic/yaapic/issues). Say which version you run (**Settings** shows it), your
system, what you did and what you saw. Do not paste secrets or tokens.

## License

Yaapic is released under the MIT license. See the [LICENSE](https://github.com/Yaapic/yaapic/blob/main/LICENSE) file of the repository.
