# Collection runner

The Runner sends every request of one folder, in order, as many times as you ask, and shows which requests and tests passed. Use it to
check a whole API after a change, or to run the same requests once per row of a data file.

**Before you start:** open the Bookstore API sample workspace ([Workspace and files](Workspace-and-Files)) and select the `local`
environment. This page runs the **Health** folder, which holds one passing and one failing request.

![The Runner set up for the Bookstore API/Health folder, with two requests ticked, four iterations and the books.csv data file loaded](images/15-runner-setup.png)

## Open the Runner

Any of these opens the Runner in place of the request tabs:

- Select the Runner icon on the left rail (tooltip **Runner**) or **Runner** in the status bar. Pick the folder in the Runner itself.
- Right-click a folder in the collection tree and select **Run folder...**. The folder is already chosen.
- Open the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>) and choose **Run collection...**.

![The folder context menu with Run folder..., Load test..., Create a mock server... and Monitor folder...](images/15-runner-folder-menu.png)

Select **Collections** on the rail to go back to the request tabs. They are as you left them.

## Run a folder

1. Right-click **Health** (under **Bookstore API**) and select **Run folder...**.
2. Check the list of requests. All of them are ticked. The line **2 of 2 selected** counts them.
3. Select **Run**. The results appear on the right and the status bar shows the progress (for example `1/2`).
4. When the run ends, the header reads **Run completed**.

The Runner sends each request like the request editor does: authentication, client certificates, scripts and secret variables work the
same way. Runner sends are not added to the history. Only one run can go on at a time, and you cannot change the folder during a run.

### Choose the folder and the requests

The **Folder** list shows every folder of your collections by path (`Bookstore API/Health`). Requests run depth first, in tree order:
sub-folders first, then the requests, each sorted by name. Requests that are not in a folder cannot be run, and protocol requests
(WebSocket, MQTT, gRPC and so on) are left out: the Runner tells you how many.

- **Select all** and **Select none** tick or untick every request. Run stays unavailable until one request is ticked (**Select at least
  one request.**).
- Use the arrow buttons next to a request to move it up or down.

The selection and the order are kept while Yaapic is open. Runner settings are not saved with the workspace.

### Options

| Option | What it does | Range | Default |
|---|---|---|---|
| **Iterations** | How many times the selected requests run | 1 to 10 000 | 1 (the number of rows once you choose a data file) |
| **Delay (ms)** | Pause between two requests, never after the last one | 0 to 60 000 | 0 |
| **Stop on failure** | Ends the run at the first failed or errored request | on or off | off |
| **Keep variable values** | Saves the variables your scripts change after each request, as the editor does | on or off | on |

With **Keep variable values** off, later requests still see the changes made by earlier ones during the run, but nothing is written to
the environment, the collection or the globals.

The Runner uses the active environment (the **local** selector at the top of the window). If you switch it during a run, the requests
that follow use the new one.

## Data files

A data file runs the folder once per row, for example to create several books from a list.

1. Select **Choose a CSV or JSON file...** under **Data file**.
2. Pick `data/books.csv` in the sample workspace.
3. The Runner shows **books.csv: 4 rows, 4 columns**, the column names and the first rows, and sets **Iterations** to 4.
4. Select **Run**. Iteration 1 uses the first row, iteration 2 the second row, and so on.

Select **Remove** to run without the file. If you set more iterations than there are rows, the last row is used again for the extra
iterations.

The file format comes from the extension, or from the first character when the extension is unknown (`[` means JSON).

**CSV:** a header row, commas, UTF-8, and `"` quotes with `""` as the escape.

```csv
title,authorId,year,price
The Example Engine,1,2011,19.90
Notes on Sample Data,1,2015,24.50
```

**JSON:** an array of objects. Strings are used as they are, numbers and booleans as their JSON text, `null` as an empty string, and
nested objects or arrays as compact JSON.

```json
[
  { "title": "The Example Engine", "authorId": 1, "year": 2011, "price": 19.9 },
  { "title": "Notes on Sample Data", "authorId": 1, "year": 2015, "price": 24.5 }
]
```

Limits: 10 MiB, 100 000 rows and 1 000 columns.

### Use the columns in requests

Each column is a variable of the current iteration. Write `{{title}}` in a URL, a header or a body and it takes the value of the row.
For example, add a request to **Health**, send it with `POST` to `{{baseUrl}}/api/books`, and use this raw JSON body:

```json
{ "title": "{{title}}", "authorId": {{authorId}}, "year": {{year}}, "price": {{price}} }
```

With `books.csv` the sample API answers `201 Created` once per row. A data value wins over the same variable in the environment, collection or globals, and you cannot change it
from a script. Outside a Runner run the data variables are empty, so
`{{title}}` stays unresolved and the sample API answers `400`.

In scripts, read the row through `yaapic.iterationData`:

