# AI assistant

The AI assistant is an optional helper that explains a response, writes tests, writes a folder description and builds a request from a
description. It is off by default. It sends nothing until you turn it on for a workspace, and even then it shows you exactly what it
will send and waits for your confirmation. Everything it produces is a proposal that you review and apply yourself.

**Before you start:** an API key for a provider (Anthropic, OpenAI or another compatible service), or a model server on your own
computer such as Ollama. A key is stored in the [vault](Secrets-and-the-Vault), so the vault must exist and be unlocked.

## What it is, and what it is not

- It works with the **Anthropic** API and with any server that speaks the **OpenAI-compatible** chat API: OpenAI, Ollama, LM Studio or
  your own URL. Yaapic names no model: you pick one from the provider's list or type its name.
- It is off for every workspace until you turn it on there. The setting is per user and per workspace, so a teammate who clones the
  workspace does not get it.
- It only produces text. It never sends a request, runs a script or saves a file by itself. A proposal changes the open request in
  the editor only, which you save or discard as usual.
- It has no memory outside the open window. The conversation is not saved and is dropped when you close the workspace.
- `yaapic-cli` has no assistant.

## Turn it on

![The AI assistant settings dialog with the Ollama provider, its base URL, an empty model list and the Load models button](images/28-ai-assistant-settings.png)

1. Select the assistant button in the title bar (its tooltip is **Assistant (Ctrl+Shift+I)**). The panel opens on the right and says
   **The AI assistant is off for this workspace. Nothing is sent anywhere until you turn it on.**
2. Select **Set up...**. You can also open the command palette and choose **AI assistant settings...**, or select the settings button
   of the panel header. The **AI assistant settings** dialog opens and reads **Off for this workspace**.
3. Open **Provider** and choose **Anthropic**, **OpenAI**, **Ollama**, **LM Studio** or **Custom**. The **Base URL** fills in for the
   first four. For **Custom**, type the URL of an OpenAI-compatible server.
4. Enter an API key (next section), unless the provider runs on your computer and needs none.
5. In **Model**, select **Load models** and choose one, or type a model name. **Load models** asks the provider for its list. Yaapic
   first asks **Contact {host}?** and says it sends a short test message with no workspace data. Select **Continue**.
6. Select **Turn on**. The consent dialog appears (below). Read it, then select **Continue**.
7. Select **Save** to keep your changes, then **Close**. The settings read **On for this workspace**.

**Test connection** sends a short test message and tells you **Connected: {model} answered.** or why it failed. It asks for your
confirmation first, like **Load models**.

### Provider settings

| Setting | What it does | Default |
|---|---|---|
| **Provider** | A preset: **Anthropic**, **OpenAI**, **Ollama**, **LM Studio** or **Custom** | **Anthropic** |
| **Base URL** | The server address | The preset's address |
| **Model** | The model to ask | None: choose one |
| **Max output tokens** | The longest answer, 256 to 64000 | 4096 |
| **Response excerpt (KiB)** | How much of a response body is attached, 0 to 65536 | 8 |
| **Show what will be sent before each message** | Whether every message opens the preview | On |
| **Input price per million tokens**, **Output price per million tokens** | Your own prices, for the cost line | Empty |

A remote provider must use `https`: Yaapic refuses `http` for it with **Use https for a remote provider.** `http` is accepted only
for `localhost`, `127.0.0.1` and `[::1]`. Redirects are not followed.

### The consent dialog

![The consent dialog for a local server: what is sent, what is never sent, the preview and nothing sent unless you ask](images/28-ai-assistant-consent.png)

**Turn on the AI assistant for this workspace?** names the host that will receive data, and says what is sent and what is never sent
(below). It also says that the provider's own retention and training policy applies and that Yaapic does not control it. For a
server on your computer it says that the data stays on this machine. **Cancel** changes nothing. **Turn off** later switches the
assistant off and keeps your provider settings and key.

### Keys and local models

The API key goes into the vault of the workspace, never into a file. In the dialog, type it in **API key**, then select **Save key**.
The field is masked. **Remove key** deletes it after a confirmation, and **A key is stored for this provider.** shows when there is
one. Each provider keeps its own key, so switching providers does not lose it.

