# Script API reference

Every object a script can use, in JavaScript and in Lua, side by side. Scripts are described in [Scripting](Scripting): how to
open the editor, when a script runs and how to read its results. This page is the list of names.

**How to read the tables.** Each member has one name for JavaScript and one for Lua. JavaScript uses camelCase (`replaceIn`) and Lua
uses snake_case (`replace_in`). Where a table shows only one Lua name, the camelCase name works in Lua as well, except where a note
says otherwise. `yaapic` and the objects below it are read-only: you cannot add or replace members.

**Before you start:** the examples use the Bookstore API sample workspace ([Workspace and files](Workspace-and-Files)) with the
`local` environment selected, so `{{baseUrl}}` is `http://127.0.0.1:5200`. Write a post-response script unless the section says
pre-request.

| Object | Pre-request | Post-response |
|---|---|---|
| `yaapic.info`, `yaapic.variables`, `yaapic.environment`, `yaapic.collectionVariables`, `yaapic.globals`, `yaapic.iterationData` | Yes | Yes |
| `yaapic.request` | Read and change | Read |
| `yaapic.response`, `yaapic.cookies` | No: an error | Yes |
| `yaapic.test`, `yaapic.expect`, `yaapic.sendRequest`, `yaapic.execution`, `console` | Yes | Yes |

## yaapic.info

Facts about the script that is running. The values are fixed for the run.

| Member | JavaScript | Lua | What it does |
|---|---|---|---|
| Event | `yaapic.info.eventName` | `yaapic.info.event_name` | `prerequest` before the send, `test` after the response |
| Request name | `yaapic.info.requestName` | `yaapic.info.request_name` | The name of the request that is sent |
| Request id | `yaapic.info.requestId` | `yaapic.info.request_id` | The id of the request |
| Iteration | `yaapic.info.iteration` | `yaapic.info.iteration` | The current iteration of a collection run, starting at 0. 0 outside a run |
| Iteration count | `yaapic.info.iterationCount` | `yaapic.info.iteration_count` | The number of iterations of the run. 1 outside a run |

```javascript
console.log(yaapic.info.requestName, "iteration", yaapic.info.iteration);
```

```lua
console.log(yaapic.info.request_name, "iteration", yaapic.info.iteration)
```

## yaapic.variables