```js
const title = yaapic.iterationData.get('title');       // a string, or undefined
yaapic.iterationData.has('year');                       // true
yaapic.iterationData.toObject();                        // the whole row
yaapic.info.iteration;                                  // 0-based position of the iteration
yaapic.info.iterationCount;                             // how many iterations
```

```lua
local title = yaapic.iteration_data.get('title')  -- nil when the column does not exist
```

See [Script API reference](Script-API-Reference) for the other objects.

### Data file errors

If the file cannot be used, the Runner shows the reason and does not load it. Fix the file and choose it again.

| Message | What to do |
|---|---|
| **A JSON data file must contain an array of objects.** | Wrap the rows in `[ ... ]` |
| **Item N of the data file is not an object.** | Make every item `{ ... }` |
| **Invalid JSON: ...** | Fix the JSON |
| **Line N has more fields than the header.** | Remove the extra field, or quote a value that holds a comma |
| **Line N has a quote that is never closed.** | Close the quote |
| **The data file is too large (10 MiB, 100000 rows and 1000 columns at most).** | Split the file |

## Flow control

Scripts can change which request runs next. These calls only work in a Runner run (and in the [Command-line runner](Command-Line-Runner)).

| Call | Effect |
|---|---|
| `yaapic.execution.setNextRequest('Name')` | After the current request, jump to the first request of the run with that name (or id). The last call of a request wins. `postman.setNextRequest` does the same |
| `yaapic.execution.setNextRequest(null)` | Stops the whole run after the current request. The run ends as **Run stopped by a script** |
| `yaapic.execution.skipRequest()` | In a pre-request script only: nothing is sent and the post-response script does not run. The request shows as **Skipped** |

The name must match exactly and must belong to a request that is ticked in this run. If it does not, the run ends as **Run failed:
setNextRequest: no request named 'Nope' in this run**. If a chain of jumps sends more than 1 000 requests in one iteration, the run
stops with **The run was stopped: more than 1000 requests in one iteration (setNextRequest loop?)**. Make the loop end, for example by
counting in a variable and calling `setNextRequest(null)`.

Outside the Runner, `setNextRequest` does nothing and adds a warning to the console.

## Read the results

![Runner results for the Health folder: one passed and one failed request, with the failed test and the console of the selected row below](images/15-runner-results.png)

The summary tiles show the number of requests **Sent**, **Errors**, **Failed** and **Skipped**, the **Tests** passed out of the total, the
**Average** response time and the **Duration**. Below them, a row per request shows its outcome, method, name, folder, status, tests
passed, time and size. With several iterations, the first column shows the iteration number (`#1`, `#2`, and so on) and the rows follow in run order.

| Outcome | Meaning |
|---|---|
| **Passed** | The request was sent and every test passed |
| **Failed** | The request was sent and at least one test failed |
| **Error** | The request could not be sent, or a pre-request script aborted it |
| **Skipped** | A pre-request script called `skipRequest()` |

A `4xx` or `5xx` status is not a failure by itself: your tests decide. The `Missing book is found (fails)` request fails because its test
expects `200` and the sample API answers `404`.

Select a row to see its details: the failed tests with their messages, then the **Console**. The same console lines go to the console
panel. Use **All**, **Passed**, **Failed** and **Skipped** to filter the rows.

The header shows how the run ended:

| Header | Meaning |
|---|---|
| **Run completed** | Every selected request ran |
| **Run stopped by a script** | A script called `setNextRequest(null)` |
| **Run stopped on the first failure** | **Stop on failure** was on |
| **Run canceled** | You selected **Stop** |
| **Run failed: ...** | An unknown `setNextRequest` name or the 1 000 request guard |

## Export a report

Select **Export JSON** or **Export JUnit XML**, choose a file and select **Save**. The app confirms with **Saved** and the file name.

- **JSON** (`"schema": "yaapic-run/1"`): the plan, every iteration and request, and the summary.
- **JUnit XML**: one test suite per request and iteration, named `Iteration 1 / Health/Catalogue responds`, with one test case per test.
  A request in **Error** is a test case named `request` with an error. Most CI systems read this format directly.

Reports list the URL as written in the request (`{{baseUrl}}/api/books/1`), not the resolved one, and console lines and test messages
are redacted, so the values of secret variables do not reach a report. The console output of a request can still show the URL that was
sent, so do not put a secret in a URL. To get the same files from a pipeline, use the [Command-line runner](Command-Line-Runner).

## Keep going while you work

A run continues when you open another view (the history, the mock servers or the request tabs). The status bar shows the progress, and
**Runner** brings you back to the results. Closing Yaapic during a run asks **Close Yaapic?** first, because **Closing Yaapic stops it
and its results are lost.** Select **Stop** to cancel a run yourself.

## Platform notes

The screenshots on this page are from Windows. The macOS and Linux app has the same Runner, but it was not run there for this page.

## See also

- [Command-line runner](Command-Line-Runner)
- [Scripting](Scripting)
- [Environments and variables](Environments-and-Variables)
- [Collections, folders and history](Collections-Folders-and-History)
- [Load tests](Load-Tests)
