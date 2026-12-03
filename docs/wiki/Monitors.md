# Monitors

A monitor runs a folder of requests on a schedule and tells you when it starts failing. Use it to keep an eye on an API while you work, for
example a health check that you want to run every few minutes.

**Before you start:** open the Bookstore API sample workspace ([Workspace and files](Workspace-and-Files)). It holds a monitor named
**Health** that runs the `Health` folder, which has two requests: **Catalogue responds** (it passes) and **Missing book is found (fails)**
(its test fails on purpose).

A monitor runs only while Yaapic is open on this computer. When you close Yaapic, nothing runs. There is no background service and no
notification outside Yaapic.

![The Monitors view with the Health monitor enabled, its settings and a failed and a passed run in the history](images/19-monitors-editor.png)

## Open the view

Select **Monitors** in the rail on the left, or choose **Monitors** in the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>). The list on
the left holds the monitors of the workspace, and the editor on the right shows the selected monitor and its history. A note at the top
reminds you that monitors run only while Yaapic is open.

Each monitor in the list shows its name, its folder, its interval and the time of its last run (**Never** before the first run), a
coloured dot for the result of that run, and a toggle that turns the monitor on or off.

## Create a monitor

1. Open the collection tree with the rail, right-click a folder (here `Health`) and select **Monitor folder...**.
2. Yaapic opens the **Monitors** view with a new monitor named **Monitor** for that folder. It is already saved, enabled and set to run
   every hour.
3. Change the settings, see [Settings](#settings), and select **Save**.

You can also select **New monitor** in the **Monitors** view. That monitor starts on the first folder of the collection tree with
**No environment**; pick the folder you want.

The monitor is stored in your workspace as `monitors/<name>.monitor.yaml`, so it travels with the workspace in Git, and teammates who open
the workspace run it too. Do not put secrets in it. The results of the runs are not shared, see [Run history](#run-history).

## Settings

Select a monitor in the list to edit it. **Save** and **Revert** become available after an edit. **Save** writes the monitor, and
**Revert** drops the edits.

| Field | What it does |
|---|---|
| **Name** | The name shown in the list |
| **Folder** | The folder to run, for example **Bookstore API/Health** |
| **Environment** | The environment of the run, or **No environment**. It is fixed: switching the active environment in the title bar does not change a monitor |
| **Run every** | The time between two runs: 5, 10, 15 or 30 min, or 1, 3, 6, 12 or 24 h. The shortest interval is 5 minutes |
| Toggle in the list | Turns the monitor on or off. A monitor that is off never starts by itself |

**Delete** removes the selected monitor and its history, after you confirm **Delete 'Health'?**.

A run is a [Collection runner](Collection-Runner) run of the folder with one iteration and no data file, and it never saves the changes
that scripts make to variables. Secret values come from the [vault](Secrets-and-the-Vault) when it is unlocked, and stay empty when it is
locked, which usually makes the requests fail.

> **Note:** In 0.5.0 a monitor run does not fill in the `{{variables}}` of its environment, whereas the Runner does. A request whose URL
> starts with `{{baseUrl}}`, like the requests of the `Health` folder, fails with `Invalid URL: http://{{baseUrl}}/api/books/1`. Requests
> with a full URL run normally.

## Run a monitor

A monitor starts when its time comes. Yaapic checks the monitors every 30 seconds and starts those that are on and whose interval has
passed, or that never ran. One monitor runs at a time, so the others wait for their turn. A monitor that became late while Yaapic was
closed runs once when you open Yaapic again; missed runs are not made up.

To run a monitor now, select it and select **Run now**. This also works for a monitor that is off. **Running...** shows while the run
lasts, and the run appears at the top of the history when it ends. **Next run** shows the time of the next scheduled run.

## Run history

The **History** list shows the runs of the selected monitor, newest first.

![The history of the Health monitor: a failed run with its first failure and a passed run](images/19-monitors-history.png)

| Column | Meaning |
|---|---|
| Time | When the run ran, in your local time |
| Status | **Passed** when every request passed or was skipped, **Failed** when a request failed or had an error, **Error** when the run could not start (the folder or the environment no longer exists) |
| Duration | How long the run took |
| Requests | How many requests failed, for example **2/2 failed**, or **0/2 failed** when all went well |
| Message | For a failed run, the first failure: the name of the request and the reason |

To get the two runs of the screenshot, point the monitor at a folder where every request passes or is skipped (the `Protocols` folder
of the sample: its requests that are not HTTP are skipped), select **Save** and **Run now**, then point it back at `Health`, select
**Save** and **Run now** again.

The history of each monitor is yours alone: it is stored in `.yaapic/monitor-runs.jsonl` in the workspace, which is not shared through Git,
and it keeps only summaries, never the bodies or headers of the responses. Yaapic keeps the last 200 runs of each monitor.

## When a run fails

A failed run changes the monitor in three places:

- The dot in the list and the status of the run in the history turn red.
- The console gets a warning, **Monitor 'Health' failed:** followed by the first failure. The **Console** item of the status bar shows how
  many messages are waiting.
- The status bar shows **Monitors: 1 failing** (the number counts the monitors that are on and whose last run did not pass). It is hidden
  when no monitor fails. Select it to open the **Monitors** view.

The monitor keeps running at its interval. The next run that passes clears the warning in the status bar.

## Open in a separate window

The Monitors view can live in a window of its own, so that you watch your monitors while you edit requests in the main window.

![The Monitors window, detached from the main window, with the Health monitor and its history](images/19-monitors-detached.png)

1. Open the **Monitors** view in the main window.
2. Select **Open in a separate window**, the icon button at the top right of the view.
3. A window titled **Monitors - Yaapic** opens with the same list, editor and history. The main window goes back to your requests.

While the window is detached:

- The monitors keep running as before.
- The **Monitors** entry in the rail, the **Monitors** command of the palette, **Monitor folder...** in the folder menu and **Monitors: 1
  failing** in the status bar bring the detached window forward. They do not show the view in the main window. The rail entry reads
  **Monitors (separate window)** for screen readers.
- You can keep working in the main window, change monitors in the detached window and run them there.

To put the view back:

- Select **Back to the main window**, the icon button at the top right of the detached window. The window closes and the main window shows
  the **Monitors** view.
- Or close the detached window with its **Close** button or <kbd>Alt</kbd>+<kbd>F4</kbd>. The main window stays on what it was showing; the
  **Monitors** entry of the rail opens the view there again.

The detached window closes when you close Yaapic. If a monitor has unsaved edits, Yaapic brings the detached window forward and asks
**Save changes to 'Health'?** with **Save**, **Don't save** and **Cancel**. **Cancel** keeps both windows open.

## Platform notes

The detached window is available on Windows only in 0.5.0. On macOS and Linux the **Monitors** view stays in the main window. Creating,
running and scheduling monitors work on every operating system.

## See also

- [Collection runner](Collection-Runner)
- [Collections, folders and history](Collections-Folders-and-History)
- [Environments and variables](Environments-and-Variables)
- [Mock servers](Mock-Servers)
- [Load tests](Load-Tests)
