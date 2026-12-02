# Environments and variables

A variable holds a value that you use in many requests, such as a base URL or a token. Write `{{name}}` in a request and Yaapic
replaces it with the value when you send. Environments let you keep one set of values per target (for example `local` and
`staging`) and switch between them in one step.

**Before you start:** open a workspace ([Workspace and files](Workspace-and-Files)). The examples use the Bookstore API sample
workspace, where the `local` environment sets `{{baseUrl}}` to `http://127.0.0.1:5200`.

## Use a variable

Type `{{name}}` in the URL, in a header or parameter value, in the body or in an authentication field. For example, the URL
`{{baseUrl}}/api/books?pageSize={{pageSize}}` uses two variables.

Variable names are case-sensitive: `{{baseurl}}` is not `{{baseUrl}}`. A variable that is disabled (its row is cleared) or that has an
empty name is ignored. A variable that is defined with an empty value counts as defined and is replaced by nothing.

If a variable is not defined, Yaapic still sends the request and leaves `{{name}}` as it is. A warning above the response lists the
names, for example **Unresolved variables: missingVar**.

## Where variables live

Yaapic looks a name up in several places, called scopes, and uses the first one that defines it.

| Order | Scope | Where you set it |
|---|---|---|
| 1 | **Local** | A script, for the current send only ([Scripting](Scripting)) |
| 2 | **Iteration data** | The current row of a data file, while the collection runner runs ([Collection runner](Collection-Runner)) |
| 3 | **Environment** | The active environment |
| 4 | **Collection** | The variables of the collection that holds the request ([Collections, folders and history](Collections-Folders-and-History)) |
| 5 | **Globals** | The global variables, available in every request |
| 6 | **Dynamic** | Built in, see [Dynamic variables](#dynamic-variables) |

A value in an earlier scope hides the same name in a later one. In the sample workspace, `baseUrl` comes from the environment and
`pageSize` from the globals. Local and iteration data values are never stored: they exist only while a send or a run is going.

> **Note:** A script that sets a value in a scope that does not exist, for example the environment when none is active, keeps the
> value for the current send only.

## Highlighting and the variable popup

![The popup that opens on the baseUrl variable with its scope, its value and the Edit and Open links](images/09-environments-variable-popup.png)

Yaapic colours every `{{variable}}` in the URL and in header and parameter values:

| Colour | Meaning |
|---|---|
| Green | The variable is defined in the active environment, the collection or the globals |
| Amber | The variable is not defined anywhere |
| Violet | A dynamic variable such as `{{$guid}}` |

Point at a variable to open its popup. For a defined variable it shows the name, the scope it comes from (**Environment**,
**Collection** or **Globals**) and the current value. A secret variable shows its value masked
([Secrets and the vault](Secrets-and-the-Vault)).

1. Point at `{{baseUrl}}` in the URL.
2. Select **Edit**. The value becomes an editable box.
3. Change it and select **Save**. The new value is written to the environment file at once, and the popup shows it.

For a variable of an environment, **Open** opens the **Environments** dialog on that environment.

### Create an undefined variable

![The popup of an undefined variable with a scope list, a value box and the Create button](images/09-environments-undefined-variable.png)

1. Point at an amber variable. The popup says **Unresolved variable**.
2. Choose the scope in the list: **Active environment**, **Collection** or **Globals**.
3. Type the value and select **Create**. The variable turns green.

When a scope cannot be used, the list says why. A request that is not saved in a collection shows **Collection (Request is not in a
collection)**. With **No environment** selected, the popup starts on **Collection**.

## Manage environments

![The Environments dialog with the local environment selected and its variable table](images/09-environments-editor.png)

Press <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>E</kbd> to open the **Environments** dialog. You can also select the environment
selector in the title bar and choose **Manage environments...**, or use **Manage environments** in the command palette
(<kbd>Ctrl</kbd>+<kbd>K</kbd>).

The list on the left shows **Globals**, then every environment. The one in use carries the label **active**.

| Task | How |
|---|---|
| Create an environment | Select the **+** button (**New environment**). It starts as **New Environment** with no variables |
| Rename it | Select the name at the top of the right pane and type a new name |
| Duplicate it | Select the copy button (**Duplicate**). The copy is called `staging copy` for an environment named `staging` |
| Delete it | Select the red bin button, then **Delete** in the confirmation (**Delete 'staging'?**) |
| Add a variable | Type a name and a value in the empty last row |
| Disable a variable | Clear the checkbox at the start of its row. The row stays, but Yaapic ignores it |
| Remove a variable | Select the cross at the end of its row |

Select **Save** to write your changes. A dot next to an environment in the list shows that it has unsaved changes. **Close** leaves
the dialog.

The **Available in** list under the name limits an environment to **All collections** or to one collection. Yaapic saves each
environment as a file in the `environments` folder of the workspace, named after the environment (`local.env.yaml`).

### Global variables

![The Globals entry of the Environments dialog with two global variables](images/09-environments-globals.png)

Select **Globals** at the top of the list. Its variables are available in every request, and the active environment and the
collection override them. You edit them like the variables of an environment. They are saved in `globals.yaml` at the root of the
workspace.

### Collection variables

Collection variables are edited in the settings of the collection, not in this dialog. See
[Collections, folders and history](Collections-Folders-and-History).

## Switch the active environment

The environment selector in the title bar shows the active environment (`local`). The active environment decides which values
`{{variables}}` take.

1. Select the environment selector.
2. Choose an environment from the list. The selector now shows its name, and the highlighted variables use its values.

The same list has **No environment**, which leaves only the collection, the globals and the dynamic variables. You can also press
<kbd>Ctrl</kbd>+<kbd>K</kbd>, type `Use environment`, and choose **Use environment: staging**.

## Dynamic variables

Dynamic variables are built in. Their value changes every time you send, and you cannot edit them.

| Variable | Value |
|---|---|
| `{{$guid}}` | A new random UUID, for example `3f2b8c1e-9d4a-4e6b-8a57-1c0d2e9f4b36` |
| `{{$timestamp}}` | The current time as Unix seconds, for example `1790000000` |
| `{{$isoTimestamp}}` | The current UTC time in ISO 8601, for example `2026-11-02T09:00:00.000Z` |
| `{{$randomInt}}` | A random whole number from `0` to `1000` |

## Variables set by scripts

Scripts can read variables and set them. A value that a script sets for one send sits above every other scope in the table above.
Values that a script saves in the environment, the collection or the globals stay after the send. See [Scripting](Scripting).

## See also

- [Secrets and the vault](Secrets-and-the-Vault)
- [Collections, folders and history](Collections-Folders-and-History)
- [Sending HTTP requests](Sending-HTTP-Requests)
- [Authentication](Authentication)
- [Scripting](Scripting)