The variables as a request sees them: it reads through every scope in the order of [Environments and
variables](Environments-and-Variables#where-variables-live). Writing, unsetting and clearing act on the **local** scope, which
lasts for the current send only.

The four variable objects (`yaapic.variables`, `yaapic.environment`, `yaapic.collectionVariables`, `yaapic.globals`) share these
members:

| Member | JavaScript | Lua | What it does |
|---|---|---|---|
| Read | `get(name)` | `get(name)` | The value as text, or `undefined` (Lua: `nil`) when the variable does not exist |
| Test | `has(name)` | `has(name)` | `true` when the variable exists |
| Write | `set(name, value)` | `set(name, value)` | Stores the value as text. A number or a boolean becomes its text (`5001` becomes `"5001"`) and an object or a table becomes JSON |
| Remove | `unset(name)` | `unset(name)` | Removes the variable from the scope that is written |
| Remove all | `clear()` | `clear()` | Removes every variable of the scope that is written |
| List | `toObject()` | `to_object()` | An object (Lua: a table) of name and value pairs |
| Resolve | `replaceIn(text)` | `replace_in(text)` | Only on `yaapic.variables`. Replaces every `{{name}}` of the text, dynamic variables such as `{{$guid}}` included |

`name` must be a string. A script that writes a variable stores it in the scope the object stands for, and the value is saved after
the send. When that scope does not exist (no active environment, or a request that is not in a collection), the value lives for the
current send only and the console shows a warning ([Scripting](Scripting#save-a-value-from-a-response)).

```javascript
yaapic.variables.set("note", "hello");
console.log(yaapic.variables.get("note"), yaapic.variables.replaceIn("{{baseUrl}}/api"));
```

```lua
yaapic.variables.set("note", "hello")
console.log(yaapic.variables.get("note"), yaapic.variables.replace_in("{{baseUrl}}/api"))
```

## yaapic.environment

The variables of the active environment, with the members above except `replaceIn`. `yaapic.environment.name` (the name of the
environment) is not supported.

```javascript
yaapic.environment.set("lastStock", yaapic.response.json().inStock);
```

```lua
yaapic.environment.set("lastStock", yaapic.response.json().inStock)
```

## yaapic.collectionVariables

The variables of the collection that holds the request, with the members above except `replaceIn`. Lua also accepts
`yaapic.collection_variables`.

```javascript
yaapic.collectionVariables.set("pageSize", "50");
```

```lua
yaapic.collection_variables.set("pageSize", "50")
```

## yaapic.globals

The global variables of the workspace, with the members above except `replaceIn`.

```javascript
console.log(yaapic.globals.get("userAgent"));
```

```lua
console.log(yaapic.globals.get("userAgent"))
```

## yaapic.iterationData

The current row of the data file of a collection run ([Collection runner](Collection-Runner)). Every value is text. Outside a run the
object is empty. It is read-only.

| Member | JavaScript | Lua | What it does |
|---|---|---|---|
| Read | `get(name)` | `get(name)` | The value of the column, or `undefined` (Lua: `nil`) |
| Test | `has(name)` | `has(name)` | `true` when the row has the column |
| List | `toObject()`, `toJSON()` | `to_object()`, `to_json()` | The whole row as an object (Lua: a table, in no fixed order) |

Lua also accepts `yaapic.iteration_data`.

```javascript
console.log("user", yaapic.iterationData.get("user"));
```

```lua
console.log("user", yaapic.iteration_data.get("user"))
```

## yaapic.request

The request that is being sent. Read it in both phases. Change it in a pre-request script.

> **Note:** In a pre-request script the URL, the headers and the body still hold their `{{variables}}`. Call
> `yaapic.variables.replaceIn` (Lua: `replace_in`) to resolve a text. Yaapic resolves the changed request after the script.

| Member | JavaScript | Lua | What it does |
|---|---|---|---|
| Id | `yaapic.request.id` | `yaapic.request.id` | The id of the request |
| Name | `yaapic.request.name` | `yaapic.request.name` | The name of the request |
| Method | `yaapic.request.method` | `yaapic.request.method` | The HTTP method in capitals. Write it in JavaScript with `yaapic.request.method = "POST"`, in Lua with `yaapic.request.set_method("POST")` |
| Read the method | `yaapic.request.method` | `yaapic.request.get_method()` | Lua also reads `yaapic.request.method` |
| URL | `yaapic.request.url` | `yaapic.request.url` | The URL object, see below. Write the whole URL in JavaScript with `yaapic.request.url = "https://..."`, in Lua with `yaapic.request.set_url("https://...")` |
| Headers | `yaapic.request.headers` | `yaapic.request.headers` | A list, see below |
| Body | `yaapic.request.body` | `yaapic.request.body` | The body object, see below |
| Authentication | `yaapic.request.auth` | `yaapic.request.auth` | Not supported. Add a header in a pre-request script instead |
| Certificate | `yaapic.request.certificate` | `yaapic.request.certificate` | Not supported |

### Lists

Headers, query parameters, URL-encoded body fields and response headers all use the same list. Every call reads the request again.
A name matches without regard to case in the header lists and exactly in the other lists. A disabled row is skipped by `get`, `has`
and `toObject`. A list item is an object `{ key, value }` (Lua: a table), plus `disabled: true` for a disabled row.

| Member | JavaScript | Lua | What it does |
|---|---|---|---|
| Read | `get(key)` | `get(key)` | The value of the first enabled row with that name, or `undefined` (Lua: `nil`) |
| Test | `has(key)` | `has(key)` | `true` when an enabled row has that name |
| Add | `add(item)` | `add(item)` | Appends a row |
| Add or replace | `upsert(item)` | `upsert(item)` | Replaces the first enabled row with that name, or appends one |
| Remove | `remove(key)` | `remove(key)` | Removes every row with that name |
| Loop | `each(fn)` | `each(fn)` | Calls `fn(item)` for every row |
| Count | `count()` | `count()` | The number of rows |
| All | `all()` | `all()` | An array (Lua: a table) of the items |
| By position | `idx(i)` | `idx(i)` | The item at position `i`. JavaScript counts from 0, Lua from 1 |
| List | `toObject()` | `to_object()` | An object of the enabled rows |

The request lists can be changed (`add`, `upsert`, `remove`). The response headers, the form-data fields and the cookies are
read-only: changing them raises `... is read-only`.

### yaapic.request.url

| Member | JavaScript | Lua | What it does |
|---|---|---|---|
| As text | `toString()` | `to_string()` | The URL text, with its `{{variables}}` |
| Replace | `update(text)` | `update(text)` | Sets the whole URL |
| Protocol | `protocol` | `protocol` | The text before `://`, for example `https`. Empty when the URL starts with a variable |
| Host | `host` | `host` | The host as a list of labels (`["example", "com"]`) |
| Port | `port` | `port` | The port as text, or an empty text |
| Path | `path` | `path` | The path segments as a list |
| Hash | `hash` | `hash` | The text after `#` |
| Query | `query` | `query` | A [list](#lists) of the query parameters |
| Host text | `getHost()` | `get_host()` | The host as text |
| Path text | `getPath()` | `get_path()` | The path as text, `/` when empty |
| Query text | `getQueryString()` | `get_query_string()` | The text after `?` |
| Path and query | `getPathWithQuery()` | `get_path_with_query()` | The path, then `?` and the query when there is one |

In JavaScript you can assign `protocol`, `host`, `port`, `path` and `hash`. In Lua they are read-only: build the URL and call
`update`. A URL that starts with `{{baseUrl}}` has an empty protocol, an empty port and the host `{{baseUrl}}`: the variable is not
resolved.

### yaapic.request.body

| Member | JavaScript | Lua | What it does |
|---|---|---|---|
| Mode | `mode` | `mode`, `get_mode()` | `none`, `raw`, `urlencoded`, `formdata` or `binary`. Write it in JavaScript with `body.mode = "raw"`, in Lua with `body.set_mode("raw")`. Only `none`, `raw` and `urlencoded` can be set |
| Raw text | `raw` | `raw`, `get_raw()` | The raw body text. Write it in JavaScript with `body.raw = "..."`, in Lua with `body.set_raw("...")`. It must be a string |
| URL-encoded | `urlencoded` | `urlencoded` | A [list](#lists) of the fields |
| Form-data | `formdata` | `formdata` | A read-only [list](#lists) of the fields |
| As text | `toString()` | `to_string()` | The raw body text |

Lua cannot assign to `yaapic.request.method`, `yaapic.request.url`, `yaapic.request.body.mode` or `yaapic.request.body.raw`: the
assignment raises an error that names the setter to use.

In a pre-request script (the sample request **Bearer** in **Auth demos** echoes the headers it receives):

```javascript
yaapic.request.headers.upsert({ key: "X-Request-ID", value: yaapic.variables.replaceIn("{{$guid}}") });
yaapic.request.url.query.add({ key: "source", value: "script" });
```

```lua
yaapic.request.headers.upsert({ key = "X-Request-ID", value = yaapic.variables.replace_in("{{$guid}}") })
yaapic.request.url.query.add({ key = "source", value = "script" })
```

## yaapic.response

The response, in a post-response script. Reading it in a pre-request script raises `yaapic.response is only available in
post-response scripts`. The object is read-only.

| Member | JavaScript | Lua | What it does |
|---|---|---|---|
| Status code | `code` | `code` | The status code, for example `200` |
| Status text | `status` | `status` | The reason phrase, for example `OK`. `reason()` returns the same text |
| Time | `responseTime` | `response_time` | The time in milliseconds |
| Size | `responseSize` | `response_size` | The body size in bytes |
| Size details | `size()` | `size()` | An object with `body`, `header` (always 0) and `total` |
| Headers | `headers` | `headers` | A read-only [list](#lists) of the response headers. `get` ignores case |
| Body text | `text()` | `text()` | The body as text |
| Body as JSON | `json(reviver)` | `json()` | The parsed body. A body that is not JSON raises `Response body is not valid JSON`. The JavaScript `reviver` is the one of `JSON.parse` |
| Cookies | `cookies` | `cookies` | The cookies the response sets, see [yaapic.cookies](#yaapiccookies) |
| Assertions | `to` | `to` | Response assertions, see below |

```javascript
console.log(yaapic.response.code, yaapic.response.status, yaapic.response.json().inStock);
```

```lua
console.log(yaapic.response.code, yaapic.response.status, yaapic.response.json().inStock)
```

### yaapic.response.to

Assertions about the response. Write them inside `yaapic.test`. A failed assertion fails the test. Every access to `yaapic.response.to`
starts a new chain, so write `yaapic.response.to` each time instead of keeping it in a variable. Words that only make the line read
well are accepted: `to`, `be`, `been`, `is`, `have`, `has`, `with`, `that`, `a`, `an` and `and` (Lua: `also` too). Put `not` (Lua:
`is_not`) before the assertion to negate it.

In JavaScript the flags are properties (`yaapic.response.to.be.ok`). In Lua they are calls (`yaapic.response.to.be.ok()`).

| Assertion | JavaScript | Lua | Passes when |
|---|---|---|---|
| Status | `have.status(codeOrText)` | `have.status(codeOrText)` | The code equals the number, or the reason phrase equals the text |
| Header | `have.header(name[, value])` | `have.header(name[, value])` | A header with that name (ignoring case) exists, and has that value when one is given |
| Body | `have.body([expected])` | `have.body([expected])` | Without an argument, the body is not empty. With a text, the body equals it. JavaScript also takes a regular expression, Lua a pattern |
| JSON body | `have.jsonBody([path[, value]])` | `have.json_body([path[, value]])` | The body is JSON. With a path (`data[0].id`), the path exists, and holds the value when one is given |
| Has a body | `have.withBody` | `have.with_body()` | The body is not empty |
| OK | `be.ok` | `be.ok()` | The code is 200 |
| Success | `be.success` | `be.success()` | The code is 200 to 299 |
| Informational | `be.info` | `be.info()` | The code is 100 to 199 |
| Redirection | `be.redirection` | `be.redirection()` | The code is 300 to 399 |
| Client error | `be.clientError` | `be.client_error()` | The code is 400 to 499 |
| Server error | `be.serverError` | `be.server_error()` | The code is 500 to 599 |
| Error | `be.error` | `be.error()` | The code is 400 to 599 |
| Accepted | `be.accepted` | `be.accepted()` | The code is 202 |
| Bad request | `be.badRequest` | `be.bad_request()` | The code is 400 |
| Unauthorized | `be.unauthorized` | `be.unauthorized()` | The code is 401 |
| Forbidden | `be.forbidden` | `be.forbidden()` | The code is 403 |
| Not found | `be.notFound` | `be.not_found()` | The code is 404 |
| Rate limited | `be.rateLimited` | `be.rate_limited()` | The code is 429 |
| JSON | `be.json` | `be.json()` | The `Content-Type` is `application/json` or ends in `+json`, or is `text/json` |
| HTML | `be.html` | `be.html()` | The `Content-Type` starts with `text/html` |
| Text | `be.text` | `be.text()` | The `Content-Type` starts with `text/` |
| JSON schema | `have.jsonSchema(...)` | `have.json_schema(...)` | Not supported |

A failed assertion reads like `expected response to have status code 201 but got 200`.

```javascript
yaapic.test("Stock answers as JSON", () => {
  yaapic.response.to.have.status(200);
  yaapic.response.to.be.json;
  yaapic.response.to.have.jsonBody("inStock");
  yaapic.response.to.not.be.clientError;
});
```

```lua
yaapic.test("Stock answers as JSON", function()
  yaapic.response.to.have.status(200)
  yaapic.response.to.be.json()
  yaapic.response.to.have.json_body("inStock")
  yaapic.response.to.is_not.be.client_error()
end)
```

## yaapic.test

`yaapic.test(name, fn)` runs `fn` and records a result in the **Tests** tab: passed when `fn` finishes, failed when it raises an
error, with the error as the message. A failed test is a result, not a script error: the script and the other tests carry on. A test
without a function passes.

| Member | JavaScript | Lua | What it does |
|---|---|---|---|
| Define a test | `yaapic.test(name, fn)` | `yaapic.test(name, fn)` | Runs `fn` now and records the result |
| Skip | `yaapic.test.skip(name)` | `yaapic.test.skip(name)` | Writes `skipped name` to the console. The test is not counted |
| Count | `yaapic.test.index()` | `yaapic.test.index()` | The number of tests recorded so far in this script |

In JavaScript, `fn` can also be an `async` function, return a promise, or take a `done` argument: `yaapic.test("x", (done) => {
... done(); })`. A test that has not finished when the script ends cannot finish later and is not recorded. In Lua, `fn` is a plain
function called under `pcall`: there is no `done` and there are no promises. A Lua test records a duration of 0 ms.

```javascript
yaapic.test("Status is 200", () => yaapic.response.to.have.status(200));
```

```lua
yaapic.test("Status is 200", function() yaapic.response.to.have.status(200) end)
```

## yaapic.expect

`yaapic.expect(value[, message])` starts an assertion about any value. The optional `message` is put in front of the failure text
(`my message: expected 1 to equal 2`). `yaapic.expect.fail([message])` fails at once. Failure messages are the same in both
languages, with values written the JavaScript way (Lua `nil` is `undefined`, `yaapic.null` is `null`, `{ a = 1 }` is `{ a: 1 }`).

An assertion is a chain: `yaapic.expect(x).to.be.above(1).and.below(5)`. These words only make the chain read well and do nothing:
`to`, `be`, `been`, `is`, `that`, `which`, `has`, `have`, `with`, `at`, `of`, `same`, `but`, `does`, `still` and `also`. JavaScript
also accepts `and`. Lua reaches `and` through `also` (`.above(1).also.below(5)`).

| Word | JavaScript | Lua | What it does |
|---|---|---|---|
| Negate | `not` | `is_not` | The next assertion must fail instead |
| Deep | `deep` | `deep` | `equal`, `include`, `members`, `property` and `keys` compare by value instead of by identity |
| Own | `own` | `own` | `property` looks at the object itself only |
| Nested | `nested` | `nested` | `property` takes a path such as `a.b[0]` (Lua: `a.b[0]` too, the path is 0-based) |
| Ordered | `ordered` | `ordered` | `members` also checks the order |
| Any, all | `any`, `all` | `any`, `all` | `keys` needs at least one key, or every key |

The assertions:

| Assertion | JavaScript | Lua | Passes when |
|---|---|---|---|
| Equal | `equal(v)`, `equals(v)`, `eq(v)` | `equal(v)`, `equals(v)`, `eq(v)` | Strictly equal. Lua compares tables by identity. With `deep`, equal by value |
| Deep equal | `eql(v)`, `eqls(v)` | `eql(v)`, `eqls(v)` | Equal by value |
| Truthy | `ok` | `ok()` | Not `false`, `0`, `""`, `null` or `undefined` (Lua: not `nil` and not `false`) |
| True | `true` | `is_true()` | The value is `true` |
| False | `false` | `is_false()` | The value is `false` |
| Null | `null` | `is_null()` | The value is `null` (Lua: `yaapic.null`) |
| Undefined | `undefined` | `is_nil()` | The value is `undefined` (Lua: `nil`) |
| NaN | `NaN` | `is_nan()` | The value is not a number |
| Exists | `exist` | `exist()` | The value is not `null` and not `undefined` (Lua: not `nil` and not `yaapic.null`) |
| Empty | `empty` | `empty()` | An empty string, array, object, map or set |
| Type | `a(type)`, `an(type)` | `a(type)`, `an(type)` | The value has the type. JavaScript: `string`, `number`, `boolean`, `array`, `object`, `null`, `undefined`, `function`, `date`, `map`, `set`. Lua: `string`, `number`, `integer`, `float`, `boolean`, `table`, `array`, `object`, `function`, `nil`, `null` |
| Above | `above(n)`, `gt(n)`, `greaterThan(n)` | `above(n)`, `gt(n)` | Greater than `n` |
| At least | `least(n)`, `gte(n)` | `least(n)`, `gte(n)` | Greater than or equal to `n` |
| Below | `below(n)`, `lt(n)`, `lessThan(n)` | `below(n)`, `lt(n)` | Less than `n` |
| At most | `most(n)`, `lte(n)` | `most(n)`, `lte(n)` | Less than or equal to `n` |
| Within | `within(a, b)` | `within(a, b)` | Between `a` and `b`, both included |
| Close to | `closeTo(x, delta)`, `approximately(x, delta)` | `close_to(x, delta)`, `closeTo(x, delta)` | Within `delta` of `x` |
| Length | `lengthOf(n)`, `length(n)` | `length_of(n)`, `lengthOf(n)`, `length(n)` | The length is `n`. In JavaScript, `lengthOf` and `length` also start a chain: `length.above(2)`, `lengthOf.within(1, 3)` |
| Property | `property(name[, value])` | `property(name[, value])` | The object has the property, with that value when one is given. The assertions after it apply to the property value |
| Own property | `ownProperty(name)` | `own_property(name)` | The object itself has the property |
| Keys | `keys(...)`, `key(...)` | `keys(...)`, `key(...)` | The object has exactly these keys. With `include` or `any`: at least these, or at least one. JavaScript takes names or an array, Lua names or a list |
| Include | `include(v)`, `contain(v)` | `include(v)`, `contain(v)` | The string contains the text, the array holds the item, or the object has these properties (`includes` and `contains` work too) |
| Members | `members(list)` | `members(list)` | The array has the same items as `list`. With `include`: at least these items |
| Match | `match(regex)`, `matches(regex)` | `match(pattern)`, `matches(pattern)` | The string matches. JavaScript takes a regular expression, Lua a [Lua pattern](#lua-specifics) |
| String | `string(text)` | `string(text)` | The string contains the text |
| One of | `oneOf(list)` | `one_of(list)`, `oneOf(list)` | The value is an item of `list` |
| Instance of | `instanceOf(type)` | Not supported | The value was made by that constructor |
| Satisfy | `satisfy(fn)`, `satisfies(fn)` | `satisfy(fn)`, `satisfies(fn)` | `fn(value)` returns a truthy result |
| Throw | `throw([errorLike][, match])`, `throws(...)` | `throw([text])`, `throws([text])` | The value is a function that raises an error. With a text, the message contains it. JavaScript also takes a regular expression or an error type |

```javascript
yaapic.test("Stock is a small number", () => {
  const stock = yaapic.response.json();
  yaapic.expect(stock).to.have.property("inStock").that.is.within(0, 100);
  yaapic.expect(stock).to.have.keys("bookId", "inStock");
});
```

```lua
yaapic.test("Stock is a small number", function()
  local stock = yaapic.response.json()
  yaapic.expect(stock).to.have.property("inStock").that.is.within(0, 100)
  yaapic.expect(stock).to.have.keys("bookId", "inStock")
end)
```

## yaapic.sendRequest

Sends an extra request from a script and gives you its response. It does not change the request you sent, and the console lists it
with a `yaapic.sendRequest` tag. A script can make 20 calls. The URL may hold `{{variables}}`.

| Member | JavaScript | Lua | What it does |
|---|---|---|---|
| Send | `yaapic.sendRequest(input)` | `yaapic.sendRequest(input)`, `yaapic.send_request(input)` | JavaScript returns a promise: use `await`. Lua waits and returns `response, err`. Exactly one of them is `nil`, and `err` is text |
| Send with a callback | `yaapic.sendRequest(input, (err, res) => { ... })` | `yaapic.sendRequest(input, function(err, res) ... end)` | JavaScript calls the callback once the current code has finished, and returns `undefined`. Lua calls it before the call returns |

`input` is a URL text, or an object (Lua: a table) with these fields:

| Field | What it holds |
|---|---|
| `url` | The URL. Required |
| `method` | The method, `GET` by default |
| `header` (or `headers`) | An array of `{ key, value }` items (add `disabled: true` to skip one), or an object (Lua: a table) of name and value pairs |
| `body` | `{ mode: "raw", raw: "text" }` or `{ mode: "urlencoded", urlencoded: [{ key, value }] }`. Another mode raises an error |

The response has the members of [yaapic.response](#yaapicresponse), including `to` and `cookies`. A network failure is not an
exception in Lua (it is `err`). In JavaScript it rejects the promise, so `await` raises it.

```javascript
const stock = await yaapic.sendRequest("{{baseUrl}}/api/stock");
console.log("In stock:", stock.json().inStock);
```

```lua
local stock, err = yaapic.sendRequest("{{baseUrl}}/api/stock")
if err then error(err) end
console.log("In stock:", stock.json().inStock)
```

## yaapic.cookies

The cookies set by the current response (its `Set-Cookie` headers), read-only. The same list is available as
`yaapic.response.cookies` and on the response of `yaapic.sendRequest`. Cookies are not stored between requests, and `max-age` is
ignored.

| Member | JavaScript | Lua | What it does |
|---|---|---|---|
| Read | `get(name)` | `get(name)` | The value of the first cookie with that name, or `undefined` (Lua: `nil`) |
| Test | `has(name)` | `has(name)` | `true` when a cookie has that name |
| List | `toObject()` | `to_object()` | An object of name and value pairs |
| Loop | `each(fn)` | `each(fn)` | Calls `fn(cookie)` for every cookie |
| Count | `count()` | `count()` | The number of cookies |
| All | `all()` | `all()` | An array of cookies |
| Cookie jar | `jar()` | `jar()` | Not supported: it raises `The cookie jar is not available in Yaapic yet` |

A cookie has `name`, `value`, `domain`, `path`, `expires`, `httpOnly` (Lua: `http_only` and `httpOnly`) and `secure`.

```javascript
console.log(yaapic.cookies.count(), yaapic.cookies.has("session"));
```

```lua
console.log(yaapic.cookies.count(), yaapic.cookies.has("session"))
```

## yaapic.execution

Controls a collection run ([Collection runner](Collection-Runner)).

| Member | JavaScript | Lua | What it does |
|---|---|---|---|
| Jump | `setNextRequest(nameOrId)` | `set_next_request(nameOrId)` | After the current request, run the request of the run with that name or id next. The last call wins. `null` (Lua: `nil`) stops the run after the current request |
| Skip | `skipRequest()` | `skip_request()` | In a pre-request script: send nothing and run no post-response script for this request |
| Location | `location` | `location` | Not supported |
| Run a request | `runRequest(...)` | `runRequest(...)` | Not supported |

Lua also accepts `setNextRequest` and `skipRequest`. JavaScript has the alias `postman.setNextRequest`. Outside a collection run
`setNextRequest` does nothing and the console shows a warning. A load test ignores `setNextRequest` and skips with `skipRequest`.

```javascript
if (yaapic.variables.get("skip") === "yes") {
  yaapic.execution.skipRequest();
}
```

```lua
if yaapic.variables.get("skip") == "yes" then
  yaapic.execution.skip_request()
end
```

## console

Prints to the console of Yaapic ([Scripting](Scripting#the-console)). The same object exists in JavaScript and Lua.

| Member | What it does |
|---|---|
| `console.log(...)`, `console.info(...)`, `console.warn(...)`, `console.error(...)`, `console.debug(...)` | Write the values on one line, separated by spaces, at that level |

JavaScript writes an object as JSON. Lua writes a table as `{ a = 1, b = { 1, 2 } }`. In Lua `print` is the same as `console.log`.

```javascript
console.log("order", { id: 5001, status: "created" });
```

```lua
console.log("order", { id = 5001, status = "created" })
```

## Lua specifics

Lua scripts use the same objects. These points are the ones that differ from JavaScript.

- **Arrays start at 1.** `yaapic.response.json()[1]` is the first item of a JSON array, and `idx(1)` is the first item of a list. A
  JSON path in a string, such as `have.json_body("data[0].id")` or `nested.property("data[0].id")`, stays 0-based because it
  addresses the JSON text.
- **`nil` and JSON null.** A missing value is `nil`. A JSON `null` read from a body is `yaapic.null`, a value you can compare with
  `yaapic.expect(x).to.is_null()` or `x == yaapic.null`. Writing `nil` or `yaapic.null` as a variable value stores an empty text.
- **Arrays that are empty.** A decoded JSON array carries its length in `n`. Use `yaapic.json.array({})` to make an empty array that
  encodes as `[]`.
- **JSON helpers.** Only Lua has them: `yaapic.json.encode(value)` returns JSON text, `yaapic.json.decode(text)` parses it and
  `yaapic.json.array(table)` marks a table as a JSON array.
- **Assertions are calls.** Write `yaapic.expect(x).to.be.ok()`, not `.ok`. Words Lua reserves are renamed: `not` is `is_not`, `and`
  is `also`, `true`, `false`, `null` and `undefined` are `is_true()`, `is_false()`, `is_null()` and `is_nil()`.
- **Patterns, not regular expressions.** `match(pattern)` and `have.body(pattern)` take Lua patterns: `%d+` instead of `\d+`, `^` and
  `$` for the ends, `%.` to match a dot.
- **Setters instead of assignment.** `yaapic.request.method = "POST"` raises an error: call `yaapic.request.set_method("POST")`. The
  same goes for `set_url`, `url.update`, `body.set_mode` and `body.set_raw`.
- **Errors.** A failed call raises a Lua error with the line of your script. Catch it with `pcall`:
  `local ok, err = pcall(yaapic.response.json)`.
- **Libraries.** Lua 5.4 with the base, `string`, `table`, `math` and `utf8` libraries. There is no `require`, `io`, `os` or
  `print` apart from the console alias, and `collectgarbage` only accepts `"count"`.
- **No `postman` object, no promises, no `done`.**

## Differences from Postman

A Postman script uses `pm` where Yaapic uses `yaapic`. The [converter of the script editor](Scripting#convert-a-postman-or-bruno-script)
renames it for you. What else differs:

- **The object is `yaapic`, not `pm`.** There is no `pm` object: `pm.environment.set(...)` stops with `pm is not defined`.
- **Variable writes.** `set` on the environment, the collection variables and the globals saves the value after the send. When the
  scope does not exist, the value lives for the current send only and the console shows a warning.
- **No libraries.** `CryptoJS`, `lodash`, `moment`, `cheerio`, `tv4`, `uuid`, `atob` and `btoa` are not provided, and `require` is not
  supported. Use plain JavaScript, or `{{$guid}}` for identifiers.
- **Cookies.** Read-only, taken from the current response. There is no cookie jar.
- **Variables in the request.** In a pre-request script the URL and headers keep their `{{variables}}`.
- **`yaapic.info`.** It has `eventName`, `requestName`, `requestId`, `iteration` and `iterationCount` only.
- **Errors.** A failed test is a result. An error in a pre-request script (or a script that runs longer than 5 seconds) cancels
  the send. An error in a post-response script keeps the response and the tests that already ran.
- **Postman aliases.** JavaScript scripts can still call `postman.setEnvironmentVariable`, `getEnvironmentVariable`,
  `clearEnvironmentVariable`, the three `...GlobalVariable` calls and `postman.setNextRequest`.

## Not supported

These members exist so that a script converted from Postman fails with a clear message instead of doing nothing. Using one
raises `<member> is not supported in Yaapic`.

| Member | Use instead |
|---|---|
| `yaapic.request.auth`, `yaapic.request.certificate` | A header set in a pre-request script |
| `yaapic.response.to.have.jsonSchema` (Lua: `json_schema`) | `yaapic.expect` on the fields |
| `yaapic.environment.name` | A variable that holds the name |
| `yaapic.execution.location`, `yaapic.execution.runRequest` | `yaapic.sendRequest` |
| `yaapic.vault`, `yaapic.visualizer`, `yaapic.require`, `postman.visualizer` | Nothing |
| `require(...)`, `CryptoJS` (JavaScript) | Plain JavaScript |
| `yaapic.cookies.jar()` | `yaapic.cookies` of the response |
| `instanceOf` in Lua assertions | `a(type)` |

## Limits

One block runs for at most 5 seconds and 64 MiB, one run makes at most 20 `yaapic.sendRequest` calls, and the console keeps 1 000
entries per send. There is no file system, no timers and no network except `yaapic.sendRequest`. The complete list is in
[Scripting](Scripting#limits).

## See also

- [Scripting](Scripting)
- [Environments and variables](Environments-and-Variables)
- [Working with responses](Working-with-Responses)
- [Collection runner](Collection-Runner)
- [Script compatibility notes](https://github.com/Yaapic/yaapic/blob/main/docs/scripting-compatibility.md)
