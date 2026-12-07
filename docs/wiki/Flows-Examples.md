# Flow examples

Two worked flows against the Star Wars API (SWAPI): one that checks a response, branches and passes a value to the next request, and one
that loops over a list and calls a reusable sub-flow for each item. Use them as a pattern for your own API. The blocks and fields are
described on the [Flows](Flows) page.

**Before you start:** read [Flows](Flows) once, and have a workspace open. You need internet access. SWAPI is a public service run by a
third party, so it can be slow or down. The examples use `https://swapi.dev/api`. If it does not answer, set `swapiUrl` below to
`https://swapi.py4e.com/api`, a mirror with the same data. SWAPI needs no key.

## Set up the requests and the environment

1. Create an environment named `swapi` ([Environments and variables](Environments-and-Variables)) with the variable `swapiUrl` set to
   `https://swapi.dev/api`, and make it the active environment.
2. Create a collection named `SWAPI` with these three requests, all `GET` with no body:

   | Request name | URL |
   |---|---|
   | **Get person** | `{{swapiUrl}}/people/{{personId}}/` |
   | **Get planet** | `{{url}}` |
   | **Get film** | `{{swapiUrl}}/films/{{filmId}}/` |

3. Save them.

The requests use `{{personId}}`, `{{url}}` and `{{filmId}}`. These names are not in the environment: the flows set them, as flow
variables, before the request runs. `{{url}}` is a whole address, because SWAPI answers with full links to related items (the
`homeworld`, `films` and `planets` fields).

## Example 1: a person and the homeworld

The flow gets a person by number, checks that it exists, keeps the address of the homeworld, counts the films with a script, waits a
moment, fetches the homeworld and checks it.

```text
Start -> Get person -> Found? --true--> Remember homeworld -> Count films -> Be polite -> Get planet -> Check planet --pass--> Done
                           \--false--> Not found
```

### Build it

1. Select **Flows** in the rail, then **New flow**. In **Flow name** type `Luke and his homeworld`.
2. With nothing selected, under **Initial variables** select **Add variable**. Type `personId` in **Variable** and `1` in **Value**.
   Every run starts with `personId` set to 1. Change it to try another character.
3. Select **Add node** and choose **Request**. In **Name** type `Get person`. In **Request**, pick **Get person** (use **Search
   requests** to filter). Drag from the circle on the right of **Start** to the new node.
4. Add a **Condition** named `Found?`. Under **Checks** select **Add check** and set **Source** to **Status**, **Operator** to
   **equals** and **Value** to `200`. Join the `out` port of **Get person** to it.

   The condition reads the response that arrives on the link. A missing person gives `404`, so the check is not met and the flow takes
   `false`.
5. Add an **End** node named `Not found` and join the `false` port of **Found?** to it.
6. Add a **Set variable** node named `Remember homeworld`. Under **Assignments** select **Add assignment** and set **Source** to **Body**,
   **Name** to `homeworld` and **Into variable** to `url`. Join `true` to it.

   The body of a person holds `"homeworld": "https://swapi.dev/api/planets/1/"`. The node copies that address into the flow variable
   `url`, which the **Get planet** request reads.
7. Add a **Script** node named `Count films`, set **Language** to JavaScript and type in **Script**:

   ```js
   const person = yaapic.response.json();
   console.log(person.name + " appears in " + person.films.length + " films");
   yaapic.variables.set("filmCount", String(person.films.length));
   ```

   The script sees the response the node received (still the person: **Set variable** passes it on). The variable `filmCount` stays in
   the flow for the next nodes.
8. Add a **Delay** node named `Be polite`, with **Delay (ms)** `500`. Public APIs often limit how fast you may call them.
9. Add a **Request** node named `Get planet` and pick the **Get planet** request. Its URL is `{{url}}`, so it gets the address kept in
   step 6.
