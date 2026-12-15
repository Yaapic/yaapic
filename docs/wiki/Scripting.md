# Scripting

A script is a few lines of JavaScript or Lua that Yaapic runs around a request. A pre-request script runs before the request is sent and
can change it. A post-response script runs when the response arrives and can test it, read it and save values for later requests.
Both use the `yaapic` object, described in the [Script API reference](Script-API-Reference).

**Before you start:** open the Bookstore API sample workspace ([Workspace and files](Workspace-and-Files)) and select the `local`
environment. The examples use the **Orders** folder, and the sample API at `{{baseUrl}}`.

## Where scripts live

| Where | How to open it | Runs for |
|---|---|---|
| A request | The **Scripts** tab of the request | That request |
| A folder | Right-click the folder, select **Settings**, scroll to **Scripts** | Every request in the folder |
| A collection | Right-click the collection, select **Settings**, scroll to **Scripts** | Every request in the collection |

Each place holds two blocks, **Pre-request** and **Post-response**. Select the block with the switch at the top of the editor. The number
next to **Scripts** counts the blocks that hold code. An empty block is skipped.

Each block has its own language. Open the language list (**Script language**) and choose **JavaScript** or **Lua**. Changing the
language does not rewrite the code, so replace it with code in the new language. A request can mix languages, and the blocks share
variables and the response.

### Run order

For one send, Yaapic runs the blocks in this order:

1. The pre-request blocks of the collection, then of each folder from the outermost to the innermost, then of the request.
2. The request is sent.
3. The post-response blocks in the same order: the collection first, the request last.

In the sample workspace the collection runs `console.log("Bookstore API: sending a request");` before every request. You can see it
in the console, described below.

## Write a test

A test checks the response. Open **Create order** in the **Orders** folder, select the **Scripts** tab and then **Post-response**.

![The Scripts tab of Create order with a JavaScript post-response script that holds two tests](images/12-scripting-post-response-js.png)

```javascript
yaapic.test("Status is 201", () => yaapic.response.to.have.status(201));
yaapic.test("Order has an id", () => yaapic.expect(yaapic.response.json().orderId).to.equal(5001));
```