- If the vault does not exist yet, the dialog says **Create the vault to store an API key.** Select **Open vault...**.
- If the vault is locked, the panel says **Unlock the vault to use the AI assistant.** and sends nothing.
- A local server (Ollama, LM Studio, or any `localhost` URL) can run without a key. Start the server first and load a model in it.

## The assistant panel

The panel sits at the right of the request tabs and shows only in the **Requests** section. Its width is remembered. From top to
bottom:

- The header: **Assistant**, the provider and model, and the buttons **New conversation**, **AI settings** and close.
- The conversation: your messages, the answers, and a card for each proposal.
- The context chips, such as **Active request: {name}** and **Response**. Select the cross on a chip to leave it out of the next
  message.
- The message box (**Ask about this request (Ctrl+Enter to send)**), with **Send**, which turns into **Stop** while an answer arrives.
- A status line: **Tokens: {in} in, {out} out**, with the total for the conversation, or **Tokens: unknown** when the provider
  gives no count.

The answer streams in as it arrives. **Stop** cancels it and the partial text stays, marked **Stopped**. Only one answer runs at a
time, and Yaapic sends the last 20 messages of the conversation; older ones are dropped with a note.

## Quick actions

The actions below appear only while the assistant is on and ready. When it is off they are hidden.

| Action | Where | What you get |
|---|---|---|
| **Explain with AI** | Response panel, also when a send failed | An explanation in the panel. It attaches the request, the response (status, headers, the start of the body) or the failure message, and the test results |
| **Generate tests with AI** | **Scripts** tab of a request | A post-response script that tests the status, headers, timing and the JSON shape of the response, in the language of the request's script |
| **Write the description with AI** | Folder settings | A description for the folder, from its name and its requests (names, methods and URLs) |
| **New request from description...** | The **+** menu of the tab strip, and the command palette | A request opened in a new unsaved tab |
| The message box | The panel | Free questions about the open request |

### New request from description

1. Select **+** in the tab strip, then **New request from description...**, or choose it in the command palette. The **New request
   from description** dialog opens.
2. Describe the request in the box, or paste a cURL command or a piece of API documentation.
3. Select **Generate**.

A single cURL command is converted on your computer, with no call to any provider: the dialog says **Converted locally from cURL;
nothing was sent.** Any other text goes to the provider after the preview. The text is limited to 200,000 characters.

## Check what is sent

Before a message leaves Yaapic, the **Review what will be sent** dialog opens.

![The Review what will be sent dialog: the target and model, the active request part with a tick box, Your text, System prompt, the totals and the Send and Cancel buttons](images/28-ai-assistant-preview.png)

It names the target (**To {host}, model {model}**), then lists every part of the message with a tick box: the active request, the
response, test results, the script, variable names and **Your text**. Open a part to read its exact text, and the **System prompt**
too. Untick a part to leave it out of this message. The last line gives the size, for example **1565 characters, about 392 tokens, 0
values hidden**. Select **Send** to send exactly what you see, or **Cancel** to send nothing.

If you turn off **Show what will be sent before each message**, the first message of every conversation is still shown, and the
later ones are sent directly. Keep it on for a remote provider.

### What is sent

- The active request as saved, with its `{{variables}}` as written, never their values: method, URL, parameters, headers, body,
  authentication type and fields, scripts and settings.
- The start of the last response (status, headers and the first part of the body, 8 KiB by default), a send failure, and the test
  results.
- The current script, the contents of a folder (names, methods and URLs) and the names of the variables in the active scopes.
- The text you type or paste.

### What is never sent

Variable values, vault secrets, the history, cookies, client certificates and their passwords, the bodies of other requests, and
files from disk (a file in a form is sent as `[file: name]`). Nothing is sent in the background: Yaapic contacts the provider only
when you send a message, use a quick action, or select **Load models** or **Test connection**. There is no telemetry.

### What is masked

Yaapic hides sensitive values before the preview, and each hidden value counts in **{n} values hidden**. It replaces them with
`<redacted>`:

- The values of the headers `Authorization`, `Proxy-Authorization`, `Cookie` and `Set-Cookie`, and of any header, query parameter or
  form field whose name contains `token`, `secret`, `password`, `api-key`, `apikey`, `session` or `signature`.
- Authentication secrets: passwords, tokens, client secrets, API key values, JWT secrets and private keys, AWS secret keys and session
  tokens, and refresh tokens, unless the field is just a `{{variable}}`.
