# Workspace file format v1

Decision records: [ADR 0005](adr/0005-storage-format.md), [ADR 0008](adr/0008-collections-globals-history-storage.md). Serialised with VYaml (`[YamlObject]` types).

## Layout

```
<workspace>/
  .gitignore                      contains ".yaapic/"
  .yaapic/session.yaml            per-user state, never committed
  .yaapic/history.jsonl           per-user send history, never committed
  .yaapic/workspace.id            workspace GUID (names the user's vault file), never committed
  globals.yaml                    global variables (optional)
  requests/<slug>.request.yaml    unfiled request
  requests/<folder-slug>/         top-level folder = collection
    folder.yaml                   marks the directory as a folder
    <slug>.request.yaml           request in the folder
    <sub-slug>/folder.yaml        nested folder
  environments/<slug>.env.yaml    one environment per file
  mocks/<slug>.mock.yaml          one mock server per file
  monitors/<slug>.monitor.yaml    one monitor per file
  flows/<slug>.flow.yaml          one flow per file
```

A directory under `requests/` without `folder.yaml` is ignored and reported as a listing error. Siblings are sorted
folders first, then requests, each by name (ordinal, ignoring case), then by id; there is no manual ordering.

## Request file

```yaml
version: 1
id: 6f1c...            # GUID, "D" format
name: Get users
method: GET            # GET | POST | PUT | PATCH | DELETE | HEAD | OPTIONS (upper case)
url: "{{baseUrl}}/users"
params:
  - key: page
    value: "1"
    enabled: true
headers:
  - key: Accept
    value: application/json
    enabled: true
body:
  type: none           # none | raw | urlencoded | form-data | binary | graphql
  contentType: json    # text | json | xml | html | javascript
  text: ""
  fields:              # urlencoded and form-data
    - key: avatar
      value: C:\img\a.png   # a path when kind is file
      enabled: true
      kind: text       # text | file
  file: ""             # binary: path of the file to send
  variables: ""        # graphql: variables as JSON text; omitted when empty
  operationName: ""    # graphql: operation to run; omitted when empty
auth:
  type: none           # none | basic | bearer | apikey | oauth2 | jwt | digest | awsv4 | plugin
  username: ""         # basic, digest
  password: ""         # basic, digest
  token: ""            # bearer
  key: ""              # apikey
  value: ""            # apikey
  in: header           # apikey: header | query
settings:
  followRedirects: true
  timeoutSeconds: 0    # 0 = application default (30 s)
  httpVersion: http2   # optional, milestone 4: http1 | http2 | http3; omitted when default
scripts:               # optional on read, see ADR 0009
  preRequest:
    language: javascript   # javascript | lua
    source: |
      yaapic.environment.set("ts", Date.now().toString());
  postResponse:
    language: javascript
    source: ""
```

Key order: `version, id, name, method, url, params, headers, body, auth, settings, scripts`; inside `body`:
`type, contentType, text, fields, file`; inside `scripts`: `preRequest, postResponse`, each with `language, source`.
Keys added in milestone 2 or later (including `scripts`) are optional on read (missing = default: both blocks empty,
`javascript`).

The stored `url` never contains the query of the `params` table. The editor shows the URL with the enabled params
appended and keeps both in sync. A legacy URL that already contains `?a=b` is read as is; the editor moves that inline
query to the front of the params list on load.

### GraphQL body (milestone 7)

```yaml
body:
  type: graphql
  text: |
    query Q($id: ID!) { user(id: $id) { name } }
  variables: |
    { "id": "1" }
  operationName: Q
```

`text` is the query; `variables` (JSON text) and `operationName` are written only for GraphQL bodies and only when not empty
(ADR 0025).

## Protocol requests (milestone 7)

Same file, still `version: 1`. `protocol:` (after `name`) is written only when the request is not HTTP:
`websocket | sse | socketio | mqtt | grpc`; a missing or unknown value reads as HTTP. For a non-HTTP request `method`, `body`,
`settings.followRedirects` and `settings.httpVersion` are not written and read back as their defaults. Only the section of the
request's protocol is written, after `scripts`, and only the keys that differ from the default; a section with no such key is omitted.
Out-of-range numbers are clamped on read.

```yaml
protocol: websocket
websocket:
  subprotocols: chat, json   # default empty
  message: |                 # default empty
    {"hello": "world"}
  messageFormat: json        # text (default) | json | base64
```

