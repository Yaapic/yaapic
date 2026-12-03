# Getting started

This page tours the main window and walks you through your first request: send it, create another, and save it.

A workspace is a folder on disk that holds your collections, requests and environments as plain files. Yaapic opens one workspace at a
time. See [Workspace and files](Workspace-and-Files).

**Before you start:** install Yaapic ([Installation and updates](Installation-and-Updates)) and open a workspace. The examples use the
Bookstore API sample workspace and its `local` environment, where `{{baseUrl}}` points to `http://127.0.0.1:5200`.

## The main window

![The main window with the List books request sent and a 200 OK response showing a JSON list of books](images/03-getting-started-main-window.png)

| Region | What it holds |
|---|---|
| Title bar | The command palette button (the search icon) and the **environment** selector, here `local` |
| Rail | The buttons on the left edge: **Collections**, **History**, **Runner**, **Load test**, **Mock servers**, **Monitors**, and **Settings** at the bottom |
| Sidebar | The view of the selected rail button. **Collections** shows the request tree, with a filter box (<kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>F</kbd>) and a **New request** button |
| Request tabs | One tab per open request, and the **New tab** button |
| Request pane | The method and URL bar, **Send**, **Save**, and the **Params**, **Headers**, **Body**, **Auth**, **Scripts** and **Settings** tabs |
| Response pane | Status, time and size, and the **Body**, **Headers**, **Timing** and **Diff** tabs |
| Status bar | The layout button, the vault state (**No vault** until you use a secret), **Console** and **Runner** |

## Send a saved request

1. In the **Collections** sidebar, expand **Bookstore API** and its **Books** folder.
2. Select **List books**. It opens in a tab.
3. Select **Send** or press <kbd>Ctrl</kbd>+<kbd>Enter</kbd>.

The response appears below the request: the status (`200 OK`), the time, the size and the JSON body.

## Create and send a new request

1. Press <kbd>Ctrl</kbd>+<kbd>T</kbd>. A tab named **New Request** opens.
2. Select the URL box and type `{{baseUrl}}/api/books/1`. Yaapic highlights `{{baseUrl}}` in green because the active environment
   defines it.
3. Press <kbd>Ctrl</kbd>+<kbd>Enter</kbd> to send it.

![A new request tab with the URL {{baseUrl}}/api/books/1 and the variable highlighted](images/03-getting-started-new-request.png)

The response shows the book with id 1.

## Save a request

1. Press <kbd>Ctrl</kbd>+<kbd>S</kbd>.

   The request is saved in the workspace right away, at the top level of the collection tree, under its tab name (**New Request**). A
   dot on the tab and on **Save** marks unsaved changes until you save.

2. To file it in a folder, right-click it in the tree, select **Move to** and choose the **Books** folder.

See [Collections, folders and history](Collections-Folders-and-History) for renaming, moving and organising requests.

## Switch the environment

Select the environment selector in the title bar (`local`) and choose another environment, for example `staging`. The variables in
your URLs, headers and bodies resolve against the active environment the next time you send. See
[Environments and variables](Environments-and-Variables).

## Change the layout

By default the response sits below the request. Select the layout button in the status bar (**Switch request layout**) to put it
beside the request, and select it again to go back.

![The request pane on the left and the response pane on the right](images/03-getting-started-side-by-side.png)

## Resize the sidebar

Drag the edge between the sidebar and the request area. Yaapic remembers the width. Double-click the edge to reset it.

## Where next

- [Sending HTTP requests](Sending-HTTP-Requests) for methods, headers and bodies
- [Environments and variables](Environments-and-Variables) for `{{variables}}`
- [Authentication](Authentication) for tokens and OAuth
- [Import and export](Import-and-Export) to bring in an existing Postman collection or OpenAPI file

## See also

- [Workspace and files](Workspace-and-Files)
- [Collections, folders and history](Collections-Folders-and-History)
- [Personalization](Personalization)
