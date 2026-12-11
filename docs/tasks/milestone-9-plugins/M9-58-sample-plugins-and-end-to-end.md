# M9-58: Sample plugins and end-to-end tests

Status: done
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

- [x] `samples/plugins/` committed with both samples and their READMEs; the tests above green on Windows; the CI run (Linux and macOS)
  green or the gap recorded in Notes.
- [x] 0 warnings, all tests green.

## Suggested commit message

`test(plugins): add sample plugins and end-to-end tests`

## Notes

- Tests: `PluginsEndToEndTests` (Yaapic.Infrastructure.Tests, 7 tests: items 1 to 6 plus the sha512 choice) and `PluginSamplesTests`
  (Yaapic.Cli.Tests: `plugin validate` and `pack` of both samples, and a `yaapic-cli run --trust-workspace-plugins` signed by the hmac
  sample). The samples are copied to the test output (`samples-plugins/`), the network fixture lives in
  `tests/Yaapic.Infrastructure.Tests/EndToEnd/plugins/`.
- A plugin folder must be named after its id (ADR 0033), so the tests copy `samples/plugins/<name>` to a folder named by the id; the
  sample READMEs say the same. The samples declare `engines.yaapic: ">=0.6.0"` as specified, but a development build is `0.0.0-dev`,
  so the copies used for loading in the tests accept any version (`>=0.0.0-0`); the unmodified samples are validated and packed.
- The CI run on Linux and macOS was not available while writing this card (Windows host); the tests use only portable APIs and
  loopback.
- The manual smokes deferred from M9-54 and M9-55 (WinUI Plugins view and authentication form with the samples) were not run: they need
  an interactive WinUI session.
