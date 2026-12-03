# MQTT

An MQTT request connects to a broker, subscribes to topic filters, publishes messages and shows everything it receives in a log. Use it to
check what a device or a service publishes, or to send a test message to one.

**Before you start:** open the Bookstore API sample workspace ([Workspace and files](Workspace-and-Files)) and start the sample servers. The
`Protocols` folder holds **Sensors**, an MQTT request for the sample broker at `mqtt://127.0.0.1:5203`.

> **Note:** In 0.5.0 the protocol views exist on Windows only. See [Platform notes](#platform-notes).

![Sensors connected to the sample broker, sensors/# subscribed, one message published to sensors/led and received back, with its QoS and retain flag in the detail](images/21-mqtt-publish.png)

## Create a request

Open the arrow next to **+** in the tab strip and select **New MQTT request**, or right-click a folder, select **New...** and pick **New
MQTT request**. [WebSocket, SSE and Socket.IO](WebSocket-SSE-and-Socket-IO#create-a-request) lists every way to create a request. A request
made from the tab strip is not saved yet: select **Save** (<kbd>Ctrl</kbd>+<kbd>S</kbd>) to write it into your workspace.

The tab has the same layout as the other protocol tabs: the protocol picker, the broker URL, the state (**Disconnected**, **Connecting...**,
**Connected**), the **Connect** or **Disconnect** button and the message log. The log, its filters and its limits are described in
[WebSocket, SSE and Socket.IO](WebSocket-SSE-and-Socket-IO#the-message-log). Four tabs hold the settings of the request: **Publish**,
**Subscriptions**, **Connection** and **Settings**.

## Connect

1. Open **Sensors**, or create a new request and type the broker URL in the URL box, for example `mqtt://127.0.0.1:5203`.
2. Select **Connect**. The state changes to **Connected** and the log shows a line such as
   `Connected to mqtt://127.0.0.1:5203/ in 18 ms (client id yaapic-demo)`.
3. Every subscription that is switched on is subscribed at once, and the log shows one line for each, for example
   `Subscribed to sensors/# (QoS 1)`.
4. Select **Disconnect** when you are done. The log shows **Disconnected**.

The URL starts with `mqtt://` (plain TCP) or `tcp://`; both were tried against the sample broker. The secure form is `mqtts://` (or
`ssl://`). The sample broker does not offer TLS, so this page uses `mqtt://`.

When the broker cannot be reached, the log shows `Could not connect:` followed by the reason, for example
`Could not connect: Error while connecting host 'Unspecified/127.0.0.1:5299'.` When the broker refuses the connection, for example
because of the user name or the password, the log shows `The broker refused the connection:` and the reason. Nothing reconnects by itself:
select **Connect** again.

## Connection settings

![The Connection tab with the client id yaapic-demo, empty user name and password, MQTT version 3.1.1, keep alive 60 and Clean session ticked](images/21-mqtt-connection.png)

Open the **Connection** tab. The fields apply the next time you select **Connect**.

| Field | What it does | Default |
|---|---|---|
| **Client id** | The id the broker knows you by. Leave it empty for a random id that starts with `yaapic-` | empty |
| **Username** | The user name sent to the broker | empty |
| **Password** | The password sent to the broker | empty |
| **MQTT version** | The protocol version: `3.1.1` or `5.0`. Both connect to the sample broker | `3.1.1` |
| **Keep alive (s)** | Seconds between the packets that tell the broker you are still there, from `0` to `65535` | `60` |
| **Clean session** | Ask the broker to forget any earlier session of the same client id | ticked |

The **Settings** tab holds **Timeout (seconds, 0 = default)**, the time to wait for the connection.

There is no **Auth** tab on an MQTT request: type the user name and the password on the **Connection** tab.

## Subscribe to topics

The **Subscriptions** tab lists the topic filters of the request. **Sensors** has one row, `sensors/#`, with QoS `1`.

1. Open the **Subscriptions** tab and select **Add subscription**. A row appears with an empty **Topic** box.
2. Type a topic filter in the **Topic** box, for example `sensors/#`.
3. Pick the **QoS** of the subscription: `0`, `1` or `2`.
4. Leave the box at the left of the row ticked to keep the subscription switched on. Select **Remove row** (the cross) to delete it.

A topic filter can use two wildcards. `+` stands for exactly one level (`sensors/+/temperature` matches `sensors/kitchen/temperature`) and
`#` stands for all the remaining levels, so it can only end the filter (`sensors/#` matches `sensors/led` and `sensors/kitchen/humidity`).

The subscriptions of a request are sent when you connect. While the tab is connected, un-ticking a row unsubscribes at once, with no line in
the log, and ticking it again subscribes again and adds the `Subscribed to ...` line. A subscription the broker refuses shows
`Subscription to <topic> was refused`.

## Publish a message

1. Connect, then open the **Publish** tab.
2. Type the **Topic**, for example `sensors/led`. A topic that holds `+` or `#` is refused with `Enter a topic without wildcards.`
3. Pick the **Format** of the payload: **Text** (sent as it is), **JSON** (sent as text) or **Base64** (decoded and sent as binary data).
4. Pick the **QoS** of the message: `0` (at most once), `1` (at least once) or `2` (exactly once).
5. Tick **Retain** if the broker has to keep the message and hand it to later subscribers.
6. Write the message in the **Payload** box, for example `on`, and select **Publish**. **Publish** stays unavailable until the tab is
   connected.

The log shows the message you sent (an up arrow) and, because `sensors/led` matches the `sensors/#` subscription, the same message coming
back from the broker (a down arrow). A message sent in the **Base64** format shows `Binary, 2 bytes` in the **Sent** row.

> **Note:** In 0.5.0 the **Payload** box of a request opened from a file can look empty although the stored payload is there and
> **Publish** sends it. A request created with **New MQTT request** shows what you type. The screenshots on this page use a request created
> in the app for that reason.

## Read the received messages

Every message that matches a subscription is a **Received** row labelled with its topic, followed by the start of the payload and its size.
Select a row to see it in full below the list: the `qos` and `retain` values of the message come first, then the payload. Text is shown as it
is, JSON is formatted and binary data is shown as a hex dump. **All**, **Sent**, **Received** and **System**, the search box, **Clear** and
**Copy** work as on the other protocol tabs.

## What protocol requests cannot do in 0.5.0

Protocol requests have no scripts, no tests and no [Collection runner](Collection-Runner) run. Reconnection is manual. An MQTT request has
no last-will message and no MQTT 5 properties.

## Platform notes

The MQTT view works on Windows only in 0.5.0. The macOS and Linux apps do not have it yet, and the screenshots on this page are from Windows.

## See also

- [WebSocket, SSE and Socket.IO](WebSocket-SSE-and-Socket-IO)
- [gRPC](gRPC)
- [Workspace and files](Workspace-and-Files)
- [Environments and variables](Environments-and-Variables)