10. Add an **Assert** node named `Check planet` with four checks:

    | Source | Name | Operator | Value | Label |
    |---|---|---|---|---|
    | **Status** | | equals | `200` | `Planet found` |
    | **Body** | `name` | equals | `Tatooine` | `Planet is Tatooine` |
    | **Body** | `population` | greater than | `1000` | `Has inhabitants` |
    | **Variable** | `filmCount` | greater than | `0` | `Has films` |

    Each check becomes a test in the results. SWAPI sends numbers as text (`"200000"`); **greater than** reads them as numbers.
11. Add two **End** nodes, `Done` and `Check failed`. Join `pass` of **Check planet** to **Done** and `fail` to **Check failed**.
12. Add an **End** node `Request failed`. Join the `error` port of **Get person**, **Count films** and **Get planet** to it. Without these
    links Yaapic shows a warning, and a request that cannot be sent stops the run with the status **Failed**.
13. Check the links against the diagram above, then select **Save**.

Links are made as described in [Flows](Flows#build-a-flow-on-the-canvas): drag from a port, or use **Next nodes** in the inspector.

### Run it

Select **Run**. The nodes turn green one after the other. **Results** lists nine steps: the two requests with their status and
duration, the condition (port `true`), the script, the delay, the assertion with its four tests, and **Done**.

To see the other branch, set `personId` to `99999`. SWAPI answers `404`, **Found?** takes `false` and the run stops at **Not found**
after four steps. The **Found?** step is still green: a condition that follows `false` has done its job.

### Tips on conditions and checks

- A request follows `out` for any answer, even `404` or `500`; the **Condition** or **Assert** after it decides what that means. `error`
  is only for a request that could not be sent (no network, a bad address).
- Use a **Condition** to choose a path and an **Assert** to record a test. A failed **Assert** shows red in the results and the exit code
  of the command line becomes 1; a condition that follows `false` never fails the run.
- Set **Match** to **Any check** to follow `true` when one check is met, for example two **Status** checks (`equals 200` or
  `equals 304`). **All checks** needs every enabled check.
- The operators **exists** and **is missing** need no **Value**. They are the way to ask whether a field is there (**Body** `homeworld`
  **exists**).
- A **Body** name can be a path: `films[0]` is the first film of a person.
- A **Text** source resolves `{{variables}}` in what you type, so `{{swapiUrl}}/planets/1/` works as the **Name** of an assignment.
- A **Variable** source reads a flow variable first, then the environment, collection and globals.

## Example 2: a reusable sub-flow, called once per item

The second flow gets a film, then goes through its `planets` list. For each planet address it calls a sub-flow named **Get planet**, which
fetches the planet and gives its name back.

```text
Planets of a film:  Start -> Get film -> Found? --true--> Each planet --item--> Get planet (sub-flow) -> Planet has a name
                                             \--false--> Film not found     \--done--> Done

Get planet:         Start -> Get planet -> Planet found --pass--> Keep name and climate -> End
```

### Build the sub-flow

1. Select **New flow** and type `Get planet` in **Flow name**.
2. With nothing selected, under **Inputs** select **Add input**. Type `url` as the name and `https://swapi.dev/api/planets/1/` in
   **Default**.

   An input is a value the caller hands in. Because it has a **Default**, a caller that gives nothing gets Tatooine (planet 1). Check
   **Required** instead to force every caller to map it: a **Sub-flow** node that does not map it is then an error.
3. Under **Outputs** select **Add output** twice, and type `name` and `climate`. An output is a flow variable that the caller can read
   when the sub-flow ends.
4. Add a **Request** node `Get planet` that sends the **Get planet** request (URL `{{url}}`), and join **Start** to it.
5. Add an **Assert** node `Planet found` with one check: **Status** **equals** `200`. Join `out` of the request to it.
6. Add a **Set variable** node `Keep name and climate` and join `pass` to it. Add two assignments: **Source** **Body**, **Name** `name`,
   **Into variable** `name`; and **Source** **Body**, **Name** `climate`, **Into variable** `climate`.
7. Add an **End** node and join `out` to it. Select **Save**.

The sub-flow sees only its own variables: its inputs (here `url`) and what its nodes set. Inside it, `{{url}}` is the input. It cannot
read `planetUrl` or any other variable of the calling flow. An **End** node here ends the sub-flow only.

The request node has no `error` link on purpose. A request that cannot be sent makes the sub-flow fail, and the caller handles that on the
`error` port of its **Sub-flow** node. Yaapic warns about the open ports; the warnings do not block a run.

### Build the calling flow

1. Select **New flow** and type `Planets of a film` in **Flow name**. Add the initial variable `filmId` with the value `1`.
2. Add a **Request** node `Get film` that sends the **Get film** request, and join **Start** to it.
3. Add a **Condition** `Found?` with **Status** **equals** `200`, and an **End** node `Film not found` on its `false` port. Join the
   `error` port of **Get film** to **Film not found** too.
4. Add a **For each** node `Each planet`, and join `true` to it. Set **Source** to **Body**, the name to `planets`, **Item variable** to
   `planetUrl` and **Maximum items** to `10`.

   The body of a film holds `"planets": ["https://swapi.dev/api/planets/1/", ...]`. The node runs everything on its `item` port once per
   address, then follows `done`. The current address is in `planetUrl` and its position, from 0, in `planetUrlIndex`.
5. Add a **Sub-flow** node named `Get planet`. In **Flow**, pick **Get planet** (use **Search flows** to filter; **Open flow** jumps to
   it). Join the `item` port of **Each planet** to it.
6. Under **Inputs**, the row `url` appears with the default as a hint. Set its source to **Variable** and the name to `planetUrl`. The
   input now gets the current planet address on every call.

   Leave the row without a value instead and the sub-flow uses its default, Tatooine, for every call.
7. Under **Outputs**, the rows `name` and `climate` appear, each with its output name as **Into variable**. Type `planetName` for `name`.
   Clear the field of `climate`: an output with no variable is ignored.
8. Add an **Assert** node `Planet has a name` with one check: **Variable**, `planetName`, **exists**, label `Planet has a name`. Join `out`
   of the **Sub-flow** node to it.
9. Add an **End** node `Done` on `done` of **Each planet**, an **End** node `Planet failed` on the `error` port of the **Sub-flow** node, and
   an **End** node `No name` on the `fail` port of the assert. Select **Save**.

### Run it

Select **Run** with **Planets of a film** open. Film 1 has three planets (Tatooine, Alderaan and Yavin IV), so **Results** lists 26 steps.
The first planet looks like this in the output of `yaapic-cli flow`, which prints the same steps with the same indentation:

```text
PASS  3. Each planet (forEach)
    PASS  5. Start (start)
    PASS  6. Get planet (request) 200
    PASS  7. Planet found (assert)
    PASS  8. Keep name and climate (setVariable)
    PASS  9. End (end)
  PASS  4. Get planet (flow: Get planet)
  PASS  10. Planet has a name (assert)
  ... the same for the two other planets ...
  PASS  25. Done (end)
```

In the **Results** panel the steps of the called flow are indented below their **Sub-flow** step, and you can collapse the group. A nested
step is a normal step with its own port, duration and tests. Select a nested row to select the **Sub-flow** node on the canvas.

The sub-flow runs once per planet, and each call starts with its own empty variables, so a value set by one call is not visible to the
next one. Only the output copied into `planetName` reaches the caller.

## Run the flows from the command line

Run the flows of a workspace folder with the `swapi` environment:

```text
yaapic-cli flow ./workspace --flow "Luke and his homeworld" --environment swapi
yaapic-cli flow ./workspace --flow "Planets of a film" --environment swapi --reporter junit --output planets.xml
```

Run **Get planet** on its own and it fails with `Invalid URL`: a flow that you start yourself gets no inputs, so `{{url}}` stays unresolved.
Run it through a caller. See [Command-line runner](Command-Line-Runner#run-a-flow).

## The flow files

The flows are saved in the `flows` folder of the workspace. Open the sections below to copy the text. The `request:` ids point to the
requests of the author's workspace, so a pasted flow shows **Missing request** on its request nodes until you pick your own requests in
the **Request** inspector. The checks and the links stay.

<details>
<summary>Luke and his homeworld (<code>luke-and-his-homeworld.flow.yaml</code>)</summary>

```yaml
version: 1
id: aaaaaaaa-0000-0000-0000-000000000001
name: Luke and his homeworld
variables:
- key: personId
  value: "1"
  enabled: true
nodes:
- id: aaaaaaaa-0000-0000-0001-000000000001
  kind: start
  name: Start
  x: 40
  y: 60
- id: aaaaaaaa-0000-0000-0001-000000000002
  kind: request
  name: Get person
  x: 280
  y: 40
  request: 11111111-0000-0000-0000-000000000101
- id: aaaaaaaa-0000-0000-0001-000000000003
  kind: condition
  name: Found?
  x: 520
  y: 40
  match: all
  checks:
  - source: status
    name: ""
    operator: equals
    value: "200"
    enabled: true
    label: ""
- id: aaaaaaaa-0000-0000-0001-000000000004
  kind: setVariable
  name: Remember homeworld
  x: 760
  y: 40
  assignments:
  - variable: url
    source: body
    name: homeworld
- id: aaaaaaaa-0000-0000-0001-000000000005
  kind: script
  name: Count films
  x: 1000
  y: 40
  script:
    language: javascript
    source: |
      const person = yaapic.response.json();
      console.log(person.name + " appears in " + person.films.length + " films");
      yaapic.variables.set("filmCount", String(person.films.length));
- id: aaaaaaaa-0000-0000-0001-000000000006
  kind: delay
  name: Be polite
  x: 1000
  y: 200
  delayMs: 500
- id: aaaaaaaa-0000-0000-0001-000000000007
  kind: request
  name: Get planet
  x: 760
  y: 200
  request: 11111111-0000-0000-0000-000000000102
- id: aaaaaaaa-0000-0000-0001-000000000008
  kind: assert
  name: Check planet
  x: 520
  y: 200
  checks:
  - source: status
    name: ""
    operator: equals
    value: "200"
    enabled: true
    label: "Planet found"
  - source: body
    name: "name"
    operator: equals
    value: "Tatooine"
    enabled: true
    label: "Planet is Tatooine"
  - source: body
    name: "population"
    operator: greaterThan
    value: "1000"
    enabled: true
    label: "Has inhabitants"
  - source: variable
    name: "filmCount"
    operator: greaterThan
    value: "0"
    enabled: true
    label: "Has films"
- id: aaaaaaaa-0000-0000-0001-000000000009
  kind: end
  name: Done
  x: 280
  y: 200
- id: aaaaaaaa-0000-0000-0001-000000000010
  kind: end
  name: Not found
  x: 520
  y: 340
- id: aaaaaaaa-0000-0000-0001-000000000011
  kind: end
  name: Request failed
  x: 280
  y: 340
- id: aaaaaaaa-0000-0000-0001-000000000012
  kind: end
  name: Check failed
  x: 280
  y: 480
edges:
- id: aaaaaaaa-0000-0000-0002-000000000001
  from: aaaaaaaa-0000-0000-0001-000000000001
  port: out
  to: aaaaaaaa-0000-0000-0001-000000000002
- id: aaaaaaaa-0000-0000-0002-000000000002
  from: aaaaaaaa-0000-0000-0001-000000000002
  port: out
  to: aaaaaaaa-0000-0000-0001-000000000003
- id: aaaaaaaa-0000-0000-0002-000000000003
  from: aaaaaaaa-0000-0000-0001-000000000003
  port: true
  to: aaaaaaaa-0000-0000-0001-000000000004
- id: aaaaaaaa-0000-0000-0002-000000000004
  from: aaaaaaaa-0000-0000-0001-000000000003
  port: false
  to: aaaaaaaa-0000-0000-0001-000000000010
- id: aaaaaaaa-0000-0000-0002-000000000005
  from: aaaaaaaa-0000-0000-0001-000000000004
  port: out
  to: aaaaaaaa-0000-0000-0001-000000000005
- id: aaaaaaaa-0000-0000-0002-000000000006
  from: aaaaaaaa-0000-0000-0001-000000000005
  port: out
  to: aaaaaaaa-0000-0000-0001-000000000006
- id: aaaaaaaa-0000-0000-0002-000000000007
  from: aaaaaaaa-0000-0000-0001-000000000006
  port: out
  to: aaaaaaaa-0000-0000-0001-000000000007
- id: aaaaaaaa-0000-0000-0002-000000000008
  from: aaaaaaaa-0000-0000-0001-000000000007
  port: out
  to: aaaaaaaa-0000-0000-0001-000000000008
- id: aaaaaaaa-0000-0000-0002-000000000009
  from: aaaaaaaa-0000-0000-0001-000000000008
  port: pass
  to: aaaaaaaa-0000-0000-0001-000000000009
- id: aaaaaaaa-0000-0000-0002-000000000010
  from: aaaaaaaa-0000-0000-0001-000000000002
  port: error
  to: aaaaaaaa-0000-0000-0001-000000000011
- id: aaaaaaaa-0000-0000-0002-000000000011
  from: aaaaaaaa-0000-0000-0001-000000000007
  port: error
  to: aaaaaaaa-0000-0000-0001-000000000011
- id: aaaaaaaa-0000-0000-0002-000000000012
  from: aaaaaaaa-0000-0000-0001-000000000005
  port: error
  to: aaaaaaaa-0000-0000-0001-000000000011
- id: aaaaaaaa-0000-0000-0002-000000000013
  from: aaaaaaaa-0000-0000-0001-000000000008
  port: fail
  to: aaaaaaaa-0000-0000-0001-000000000012
```

</details>

<details>
<summary>Get planet (<code>get-planet.flow.yaml</code>)</summary>

```yaml
version: 1
id: bbbbbbbb-0000-0000-0000-000000000001
name: Get planet
variables: []
inputs:
- name: url
  default: https://swapi.dev/api/planets/1/
outputs:
- name: name
- name: climate
nodes:
- id: bbbbbbbb-0000-0000-0001-000000000001
  kind: start
  name: Start
  x: 40
  y: 60
- id: bbbbbbbb-0000-0000-0001-000000000002
  kind: request
  name: Get planet
  x: 280
  y: 40
  request: 11111111-0000-0000-0000-000000000102
- id: bbbbbbbb-0000-0000-0001-000000000003
  kind: assert
  name: Planet found
  x: 520
  y: 40
  checks:
  - source: status
    name: ""
    operator: equals
    value: "200"
    enabled: true
    label: "Planet found"
- id: bbbbbbbb-0000-0000-0001-000000000004
  kind: setVariable
  name: Keep name and climate
  x: 760
  y: 40
  assignments:
  - variable: name
    source: body
    name: name
  - variable: climate
    source: body
    name: climate
- id: bbbbbbbb-0000-0000-0001-000000000005
  kind: end
  name: End
  x: 1000
  y: 40
edges:
- id: bbbbbbbb-0000-0000-0002-000000000001
  from: bbbbbbbb-0000-0000-0001-000000000001
  port: out
  to: bbbbbbbb-0000-0000-0001-000000000002
- id: bbbbbbbb-0000-0000-0002-000000000002
  from: bbbbbbbb-0000-0000-0001-000000000002
  port: out
  to: bbbbbbbb-0000-0000-0001-000000000003
- id: bbbbbbbb-0000-0000-0002-000000000003
  from: bbbbbbbb-0000-0000-0001-000000000003
  port: pass
  to: bbbbbbbb-0000-0000-0001-000000000004
- id: bbbbbbbb-0000-0000-0002-000000000004
  from: bbbbbbbb-0000-0000-0001-000000000004
  port: out
  to: bbbbbbbb-0000-0000-0001-000000000005
```

</details>

<details>
<summary>Planets of a film (<code>planets-of-a-film.flow.yaml</code>)</summary>

```yaml
version: 1
id: cccccccc-0000-0000-0000-000000000001
name: Planets of a film
variables:
- key: filmId
  value: "1"
  enabled: true
nodes:
- id: cccccccc-0000-0000-0001-000000000001
  kind: start
  name: Start
  x: 40
  y: 60
- id: cccccccc-0000-0000-0001-000000000002
  kind: request
  name: Get film
  x: 280
  y: 40
  request: 11111111-0000-0000-0000-000000000104
- id: cccccccc-0000-0000-0001-000000000003
  kind: condition
  name: Found?
  x: 520
  y: 40
  match: all
  checks:
  - source: status
    name: ""
    operator: equals
    value: "200"
    enabled: true
    label: ""
- id: cccccccc-0000-0000-0001-000000000004
  kind: forEach
  name: Each planet
  x: 760
  y: 40
  forEach:
    source: body
    name: planets
    itemVariable: planetUrl
    maxItems: 10
- id: cccccccc-0000-0000-0001-000000000005
  kind: flow
  name: Get planet
  x: 1000
  y: 40
  flow: bbbbbbbb-0000-0000-0000-000000000001
  inputs:
  - variable: url
    source: variable
    name: planetUrl
  outputs:
  - output: name
    variable: planetName
  - output: climate
    variable: ""
- id: cccccccc-0000-0000-0001-000000000006
  kind: assert
  name: Planet has a name
  x: 1000
  y: 200
  checks:
  - source: variable
    name: "planetName"
    operator: exists
    value: ""
    enabled: true
    label: "Planet has a name"
- id: cccccccc-0000-0000-0001-000000000007
  kind: end
  name: Done
  x: 760
  y: 200
- id: cccccccc-0000-0000-0001-000000000008
  kind: end
  name: Film not found
  x: 520
  y: 200
- id: cccccccc-0000-0000-0001-000000000009
  kind: end
  name: Planet failed
  x: 1240
  y: 40
- id: cccccccc-0000-0000-0001-000000000010
  kind: end
  name: No name
  x: 1240
  y: 200
edges:
- id: cccccccc-0000-0000-0002-000000000001
  from: cccccccc-0000-0000-0001-000000000001
  port: out
  to: cccccccc-0000-0000-0001-000000000002
- id: cccccccc-0000-0000-0002-000000000002
  from: cccccccc-0000-0000-0001-000000000002
  port: out
  to: cccccccc-0000-0000-0001-000000000003
- id: cccccccc-0000-0000-0002-000000000003
  from: cccccccc-0000-0000-0001-000000000003
  port: true
  to: cccccccc-0000-0000-0001-000000000004
- id: cccccccc-0000-0000-0002-000000000004
  from: cccccccc-0000-0000-0001-000000000003
  port: false
  to: cccccccc-0000-0000-0001-000000000008
- id: cccccccc-0000-0000-0002-000000000005
  from: cccccccc-0000-0000-0001-000000000004
  port: item
  to: cccccccc-0000-0000-0001-000000000005
- id: cccccccc-0000-0000-0002-000000000006
  from: cccccccc-0000-0000-0001-000000000005
  port: out
  to: cccccccc-0000-0000-0001-000000000006
- id: cccccccc-0000-0000-0002-000000000007
  from: cccccccc-0000-0000-0001-000000000004
  port: done
  to: cccccccc-0000-0000-0001-000000000007
- id: cccccccc-0000-0000-0002-000000000008
  from: cccccccc-0000-0000-0001-000000000005
  port: error
  to: cccccccc-0000-0000-0001-000000000009
- id: cccccccc-0000-0000-0002-000000000009
  from: cccccccc-0000-0000-0001-000000000002
  port: error
  to: cccccccc-0000-0000-0001-000000000008
- id: cccccccc-0000-0000-0002-000000000010
  from: cccccccc-0000-0000-0001-000000000006
  port: fail
  to: cccccccc-0000-0000-0001-000000000010
```

</details>

## See also

- [Flows](Flows)
- [Collection runner](Collection-Runner)
- [Command-line runner](Command-Line-Runner)
- [Scripting](Scripting)