```yaml
protocol: sse                # no options section
```

```yaml
protocol: socketio
socketio:
  path: /io/                 # default /socket.io/
  namespace: /admin          # default /
  auth: '{"token":"t"}'      # default empty
  event: chat
  args: '["hi"]'
  ack: true                  # default false
```

```yaml
protocol: mqtt
mqtt:
  clientId: cid
  username: u
  password: "{{mqttPassword}}"
  version: "5.0"             # 3.1.1 (default) | 5.0
  keepAliveSeconds: 30       # 0 to 65535, default 60
  cleanSession: false        # default true
  subscriptions:
    - topic: sensors/#
      qos: 1                 # 0 to 2
      enabled: true
  topic: sensors/led
  payload: "on"
  payloadFormat: text        # text (default) | json | base64
  qos: 1                     # default 0
  retain: true               # default false
```

```yaml
protocol: grpc
grpc:
  source: files              # reflection (default, omitted) | files
  protoFiles: [protos/greet.proto]
  importPaths: [protos]
  method: greet.Greeter/SayHello
  message: |
    {"name": "Yaapic"}
```

## Folder file

Keys, in order: `version: 1`, `id`, `name`, `description`, `variables` (same list shape as `params`), `scripts` (same
shape as in the request file, optional on read; a top-level folder's scripts are the collection scripts). Only the
variables of a top-level folder are used (collection variables); nested folders keep the key for later. Scripts exist on every folder level.

A script `source` that starts with a space or a tab is written as a double-quoted scalar (the YAML library emits an
unparsable literal block for it); this applies to request and folder files alike, and both forms read back identically.

## Globals file

`<workspace>/globals.yaml`: `version: 1`, `variables` (same list shape as `params`). A missing file means no globals.

## Secret variables

A variable row of an environment, a folder or the globals file may carry `secret: true` (default `false`, omitted when
false). The row then keeps `value: ""` in the YAML: the real value lives in the per-user vault
(`<user data dir>/Yaapic/vaults/<workspaceId>.vault`, outside the workspace, never in Git), see
[ADR 0010](adr/0010-secret-vault.md). `.yaapic/workspace.id` holds the workspace GUID (one line, "D" format), created on
first use. A fresh clone has no vault, so its secret variables are unresolved until the values are entered again.

```yaml
variables:
  - key: token
    value: ""
    secret: true
```

Only variable lists carry the flag: it is ignored on read and never written for request params, headers or form fields.
Auth fields (`password`, `token`, API key value) are not secret-aware: they stay plain text. Write `{{name}}` in the
field and define `name` as a secret variable instead.

## Vault file (per user, not part of the workspace)

`<user data dir>/Yaapic/vaults/<workspaceId>.vault` (`%APPDATA%` on Windows, `~/Library/Application Support` on macOS,
`$XDG_DATA_HOME` or `~/.local/share` on Linux). It is written by the application only, never hand-edited and never
committed; the file is replaced atomically (temp file, then move) and is `0600` on Unix. It is indented JSON
(`System.Text.Json` source generators, camelCase keys), see [ADR 0010](adr/0010-secret-vault.md):

```json
{
  "version": 1,
  "protector": "passphrase",
  "wrappedKey": "<base64>",
  "kdf": { "algorithm": "pbkdf2-sha512", "iterations": 600000, "salt": "<base64>" },
  "entries": [
    { "kind": "Environment", "owner": "6f1c...", "name": "token", "nonce": "<base64>", "ciphertext": "<base64>", "tag": "<base64>" }
  ]
}
```

`protector` is `passphrase`, `dpapi`, `keychain` or `secret-service`; `kdf` is `null` unless the protector is
`passphrase`. `kind` is `Environment`, `Collection` (top-level folder id) or `Globals` (owner is the empty GUID).
A different `version` is refused.

## Authentication (milestone 4)

The `oauth2`, `jwt`, `digest` and `awsv4` authentication kinds are described in
[ADR 0013](adr/0013-advanced-authentication.md).

`auth.type: oauth2` adds a nested `auth.oauth2` mapping, written only for that type (ignored on read for any other
type). A missing key reads as the default, and an unknown `grant`, `clientAuth` or `placement` value reads as the
default without error:

```yaml
auth:
  type: oauth2
  oauth2:
    grant: client_credentials   # client_credentials | authorization_code | password
    tokenUrl: https://idp.example.com/token
    authorizationUrl: ""        # authorization_code only
    clientId: "{{clientId}}"
    clientSecret: "{{clientSecret}}"
    scope: read write
    audience: ""
    username: ""                # password grant only
    password: ""
    redirectUri: http://127.0.0.1:8742/callback
    clientAuth: basic           # basic | body
    placement: header           # header | query
    headerPrefix: Bearer
    queryParameter: access_token
```

Like the other auth fields these are plain text: write `{{variables}}` (secret variables) for `clientSecret` and
`password`, never the literal value.

`auth.type: jwt` adds `auth.jwt` and `auth.type: awsv4` adds `auth.awsv4`, each written only for its type (missing keys read
as the defaults shown, an unknown `algorithm` or `placement` reads as the default):

```yaml
auth:
  type: jwt
  jwt:
    algorithm: HS256            # HS256|HS384|HS512|RS256|RS384|RS512|ES256|ES384|ES512
    secret: "{{jwtSecret}}"     # HS*; UTF-8 text, or Base64 when secretIsBase64
    secretIsBase64: false
    privateKey: ""              # RS* and ES*: PEM text, or {{variable}}
    payload: "{}"               # JSON object text
    headers: ""                 # optional JSON object merged into the JWT header
    addIssuedAt: true           # adds iat when the payload has none
    expiresIn: 0                # seconds, > 0 adds exp when the payload has none
    placement: header           # header | query
    headerPrefix: Bearer
    queryParameter: token
```

```yaml
auth:
  type: awsv4
  awsv4:
    accessKeyId: "{{awsKey}}"
    secretAccessKey: "{{awsSecret}}"
    sessionToken: ""
    region: eu-west-1
    service: s3
```

`auth.type: plugin` (signed by a plugin authentication method, see [ADR 0033](adr/0033-plugins.md)) adds `auth.plugin` with
`id`, `method` and `fields` (a mapping of field name to string value, written in order; `{}` when empty). A missing `plugin`
section or an empty `id` or `method` reads as no authentication; unknown keys are ignored. An older Yaapic reads the type as
unknown.

```yaml
auth:
  type: plugin
  plugin:
    id: acme.hmac
    method: sign
    fields:
      key: "{{hmacKey}}"
```

`auth.type: digest` has no nested mapping: it reuses `auth.username` and `auth.password`. As with every auth field, keep
secrets in `{{variables}}`. OAuth 2.0 tokens are never written to the workspace (they live in memory only). User guide:
[authentication.md](authentication.md).

## Client certificates (milestone 4)

Client certificates (mTLS) are **not part of the workspace**: they live in the per-user file
`<user data dir>/Yaapic/certificates.json` because their paths are machine specific, and their passphrases are in the
vault. See [ADR 0014](adr/0014-transport-certificates-timings.md). The per-request `settings.httpVersion` key
(`default` is never written; a missing or unknown value reads as `default`) selects the HTTP version.

## Variable precedence

Highest first: script-local values (set by a script for the current send), iteration data (the current row of a Runner data
file; empty outside a Runner run, read-only; in a flow run, the flow variables, see [automation.md](automation.md#flows)), active environment, collection variables, globals, dynamic variables. The data
layer is never stored: it exists only while a run is going (see [automation.md](automation.md)). A monitor run uses the
environment stored in the monitor instead of the active one.

## History file

`.yaapic/history.jsonl`: one JSON object per line (`System.Text.Json` source generators), append-only, never
committed, not hand-edited:

```json
{"id":"6f1c...","at":"2026-11-02T09:00:00.0000000Z","request":"version: 1\n...","statusCode":200,"statusText":"OK","durationMs":42,"sizeBytes":1024,"failureKind":null,"failureMessage":null}
```

`id` is a GUID ("D"), `at` a UTC ISO 8601 round-trip timestamp, `request` the request as a YAML string written by
`RequestYamlSerializer`, `failureKind` an enum name or null. Response bodies are not stored. Retention: the last 500
entries; the file is rewritten when it exceeds 550 lines. It keeps the request as sent and may hold credentials, which
is why `.yaapic/` is git-ignored. Requests keep their `{{templates}}`, so the value of a secret variable is never
stored; an auth value or other field typed literally is stored in clear (see "Secret variables").

## Monitor run history

`.yaapic/monitor-runs.jsonl`: one JSON object per line (`System.Text.Json` source generators), never committed, not
hand-edited. Decision record: [ADR 0021](adr/0021-monitors.md).

```json
{"monitorId":"6f1c...","at":"2026-11-02T09:00:00.0000000Z","durationMs":420,"status":"failed","requests":3,"failedRequests":1,"testsPassed":5,"testsFailed":1,"message":null,"failures":[{"request":"Get user","outcome":"TestFailed","status":500,"detail":"expected 200"}]}
```

`monitorId` is a GUID ("D"), `at` a UTC ISO 8601 round-trip timestamp, `status` one of `passed`, `failed`, `error`.
Retention: the last 200 runs per monitor; when a monitor exceeds that, the file is rewritten without its oldest lines.
Corrupt lines are skipped when reading.

## Environment file

Keys: `version: 1`, `id`, `name`, `collection` (optional), `variables` (same list shape as `params`).

`collection` is the id of a collection (top-level folder). An environment with a `collection` is offered only on requests
of that collection; without it (the key is omitted) it is offered everywhere. A collection that no longer exists is ignored.
A request outside any collection is offered the environments without a `collection`.

## Mock server file

Decision record: [ADR 0020](adr/0020-mock-servers.md). Keys: `version: 1`, `id`, `name`, `port` (1024 to 65535, default 3000),
`cors` (default true), `routes`. Each route: `id`, `name`, `enabled` (default true), `method` (`GET`, `POST`, `PUT`, `PATCH`,
`DELETE`, `HEAD`, `OPTIONS` or `ANY`), `path` (starts with `/`), `status` (100 to 599), `headers` (`key`, `value`, `enabled`),
`body` (literal block), `delayMs` (0 to 60 000), `conditions` (optional, omitted when empty): a list of
`source` (`query`, `header`, `body` or `param`), `name` (parameter or header name, a JSON path such as `user.id` or `$.items[0].sku` for
`body`, empty for the whole body), `operator` (`equals`, `notEquals`, `contains`, `notContains`, `regex`, `exists`, `missing`), `value`
(omitted for `exists` and `missing`) and `enabled` (default true). All enabled conditions must match; rules in
[ADR 0028](adr/0028-mock-route-conditions.md). No secrets in mock files. Slugs fall back to `mock-server`.

```yaml
version: 1
id: 11111111-1111-1111-1111-111111111111
name: Users API
port: 4000
cors: false
routes:
- id: 22222222-2222-2222-2222-222222222222
  name: List
  enabled: true
  method: GET
  path: /users
  status: 200
  headers:
  - key: Content-Type
    value: application/json
    enabled: true
  body: |
    {"users": []}
  delayMs: 0
- id: 33333333-3333-3333-3333-333333333333
  name: Current user
  enabled: true
  method: GET
  path: /me
  status: 200
  headers:
  - key: Content-Type
    value: application/json
    enabled: true
  body: |
    {"id": 1}
  delayMs: 0
  conditions:
  - source: header
    name: Authorization
    operator: equals
    value: Bearer test-token
    enabled: true
```


## Monitor file

Decision record: [ADR 0021](adr/0021-monitors.md). Keys: `version: 1`, `id`, `name`, `folderId` (the collection folder to run),
`environmentId` (omitted when the monitor runs without environment), `intervalMinutes` (5, 10, 15, 30, 60, 180, 360, 720 or 1440;
any other value loads as the nearest allowed value above it, 1440 at most, and is reported as a listing warning), `enabled`
(default true). Slugs fall back to `monitor`. Monitor files are committed with the workspace, so enabled monitors run for everyone
who opens it.

```yaml
version: 1
id: 11111111-1111-1111-1111-111111111111
name: Nightly checks
folderId: 22222222-2222-2222-2222-222222222222
environmentId: 33333333-3333-3333-3333-333333333333
intervalMinutes: 15
enabled: false
```

## Flow file

Decision record: [ADR 0031](adr/0031-flows.md). Keys: `version: 1`, `id`, `name`, `variables` (`key`, `value`, `enabled`; no secret flag),
`inputs` (`name`, `default`), `outputs` (`name`), `nodes`, `edges`. Each node: `id`, `kind` (`start`, `end`, `request`, `script`, `condition`, `forEach`, `delay`, `setVariable`,
`assert`, `flow`), `name`, `x`, `y` (canvas units, written as integers when whole), then only the keys of its kind: `request` (a request id),
`script` (`language` `javascript` or `lua`, `source` as a literal block), `match` (`all` or `any`) and `checks` for `condition`, `checks`
for `assert`, `forEach` (`source`, `name`, `itemVariable`, `maxItems`), `delayMs`, `assignments` (`variable`, `source`, `name`). Each
check: `source`, `name`, `operator`, `value`, `enabled`, `label`. The flow-level `inputs` and `outputs` (the flow interface, ADR 0037) are written only when non-empty; an input without `default` is required, an empty `default` is a valid default. A `flow` node has `flow` (the called flow id; a value that is not a GUID reads as no flow), `inputs` (`variable` is the called flow's input name, then `source`, `name`) and `outputs` (`output`, `variable`), the lists only when non-empty. Files without sub-flows are unchanged. Each edge: `id`, `from` (node id), `port`, `to` (node id). A node with
an unknown `kind` is skipped with a listing warning and the edges that touch it are dropped; a missing or different `version` makes the
whole file a listing warning. No secrets in flow files. Slugs fall back to `flow`.

```yaml
version: 1
id: 11111111-1111-1111-1111-111111111111
name: Checkout
variables:
- key: user
  value: alice
  enabled: true
nodes:
- id: 22222222-2222-2222-2222-222222222222
  kind: start
  name: Start
  x: 40
  y: 120
- id: 33333333-3333-3333-3333-333333333333
  kind: request
  name: Login
  x: 300
  y: 120
  request: 44444444-4444-4444-4444-444444444444
- id: 55555555-5555-5555-5555-555555555555
  kind: condition
  name: Logged in?
  x: 560
  y: 120
  match: all
  checks:
  - source: status
    name: ""
    operator: lessThan
    value: "400"
    enabled: true
    label: ""
edges:
- id: 66666666-6666-6666-6666-666666666666
  from: 22222222-2222-2222-2222-222222222222
  port: out
  to: 33333333-3333-3333-3333-333333333333
- id: 77777777-7777-7777-7777-777777777777
  from: 33333333-3333-3333-3333-333333333333
  port: out
  to: 55555555-5555-5555-5555-555555555555
```

```yaml
version: 1
id: 88888888-8888-8888-8888-888888888888
name: Login
variables: []
inputs:
- name: user
  default: alice
- name: password
outputs:
- name: token
nodes: ...
```

```yaml
- id: 99999999-9999-9999-9999-999999999999
  kind: flow
  name: Log in
  x: 300
  y: 120
  flow: 88888888-8888-8888-8888-888888888888
  inputs:
  - variable: password
    source: variable
    name: adminPassword
  outputs:
  - output: token
    variable: authToken
```

## Session file

Keys: `version: 1`, `openRequests` (list of GUID strings), `activeRequest` (GUID or empty), `activeEnvironment`
(GUID or empty).

## Imports and exports

An import writes ordinary workspace files (a new top-level folder, requests, environments, globals) through the usual
stores: it adds **no key** to the format. Credentials found in the source (auth blocks, headers) are stored as plain text like
any typed value; only rows the importer marks as secret go to the vault, and only when it is unlocked. Secret values are never
exported. See [import-export.md](import-export.md).

## Rules

- UTF-8 without BOM, `\n` line endings.
- Keys are written in the order shown, and every key is always written (empty lists as `[]`).
- Unknown keys are ignored on read (VYaml's generated formatters skip them, no pre-filtering needed).
- List items are written at the same indentation as their key (`params:` then `- key: a`), which is equivalent YAML.
- Missing optional keys take defaults (`enabled: true`, `body.type: none`).
- A missing or different `version` is an error for request and environment files.
- Multi-line strings are written as literal block scalars (`|`).

## File names (slug)

1. Lowercase the name.
2. Replace every run of characters other than `a-z` and `0-9` with `-`.
3. Trim `-` from both ends.
4. Cut to 60 characters.
5. If the result is empty, use `request` or `environment`.

On collision with another id, append `-2`, `-3`, and so on.
