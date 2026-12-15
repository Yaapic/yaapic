# Command-line runner

`yaapic-cli` runs a folder of a workspace without a window, so a CI pipeline can send your requests and fail when a test fails. It runs
the same requests as the [Collection runner](Collection-Runner) and writes the same JSON and JUnit reports.

**Before you start:** a workspace folder (the Bookstore API sample works) and the servers that the requests call. The examples on this
page run the **Health** folder of the sample workspace, copied to `./sample-workspace`, against the sample API on `127.0.0.1:5200`.

## Get yaapic-cli

Download the zip for your system from the [Releases page](https://github.com/Yaapic/yaapic/releases) of the version you use:

| System | File on the 0.6.0 release |
|---|---|
| Windows | `yaapic-cli-0.6.0-win-x64.zip` |
| Linux | `yaapic-cli-0.6.0-linux-x64.zip` |
| macOS (Apple silicon) | `yaapic-cli-0.6.0-osx-arm64.zip` |

1. Unzip the file anywhere. Keep the native libraries (`quickjs-ng` and `lua54`) in the same folder as `yaapic-cli`.
2. On macOS, run `xattr -d com.apple.quarantine yaapic-cli` once.
3. Run `yaapic-cli --version` to check it.

The release also lists a `SHA256SUMS-<system>.txt` file with the checksums. `yaapic-cli` does not update itself: download the new zip.

## Run a folder

```text
yaapic-cli run <workspace> --folder <path> [options]
yaapic-cli --help | --version
```

`<workspace>` is the workspace folder. `--folder` takes the folder names separated by `/`. The first name is the collection, and the case
must match exactly: `Bookstore API/Health`. Put the path in quotes when it contains a space.

```powershell
yaapic-cli run ./sample-workspace --folder "Bookstore API/Health" --environment local
```

```text
warning: secret variable 'apiKey' has no value; set YAAPIC_VAR_apiKey (yaapic-cli does not read the vault)
Running 'Bookstore API/Health': 2 requests x 1 iterations
  PASS  GET Health/Catalogue responds -> 200 (96 ms)
  FAIL  GET Health/Missing book is found (fails) -> 404 (2 ms)
        x Status is 200: AssertionError: expected response to have status code 200 but got 404
completed: 2 sent, 0 skipped, 0 errors, 1 failed; tests 1 passed, 1 failed
```

The exit code is `1` because one test failed. Progress and the summary go to the standard output, warnings and errors to the standard error.
With several iterations, a line `Iteration 2/4` comes before each one.

### Options

This is the text of `yaapic-cli --help`:

```text
yaapic-cli 0.8.0: run Yaapic folders and flows from the command line.

Usage:
  yaapic-cli run <workspace> --folder <path> [options]
  yaapic-cli flow <workspace> --flow <name|id> [options]
  yaapic-cli plugin validate <folder|file.yaapic-plugin>
  yaapic-cli plugin pack <folder> [--output <file>]
  yaapic-cli --help | --version

Options (flow accepts --flow, --environment, --reporter and --output only):
  --flow <name|id>       Flow to run, by name or id (flow command, required)
  --folder <path>        Folder to run, e.g. "Collection/Sub" (required)
  --environment <name>   Environment to use (default: none)
  --iterations <n>       1 to 10000 (default: the data row count, else 1)
  --data <file>          CSV or JSON iteration data file
  --delay <ms>           Delay between two requests, 0 to 60000 (default: 0)
  --stop-on-failure      Stop at the first failed or errored request
  --reporter <kind>      junit or json
  --output <file>        Report file (needs --reporter; default: a generated name in the current directory)
  --no-plugins           Do not load plugins: a request signed by a plugin fails (run command)
  --trust-workspace-plugins
                         Use the plugins of the workspace without approval; nothing is saved (run command)

Plugins: run uses the plugins enabled for the user and the workspace plugins approved on this machine.
plugin validate prints OK <id> <version> or one problem per line (exit 0 valid, 1 not valid, 2 usage error);
plugin pack validates, then writes <id>-<version>.yaapic-plugin (or --output) and prints its path and content hash.

Secrets are not read from the vault: set YAAPIC_VAR_<name> to give variable <name> a value.

Exit codes: 0 passed, 1 failures, 2 usage error, 3 input or I/O error, 4 unexpected error, 130 canceled.
```

Write `--option value` or `--option=value`, in any order after the workspace.

| Option | What it does |
|---|---|
| `--folder` | The folder to run, as `Collection/Sub`. Required |
| `--environment` | The environment, by name. Without it no environment is used and `{{baseUrl}}` stays unresolved |
| `--iterations` | How many times to run the folder. Defaults to the number of rows of `--data`, otherwise 1 |
| `--data` | A CSV or JSON data file, with the same rules as in the Runner ([Data files](Collection-Runner#data-files)) |
| `--delay` | Pause in milliseconds between two requests, never after the last one |
| `--stop-on-failure` | Ends the run at the first failed or errored request |
| `--reporter` | Writes a report: `junit` or `json` |
| `--no-plugins` | Loads no plugin. A request that a plugin signs fails. See [Plugins](#plugins) |
| `--trust-workspace-plugins` | Uses the plugins of the workspace without asking for approval. See [Plugins](#plugins) |
| `--output` | The report file. Needs `--reporter`. Without it the file gets a generated name in the current directory, such as `health-run-20261203-135737.json` |

### What differs from the window

- The run is read-only: no variable is saved, nothing goes to the history and nothing is written to the workspace.
- The active environment of the window is ignored. Pass `--environment`.
- The vault is never opened. Give secrets through environment variables (next section).

## Run a flow

```text
yaapic-cli flow <workspace> --flow <name-or-id> [--environment <name>] [--reporter junit|json] [--output <file>]
```

`--flow` takes the name of a flow (exact case) or its id. `--environment`, `--reporter` and `--output` work as above; `--data`, `--iterations`, `--delay` and `--stop-on-failure` do not apply. A flow with errors stops with exit code 3. The exit code is 1 when a step failed or errored. See [Flows](Flows).

## Plugins

A workspace can hold [plugins](Plugins), for example one that signs requests. The `run` command uses the plugins that you enabled for
yourself and the workspace plugins that you approved **on this machine**. On a CI machine nobody approved anything, so a request
signed by a workspace plugin fails. A warning on the standard error says so:

```text
warning: plugin 'dev.yaapic.samples.hmac' is not enabled (NeedsReview: Not approved yet.); requests that use it will fail
```

To run the workspace plugins in CI, pass `--trust-workspace-plugins`. It is your consent for that run only: nothing is saved, and the
plugins run with the hosts they declare. Use it only on a workspace whose plugins you have read. `--no-plugins` loads no plugin at all.
The two options cannot be used together, and `flow` does not accept them.

`yaapic-cli plugin validate` and `plugin pack` check and package a plugin folder. See [Write a plugin](Plugins#write-a-plugin).

## Environments and secrets

An environment is chosen by name, as written in the **Environments** dialog. An unknown name stops the run with
`error: no environment named 'nope'` and exit code 3.

A secret variable has no value outside the vault. Set the environment variable `YAAPIC_VAR_<name>` to give the variable `<name>` a
value. This value wins over the environment, collection and globals values, and loses to values of a data file and to variables a script
sets itself. In console lines and test messages every such value is masked as `••••`.

When an enabled secret variable is empty and has no `YAAPIC_VAR_` value, the first line of the output is a warning on the standard error
(as in the example above). It is not an error. The warning goes away once you set the variable:

```bash
# bash
YAAPIC_VAR_apiKey=demo-key yaapic-cli run ./sample-workspace --folder "Bookstore API/Health" --environment local
```

```powershell
# PowerShell
$env:YAAPIC_VAR_apiKey = "demo-key"
yaapic-cli run ./sample-workspace --folder "Bookstore API/Health" --environment local
```

There is no `--var name=value` option on purpose: command-line values show in process lists and CI logs.

## Data files and reports

Run the folder once per row of a data file, and write a JUnit report:

```powershell
yaapic-cli run ./sample-workspace --folder "Bookstore API/Health" --environment local --data ./sample-workspace/data/books.csv --reporter junit --output results.xml
```

`--data` sets the number of iterations to the number of rows (4 for `books.csv`). The last line of the output names the report:

```text
Report (junit): ./results.xml
```

The report has the same content as the one the Runner exports:

- **JUnit XML**: one `<testsuite>` per request and iteration, named `Iteration 1 / Health/Catalogue responds`, one `<testcase>` per test
  and a `<failure>` for a failed test. A request in error is a test case named `request` with an `<error>`.

  ```xml
  <testsuites name="Health" tests="2" failures="1" errors="0" skipped="0" time="0.171">
    <testsuite name="Iteration 1 / Health/Missing book is found (fails)" tests="1" failures="1" errors="0" skipped="0" ...>
      <testcase name="Status is 200" classname="Health/Missing book is found (fails)" time="0.000">
        <failure message="AssertionError: expected response to have status code 200 but got 404" />
      </testcase>
    </testsuite>
  </testsuites>
  ```

- **JSON** (`"schema": "yaapic-run/1"`): the options, a summary, and every iteration with its requests, tests and console lines.

Reports list the URL as written in the request (`{{baseUrl}}/api/books/1`), and console lines and test messages are redacted. The console
lines of a request include the URL that was sent, so do not put a secret in a URL.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Every request passed or was skipped |
| 1 | A request failed or errored, or the run itself failed (for example an unknown `setNextRequest` name) |
| 2 | Usage error: a missing or unknown option, or a value out of range |
| 3 | Input or file error: the workspace, folder, environment, data file or report cannot be read or written |
| 4 | Unexpected error |
| 130 | Canceled with <kbd>Ctrl</kbd>+<kbd>C</kbd> or SIGTERM |

When several apply, 130 wins, then 3 (the report could not be written), then 1, then 0. Examples of the messages:

```text
error: missing --folder                                   (exit 2)
error: --output needs --reporter                          (exit 2)
error: no folder 'Nope' in the workspace                  (exit 3)
error: data file 'nofile.csv': File not found: nofile.csv (exit 3)
```

## Use it in CI

This GitHub Actions job runs a folder, keeps the JUnit report, and passes a secret from the repository secrets. Download the
`yaapic-cli` zip for the runner's system first (the example assumes it is already unzipped next to the workspace).

```yaml
- name: API tests
  run: ./yaapic-cli run ./workspace --folder "Shop/Checkout" --environment staging --reporter junit --output results.xml
  env:
    YAAPIC_VAR_token: ${{ secrets.API_TOKEN }}
- name: Publish the report
  if: always()
  uses: actions/upload-artifact@v4
  with:
    name: yaapic-junit
    path: results.xml
```

The first step fails when a test fails. `if: always()` uploads the report anyway. Other CI systems read the JUnit file too, for example
Jenkins with the JUnit plugin and GitLab with `artifacts:reports:junit`.

## Limits of authentication

Everything that needs no interaction works. The OAuth 2.0 authorization code flow fails the request, because it needs a browser: use
client credentials or password, or pass a token in `YAAPIC_VAR_<name>`. A client certificate whose passphrase is in the vault cannot be
loaded, because the vault is never opened.

## Platform notes

`yaapic-cli` exists for Windows, Linux and macOS. The examples above were run on Windows.

## See also

- [Collection runner](Collection-Runner)
- [Secrets and the vault](Secrets-and-the-Vault)
- [Environments and variables](Environments-and-Variables)
- [Scripting](Scripting)
- [Authentication](Authentication)
- [Plugins](Plugins)
