# M9-58: Sample plugins and end-to-end tests

Status: todo
Platform: any
Depends on: M9-52, M9-53

## Goal

Two small sample plugins that show every extension point in both languages and serve as fixtures, and end-to-end tests that run them
through the real engines, stores and composition (ADR 0033, ADR 0034).

## Design decisions

- Read first: ADRs 0033 and 0034, M9-44, M9-45, M9-47, M9-48, M9-53, the M7 end-to-end tests (M7-67: loopback servers, temporary
  workspaces, where they live).
- `samples/plugins/httpie/` (JavaScript, id `dev.yaapic.samples.httpie`, version 1.0.0, `engines.yaapic: ">=0.6.0"`): a code
  generator `httpie` (HTTPie command: method, URL, headers as `Name:value`, raw body via `--raw`, form fields as `name=value`, `shell`
  language), two snippets (`statusok` post-response, `logurl` pre-request, both languages); no permissions. A `README.md` explains
  each part and how to pack it.
- `samples/plugins/hmac-auth/` (Lua, id `dev.yaapic.samples.hmac`, version 1.0.0): an auth method `hmac` with fields `keyId` (text),
  `secret` (secret), `algorithm` (choice `sha256`/`sha512`, default `sha256`) that adds `X-Date` (`yaapic.time.now()` in ms) and
  `Authorization: HMAC <keyId>:<base64 hmac of "METHOD\nURL\nX-Date">`; an importer and exporter `csvreq` for a tiny CSV format
  (`name,method,url` per line, header line required; sniff `certain` when the header matches); no permissions (it signs locally).
- Neither sample uses the network; a third, test-only fixture plugin (under `tests/`, not `samples/`) declares
  `network: [127.0.0.1]` and, in its auth method, fetches a token from the URL in its `tokenUrl` field and sets it as a bearer
  header, to cover `http.send`.
- End-to-end tests (`PluginsEndToEndTests`), each over a temporary workspace and user data directory with the real composition:
  1. pack each sample with the CLI pack code, install it for the user through `PluginManager`, generate code for a request (exact
     HTTPie text), check the snippets in `ScriptSnippetCatalogue.For`;
  2. send a request with `hmac` auth to a loopback server that recomputes the HMAC: accepted; the same through a Runner run and through
     `yaapic-cli run`;
  3. import a CSV with `csvreq`, export the collection back, compare;
  4. the network fixture: with `tokenUrl` on 127.0.0.1 the token is fetched and used; with `tokenUrl` = `https://example.invalid/token`
     the send fails with "is not allowed to reach example.invalid" and a console warning, and no connection is attempted;
  5. a workspace copy of the sample is `NeedsReview` and does not sign until approved; changing one byte puts it back to
     `NeedsReview`;
  6. a plugin with `while(true){}` in its generator: the code pane text is the timeout comment within 3 s, the app stays usable.
- Every sample passes `yaapic-cli plugin validate` (a test runs it).

## Out of scope

Publishing samples anywhere else.

## Acceptance criteria

- [ ] `samples/plugins/` committed with both samples and their READMEs; the tests above green on Windows; the CI run (Linux and macOS)
  green or the gap recorded in Notes.
- [ ] 0 warnings, all tests green.

## Suggested commit message

`test(plugins): add sample plugins and end-to-end tests`
