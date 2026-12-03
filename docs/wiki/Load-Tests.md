# Load tests

A load test has several virtual users send the requests of a folder again and again for a fixed time, and shows how the server
behaves: how many requests it handles each second, how fast it answers and how many requests fail.

**Warning:** a load test can slow down or take down a server. Only test servers that you own or are allowed to load. Yaapic asks you
to confirm the target hosts before it starts.

**Before you start:** open the Bookstore API sample workspace ([Workspace and files](Workspace-and-Files)), select the `local`
environment and start the sample servers. This page uses the `Health` folder, which holds two requests to `{{baseUrl}}`.

![The load test setup for the Health folder with 8 virtual users, a 40 second duration and a 30 second ramp-up, before Start](images/17-load-tests-setup.png)

## Open the load test

Use any of these:

- Select the **Load test** icon on the left rail.
- Right-click a folder in the collection tree and select **Load test...**. The folder is already chosen.
- Open the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>) and choose **Load test...**.

The load test opens in the main window, in place of the request tabs. Select **Collections** on the rail, or open a request, to bring
the tabs back.

## Set up a test

The left side holds the folder and the settings, the right side the results.

1. Check the folder at the top. To pick another one, open the list and choose it.
2. Untick the requests that the test must skip, and use the arrows to change their order. **Select all** and **Select none** change
   every box at once. The counter shows how many requests are selected.
3. Optional: select **Choose a CSV or JSON file...** to give the virtual users data rows. The files and the `{{column}}` variables
   work as in the [Collection runner](Collection-Runner). Rows are handed out one by one, in turn, to the iterations of all users.
4. Set **Virtual users**, **Duration (s)**, **Profile** and, if you need them, **Ramp-up (s)** and **Think time (ms)**.

| Field | What it does | Range |
|---|---|---|
| **Virtual users** | How many users send requests at the same time | 1 to 100 |
| **Duration (s)** | How long the test runs | 10 to 3 600 |
| **Profile** | **Fixed**: all users start at once. **Ramp up**: the number of users grows from 1 up to the target | **Fixed** |
| **Ramp-up (s)** | **Ramp up** only: how long the growth lasts | 1 up to the duration |
| **Think time (ms)** | The pause of one user between two requests | 0 to 10 000, default 0 |

Each user goes through the selected requests in order, then starts again, until the duration ends. A value outside its range stops
the test from starting and shows a message such as **The duration must be between 10 and 3600 seconds.**

The test uses the active environment. Requests send as they do from the request editor: authentication, client certificates and
scripts all run. Scripts make each request slower, so a test of requests with scripts reaches a lower number of requests per second
(roughly 1 000 to 1 600 on a typical computer, however many users you add). A script can skip a request with `skipRequest`, but
`setNextRequest` is ignored. Variables that scripts change are not saved, and a load test writes nothing to the history or the console.

## Start and stop a test

1. Select **Start**.
2. A dialog asks **Start a load test?** and names the hosts the test will send to, here `http://127.0.0.1:5200`. Select **Continue**
   to start, or **Cancel** to go back to the setup.

   ![The confirmation dialog: Start a load test against http://127.0.0.1:5200? Only test servers you are allowed to load.](images/17-load-tests-confirmation.png)

3. The test starts. The folder list is disabled while it runs, and the clock above the tiles counts the elapsed time, for example
   `0:10 / 0:40`.
4. Wait for the duration to end, or select **Stop** to end the test at once.

Yaapic asks for the confirmation the first time you start a test after Yaapic launches. When the duration ends, no new request
starts and the requests already on their way finish. **Stop** cancels them at once, and the results gathered so far stay on screen.

A running test keeps going while you look at other views. Closing Yaapic while a test runs asks **Close Yaapic?** and warns that
the results are lost. Select **Cancel** to keep the test running or **Continue** to close Yaapic.

## Read the live results

![A running test after about 10 seconds: the summary tiles and the four charts](images/17-load-tests-running.png)

The tiles above the charts update every second:

| Tile | What it shows |
|---|---|
| **Requests** | The number of requests sent so far |
| **Throughput** | Requests per second since the start |
| **Average** | The average response time |
| **95th percentile** | The response time that 95 % of the requests stay under |
| **Error rate** | The share of requests that failed |
| **Active users** | How many virtual users are sending right now |

The four charts show the same test over time, with the latest value at the top right of some of them:

- **Requests per second**
- **Average response time**
- **Errors per second**
- **Virtual users**

A request counts as an error when it could not be sent, a pre-request script stopped it, a test of the request failed, or the answer
has a status of 400 or more. Unlike in the Collection runner, an HTTP error status is an error here. The `Health` folder of the sample
workspace ends with a request for a book that does not exist and answers `404`, so half of its requests are errors and the error
rate reads 50 %. A request that a script skips is not counted.

The sample server runs on your own computer, so its response times are close to 0 ms and the average and percentile tiles read
**0 ms**. Against a remote server they show real values. The charts end with a drop to zero: it is the last, partial second.

## Per-request results

When the test ends or you stop it, a table below the charts lists each request.

| Column | What it shows |
|---|---|
| **Request** and **Method** | The request name and its HTTP method |
| **Count** | How many times it ran |
| **Errors** | How many of those runs were errors |
| **Average**, **p90**, **p95**, **p99**, **Max** | Response times. A percentile such as p90 is the time that 90 % of the runs stay under |

Yaapic keeps up to 2 000 000 response times for the percentiles. Past that, the counts, the average and the maximum keep updating but
the percentiles use the first 2 000 000, and Yaapic shows **Percentiles computed on the first 2000000 samples.**

## Save the report

Select **Export JSON** under the table, choose a folder and a name (Yaapic suggests `<folder>-load-<date>-<time>.json`) and select
**Save**. The button is available once the test has ended or has been stopped.

The report is a JSON file with `"schema": "yaapic-loadtest/1"`. It holds:

- the plan: virtual users, duration, profile, ramp-up, think time and the requests, with their URLs as written (`{{baseUrl}}/api/books/1`,
  not the resolved address);
- the overall metrics and the metrics of each request: `count`, `errors`, `errorRate`, `minMs`, `averageMs`, `maxMs`, `p50Ms`, `p90Ms`,
  `p95Ms`, `p99Ms` and `throughput`;
- one entry per second with the requests, the errors, the average time and the active users;
- the first 20 different error messages.

## Limits

- At most 100 virtual users and 3 600 seconds. There is no ramp-down and no load from several computers.
- A test cannot fail on a threshold, and the settings are not saved between launches of Yaapic.

## See also

- [Collection runner](Collection-Runner)
- [Command-line runner](Command-Line-Runner)
- [Scripting](Scripting)
- [Mock servers](Mock-Servers)
