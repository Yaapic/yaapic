# Collections, folders and history

The collection tree is where you keep and organise your requests. The history lists every request you sent, so you can open one again
without searching for it.

![The Collections sidebar with the Bookstore API collection expanded: Auth demos, Books, Health, Orders and Protocols](images/08-collections-tree.png)

## The collection tree

Select **Collections** in the rail to show the tree. The sidebar is titled **Requests**.

- A **collection** is a top-level folder, such as **Bookstore API**. It can hold folders and requests.
- A **folder** groups requests and other folders. A folder in a collection can hold more folders.
- A **request** sits in a folder, in a collection, or at the top level of the tree.

Select a folder to expand or collapse it. Select a request to open it in a tab. The tree is sorted alphabetically: folders first, then
requests, each by name. You cannot change the order by hand, and Yaapic 0.6.0 has no drag and drop. Use **Move to** instead, as
described below.

Every change you make in the tree is saved to the workspace files at once. See [Workspace and files](Workspace-and-Files).

## Create a collection

1. Select the **+** button at the top of the sidebar.
2. Select **New collection**.
3. Type a name and select **OK**. The dialog starts with `New Collection`.

The collection appears in the tree, in alphabetical order.

## Create a folder

1. Right-click a collection or a folder.
2. Select **New folder**.
3. Type a name and select **OK**.

The new folder is created inside the one you right-clicked.

## Create a request

- To create a request at the top level, select the **+** button and then **New request**. The request opens in a tab and is saved at
  once, named `New Request`.
- To create a request in a folder, right-click the folder, select **New...** and then **New request**. Type a name and select **OK**.
  The request opens in a tab, and the folder expands to show it.

The **New...** submenu also creates GraphQL, SOAP, WebSocket, Socket.IO, SSE, MQTT and gRPC requests. See the page of each protocol.

## Organise the tree

![The context menu of the Books folder, with New, New folder, Rename, Settings, Delete, Run folder, Load test, Create a mock server, Monitor folder and Move to](images/08-collections-folder-menu.png)

Right-click an item to open its menu.

| Item | Command | What it does |
|---|---|---|
| Folder or collection | **New...** | Creates a request of the kind you choose inside it |
| Folder or collection | **New folder** | Creates a folder inside it |
| Folder or collection | **Rename** | Renames it. Select **OK** in the dialog |
| Folder or collection | **Settings** | Opens its settings, see below |
| Folder or collection | **Delete** | Deletes it and everything in it, after you confirm |
| Collection | **Export...** | Exports the collection, see [Import and export](Import-and-Export) |
| Folder or collection | **Run folder...**, **Load test...**, **Create a mock server...**, **Monitor folder...** | Start an automation with its requests, see [Collection runner](Collection-Runner), [Load tests](Load-Tests), [Mock servers](Mock-Servers) and [Monitors](Monitors) |
| Request | **Rename** | Renames it |
| Request | **Duplicate** | Creates a copy named `<name> copy` in the same folder and opens it in a tab |
| Request | **Delete** | Deletes the request file, after you confirm |
| Any item | **Move to** | Moves it to **Top level** or to another folder |

**Move to** lists every folder by its path, for example `Bookstore API / Books`. It does not list the place the item is in now. A
folder cannot move into itself or into one of its own folders. A collection that has secret variables cannot be moved.

> **Warning:** Deleting a folder deletes all the requests and folders in it from the workspace. The confirmation dialog states how many
> requests go with it. If the workspace is in Git, you can restore them from Git.

Folders have no **Duplicate** command in 0.6.0. A blank name in a **New** or **Rename** dialog cancels the action.

## Folder and collection settings

![The settings dialog of the Bookstore API collection with its name, description and collection variables](images/08-collections-folder-settings.png)

Right-click a folder or a collection and select **Settings**.

| Section | What it does |
|---|---|
| **Name** and **Description** | The name in the tree and a note about the folder |
| **Collection variables** | Variables for every request in the collection. They override the global variables, and the active environment overrides them. Only collections have this section |
| **Scripts** | Scripts that run for every request in the folder, before the request's own script. See [Scripting](Scripting) |

Select **Save** to keep your changes, or **Close** to leave without saving. For the variables, see
[Environments and variables](Environments-and-Variables).

## Find a request

Select the filter box at the top of the sidebar, or press <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>F</kbd>, and type part of a name or a
URL. The tree shows only the requests that match, with the folders that hold them. Expand a folder if it is collapsed. When a folder
name matches, all its content shows. The search ignores case.

When nothing matches, the sidebar says `No request matches '<text>'.` Clear the box to see the whole tree again.

## History

![The History sidebar with requests grouped by day, each with its method, URL, status, time and duration](images/08-collections-history.png)

Select **History** in the rail to see the requests you sent, newest first, grouped by day, under **Today**, **Yesterday** or the date.

Yaapic records every send that completes, whether it succeeds or fails. A request you cancel is not recorded. Each entry shows the
method, the URL with its `{{variables}}` as you typed them, the status, the time of day and the duration. Yaapic stores the request, not
the response body. It keeps the last 500 entries, in `.yaapic/history.jsonl` in the workspace, which is not for Git.

| To do this | Do this |
|---|---|
| Open a request again | Select the entry. It opens in a new tab with the request as you sent it |
| Open or remove one entry | Right-click it and select **Open** or **Delete** |
| Find an entry | Type in the **Filter history** box. The filter matches the method, the URL, the request name and the status text |
| Empty the history | Select **Clear** and confirm |

An entry opened from the history is a new, unsaved request. Select **Save** to add it to the workspace.

## See also

- [Workspace and files](Workspace-and-Files)
- [Sending HTTP requests](Sending-HTTP-Requests)
- [Environments and variables](Environments-and-Variables)
- [Import and export](Import-and-Export)