Select **Send**. The **Tests** tab of the response reads `2/2`. See [Read the results](#read-the-results).

The request **Create order (Lua test)** does the same in Lua. Lua uses `function ... end` instead of an arrow function, and the
assertions are calls:

![The Scripts tab of Create order (Lua test) with a Lua post-response script](images/12-scripting-lua.png)

```lua
yaapic.test("Status is 201", function()
  yaapic.response.to.have.status(201)
end)
local order = yaapic.response.json()
console.log("order " .. order.orderId .. " is " .. order.status)
```

Select **Send**. The script logs `order 5001 is created` in the console. The Lua names differ a little from the JavaScript ones
(`snake_case`, `is_not` instead of `not`, patterns instead of regular expressions). The
[Script API reference](Script-API-Reference) lists both side by side.

A failed test is a result, not an error: the request and the other tests carry on.

## Save a value from a response

Use `yaapic.environment.set` to keep a value for the next requests. In the post-response script of a request that returns an order:

```javascript
const order = yaapic.response.json();
yaapic.environment.set("orderId", order.orderId);
console.log("Saved orderId", yaapic.environment.get("orderId"));
```

```lua
local order = yaapic.response.json()
yaapic.environment.set("orderId", order.orderId)
console.log("Saved orderId", yaapic.environment.get("orderId"))
```

After the send, `orderId` is a variable of the active environment with the value `5001`: it shows in the **Environments** dialog and
you can write `{{orderId}}` in the next request. `yaapic.collectionVariables.set` and `yaapic.globals.set` work the same way for the
collection and the globals. When there is no active environment (or the request is not in a collection), the value lives only for
the current send and the console shows a warning. See [Environments and variables](Environments-and-Variables).

## Change a request before it is sent

A pre-request script can change the method, the URL, the headers and the body. This one adds a header with a new identifier to
**Bearer** in **Auth demos**, which echoes the headers it receives:

```javascript
yaapic.request.headers.upsert({ key: "X-Request-ID", value: yaapic.variables.replaceIn("{{$guid}}") });
```

```lua
yaapic.request.headers.upsert({ key = "X-Request-ID", value = yaapic.variables.replace_in("{{$guid}}") })
```

In a pre-request script, `yaapic.request.url` and the headers still hold their `{{variables}}`. Call `yaapic.variables.replaceIn`
(Lua: `replace_in`) to resolve a text, including dynamic variables such as `{{$guid}}`.

## Call another request

`yaapic.sendRequest` sends an extra request from a script and gives you its response. It does not change the request you sent. The
URL may hold `{{variables}}`. In the post-response script of **Create order**:

```javascript
const stock = await yaapic.sendRequest("{{baseUrl}}/api/stock");
console.log("In stock:", stock.json().inStock);
yaapic.test("Stock is positive", () => yaapic.expect(stock.json().inStock).to.be.above(0));
```

```lua
local stock, err = yaapic.sendRequest("{{baseUrl}}/api/stock")
if err then error(err) end
console.log("In stock:", stock.json().inStock)
yaapic.test("Stock is positive", function()
  yaapic.expect(stock.json().inStock).to.be.above(0)
end)
```

The console shows the extra request on its own line, tagged `yaapic.sendRequest`, and then `In stock: 12`. In JavaScript you can also
pass a callback, `yaapic.sendRequest(url, (err, res) => { ... })`. In Lua the call waits and returns `res, err`, and exactly one of
them is `nil`.

## Read the results

### The Tests tab

![The Tests tab with one passed test and one failed test showing the message expected 5001 to equal 5002](images/12-scripting-tests-tab.png)

When a script defines tests, a **Tests** tab appears in the response, with the number of passed and total tests (`1/2`). It lists each
test with its message when it fails, and the block that defined it. Use **All** and **Failed** to filter the list. Without a test,
the tab says **No tests ran. Add yaapic.test(...) to the post-response script.**

To see a failure, change the second test of **Create order** to `.to.equal(5002)` and select **Send**. You do not have to save the
request.

### The console

![The console with the collection script line, the network line of the request, and the output of the Lua post-response script](images/12-scripting-console.png)

The console shows what the scripts print and what the network did. Select **Console** in the status bar, press <kbd>Ctrl</kbd>+<kbd>`</kbd>,
or open the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>) and choose **Toggle console**.

Each script block that prints starts a line that names its phase and its origin (the collection, the folder or the request). The
lines below it are the output of that block: `console.log`, `console.warn` and `console.error` in JavaScript and Lua, and one line
per test (`Tests: 1 passed, 0 failed` at the end). A line with an arrow shows a network call: the method, the URL, the status, the
time and the size. Requests sent by `yaapic.sendRequest` carry a `yaapic.sendRequest` tag.

| Control | What it does |
|---|---|
| **All**, **Log**, **Warn**, **Error** | Show only lines of that level |
| **Filter logs** | Show only lines that contain the text |
| **Clear** | Empty the console. The command palette has **Clear console** too |
| **Copy** | Copy the console to the clipboard |
| The close button | Close the panel |

The **Console** button of the status bar shows two small numbers: the warnings and the errors since the console was cleared. Objects
are printed as JSON in JavaScript and as tables in Lua.

## When a script fails

| What happens | Pre-request script | Post-response script |
|---|---|---|
| An error (a thrown error, a typo, a timeout or the memory limit) | **The request is not sent.** The response pane says **No response** and **Pre-request script failed**, with the block, the line and the message | **The response is kept.** The tests that ran before the error are kept, and the **Tests** tab shows a **Script error** box |
| A failed test | Not applicable | A failed line in the **Tests** tab. The script goes on |

For example, `throw new Error("Stop before sending");` in a pre-request script shows `Pre-request script failed — pre-request · Err
pre: Stop before sending`. The console also holds a `Script error` line with the line number. A `while (true) {}` loop stops after
five seconds with `Timeout: Script timed out after 5 s`. When a pre-request script fails, the values it set before the error are
discarded.

## Limits

Scripts run in a sandbox inside Yaapic.

| Limit | Value |
|---|---|
| Time for one block | 5 seconds |
| Memory for one run | 64 MiB (`Memory limit: Script exceeded the memory limit of 64 MiB`) |
| `yaapic.sendRequest` calls per run | 20. The 21st call fails with `yaapic.sendRequest limit of 20 per run reached` |
| Console entries per send | 1 000. Then the console adds **Console output truncated** and drops the rest |

There is no file system, no timers (`setTimeout` is not defined), no `require` (JavaScript says `require is not supported in Yaapic`,
Lua has no `require`, `io` or `os`) and no network except `yaapic.sendRequest`. JavaScript is plain QuickJS (modern syntax, no
`Intl`) and Lua is version 5.4 with the base, string, table, math and utf8 libraries. `console` is the way to print in both.

**Note:** Scripts have no `pm` object. A Postman script that calls `pm.environment.set(...)` stops with `pm is not defined`.
Convert it first, see [Convert a Postman or Bruno script](#convert-a-postman-or-bruno-script).

## Autocompletion and snippets

![The completion list after typing yaapic. with the members collectionVariables, cookies, environment, execution, expect, globals, info, iterationData, request, response and sendRequest](images/12-scripting-autocompletion.png)

The editor suggests names as you type. Type `yaapic.` to see the members of the object, and keep typing to narrow the list. The list
follows the language of the block: `collectionVariables` and `sendRequest` in JavaScript, `collection_variables` and `send_request` in
Lua. Use the arrow keys and <kbd>Enter</kbd> to pick a name. Methods show their parameters.

![The Snippets list of a JavaScript post-response block with Set an environment variable, Read a variable, Log to the console and the test snippets](images/12-scripting-snippets.png)

Select **Snippets** to open a list of ready-made scripts for the current language and phase, such as **Set an environment variable**,
**Test the status code**, **Test a JSON field** and **Save a JSON field to a variable**. Select one to insert it in the editor: the
part you are meant to change is selected, so you can type over it. The list is different for a pre-request and a post-response block,
and for JavaScript and Lua.

A [plugin](Plugins) can add snippets to this list. They are inserted the same way.

## Convert a Postman or Bruno script

Postman scripts use `pm.` where Yaapic uses `yaapic.`, and Bruno scripts use `bru.`, `req.` and `res.`. Yaapic converts them.

1. Open the **Scripts** tab and choose the block, with the language set to **JavaScript**.
2. Select **Paste Postman/Bruno...**. The **Convert a Postman or Bruno script** dialog opens.
3. Paste the script into **Pasted script**. Yaapic guesses the dialect and shows it in **Written for**. Change it to **Postman** or
   **Bruno** if the guess is wrong.
4. Read **Result**, the converted script, and **To check by hand**, the lines that need your attention.
5. Select **Insert**. The result is added at the end of the script in the editor. Select **Save** to keep it.

For example, this Postman script:

```javascript
pm.test("Status is 201", function () { pm.response.to.have.status(201); });
pm.environment.set("orderId", pm.response.json().orderId);
const _ = require("lodash");
```

becomes `yaapic.test(...)` and `yaapic.environment.set(...)`, and **To check by hand** lists `line 1: require - require is not provided in
Yaapic`: the `require` line stays in the result, and it fails when the script runs.

What the converter does not do:

- It converts JavaScript only. In a Lua block the dialog leaves the script unchanged and says **Postman and Bruno scripts are
  JavaScript: switch the editor to JavaScript to convert one**. It never touches strings, comments or the text of template literals.
- It cannot convert what Yaapic does not provide: `require`, `CryptoJS`, `lodash`, `moment`, `cheerio`, `tv4`, `atob` and `btoa`, and
  Postman members such as `pm.vault`, `pm.visualizer`, `pm.require` and `pm.request.auth`. They are renamed or kept, and listed.
- A Bruno member that has no `yaapic` equivalent, such as `bru.runRequest`, is kept as it is and listed.
- It does not recognise regular expression literals.

The [Script compatibility notes](https://github.com/Yaapic/yaapic/blob/main/docs/scripting-compatibility.md) list the differences from
Postman.

## See also

- [Script API reference](Script-API-Reference)
- [Working with responses](Working-with-Responses)
- [Environments and variables](Environments-and-Variables)
- [Collections, folders and history](Collections-Folders-and-History)
- [Collection runner](Collection-Runner)
- [Plugins](Plugins)
- [AI assistant](AI-Assistant)