- Every value stored in an unlocked vault, wherever it appears in the text, which includes the AI API key.
- Common token shapes in text and bodies: JWTs, `Bearer` tokens and private key blocks.

**Warning:** masking is a best effort. A secret that you type straight into a body, that is not in the vault and does not look like a
token, is sent. Read the preview before you send.

## Review and apply a proposal

When an answer contains something Yaapic can use, a card appears in the conversation: **Proposed request: {name}**, **Proposed
script ({language})** or **Proposed documentation**. Select **Review...** on the card. The **Review the proposal** dialog opens.

| Proposal | What the dialog shows | Buttons |
|---|---|---|
| Request | The method, URL, parameters, headers, body, authentication and scripts that are proposed | **Open as new tab**, or **Apply to the active request**, which shows a field-by-field difference first |
| Script | A line-by-line difference against the current script | **Replace** or **Append** |
| Documentation | A line-by-line difference against the folder description | **Apply** |

A variable the proposal uses that does not exist in the active scopes is listed as **Variables not defined here: {names}**. A block
that cannot be read shows as text with **This proposal could not be read: {reason}** and cannot be applied.

Applying changes only the draft of the open request: its tab shows as unsaved. Nothing is sent, run or saved. To undo it, discard the
changes or close the tab without saving, as for any edit. A script in Postman style (`pm.*`) is converted to the `yaapic` API before
it is proposed, with the conversion warnings shown.

## Tokens and cost

The status line of the panel shows the tokens of the last answer and of the whole conversation. Yaapic has no price list. To see a
cost, enter the **Input price per million tokens** and the **Output price per million tokens** of your model in the settings, in
your own currency. The line then reads **Cost: ~{amount}**, a rounded estimate without a currency symbol. The preview shows an
estimate of the tokens before you send, from the number of characters; the real count comes from the provider.

Nothing about tokens or cost is stored.

## Privacy

- Off by default, per user and per workspace: the settings are in `.yaapic/ai.json` in the workspace folder. `.yaapic/` is per user and ignored by Git.
- Nothing is sent until you turn the assistant on and confirm each message in the preview.
- The provider's own retention and training rules apply to what you send. Choose a local model when the data must stay on your
  computer.
- The key lives in the encrypted vault, and the vault values are masked in every message.

## Errors

A provider error shows as a line in the conversation with the provider's own message. When trying again can help, a **Retry** button
appears. Yaapic never retries by itself.

| What you see | What it means | What to do |
|---|---|---|
| **Retry in {n} s** (button disabled) | The provider answered 429 (too many requests) or that it is overloaded, with a wait time | Wait for the count to reach zero, then select **Retry** |
| **The provider refused the key.** or a 401 message | The key is wrong or expired | Enter the key again with **Save key** |
| A 404 message about the model | The model name does not exist on this server | Select **Load models** and choose one. For Ollama, pull the model first |
| **Use https for a remote provider.** | The Base URL is `http` and not on your computer | Use the `https` address |
| **Unlock the vault to use the AI assistant.** | The vault is locked | Unlock it from the status bar |
| **The provider cannot be reached.** | The server is down or the address is wrong | Check the Base URL, and start a local server |
| **The provider did not answer in time.** | No answer headers after 60 s, no data for 60 s, or 10 minutes in all | Try again, or choose a faster model |
| **The provider declined to answer this request.** | The model refused | Rephrase the request |
| **The answer reached the output limit ({n} tokens).** | The answer was cut | Raise **Max output tokens** |
| **The text is too long to send (over 200 000 characters).** | The pasted text is too large | Paste less |

## Platform notes

The assistant is described and checked on the Windows app in this version. The macOS and Linux (Avalonia) views of the panel and
of its dialogs are not written up yet, and have not been run on those systems.

Not confirmed on a real keyboard: <kbd>Ctrl</kbd>+<kbd>Enter</kbd> in the message box (use **Send** if it does nothing),
the other keyboard paths of the panel, and a screen reader's reading of it. The masking of the `Authorization` header with a real
remote provider, and the Ollama and LM Studio servers themselves, were not tried with real servers either.

## See also

- [Secrets and the vault](Secrets-and-the-Vault)
- [Scripting](Scripting)
- [Import and export](Import-and-Export)
- [Keyboard shortcuts and command palette](Keyboard-Shortcuts-and-Command-Palette)
- [Troubleshooting and FAQ](Troubleshooting-and-FAQ)
