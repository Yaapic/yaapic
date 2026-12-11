# M9 AI assistant screenshots and runtime check (WinUI)

Captures of the AI assistant taken from the Native AOT build (`dotnet publish src/Yaapic.App.WinUI -c Release -r win-x64 -p:PublishAot=true`)
while the app was driven through UI Automation (`tools/screenshots/Capture-M9Ai.ps1`, which uses `Capture-WinUI.ps1 -Seed ai...`). Window
1440 x 900 px, dark and light. Nothing was compared with a mockup (there is none for the assistant): judgements are those of one reviewer.

**No real provider and no real key were used.** `.yaapic/ai.json` points at `docs/spikes/m9-ai/Stub-Ai.ps1`, a throw-away loopback stub
(`127.0.0.1:5198`, not in `Yaapic.sln`) that serves two fake models, a canned SSE answer (text, a script, a request and a documentation proposal),
a slow variant ("slow" in the message) and a 429 with `retry-after: 5` ("rate limit" in the message). The vault is a throw-away one with a fake
passphrase in a throw-away data dir. Every capture prints the stub's request log (`AILOG`); the stub never logs header values.

## Regenerate

```powershell
dotnet publish src/Yaapic.App.WinUI -c Release -r win-x64 -p:PublishAot=true
pwsh tools/screenshots/Capture-M9Ai.ps1            # every file; -Only <screen> for one screen, -Only french for the French one
```

## Screens

| File | What it shows | Checked |
|---|---|---|
| `panel-off-*` | Assistant opened with the default settings (off): the "off, nothing is sent" text and the Set up button | text, button, stub log empty |
| `settings-off-*` | Settings dialog, off, Anthropic preset (default) | layout, key box disabled without a vault |
| `settings-ollama-*` | Ollama preset: base URL becomes `http://localhost:11434/v1` | preset fills the URL, no key box |
| `settings-models-*` | Custom preset on the stub, "Load models" (a "Contact 127.0.0.1?" confirmation first), model list opened | confirmation, two models listed, one request sent only after Continue |
| `settings-key-*` | OpenAI preset with the vault unlocked, a fake key typed | key field masked (dots), peek icon, Save/Remove key |
| `consent-*` | "Turn on" with a model chosen: the consent text (local server wording) | consent shown before anything is on; the stub log stays empty |
| `panel-ready-*` | Assistant on: provider and model in the header, context chip, input, Send, "Tokens: unknown" | |
| `preview-*` | "Review what will be sent": target and model, request, your text, system prompt, totals, Send / Cancel | the stub log is empty while the preview is open |
| `streaming-*` | A slow answer: text arriving, spinner, Send replaced by Stop | |
| `stopped-*` | Stop pressed mid-answer: "Stopped" under the partial text | |
| `answer-*` | Finished answer: three proposal cards (script, request, documentation), token count | |
| `review-script-*`, `review-request-*`, `review-doc-*` | The review dialog of each proposal kind (script: Replace / Append; request: diff of the body, Open as new tab / Apply; documentation) | diffs shown, nothing applied |
| `rate-limit-*` | 429 with `retry-after: 5`: provider message and a disabled "Retry in N s" button counting down | countdown seen at 3 s |
| `entry-off-*`, `entry-on-*` | The tab strip "+" menu: "New request from description..." only when the assistant is on | hidden when off, shown when on |
| `settings-fr.png` | The settings dialog in French (dark) | translation fits |

## Defects found and fixed in M9-88

Both were Native AOT only (the JIT build ran fine) and both crashed the app with `0xC000027B` (a XAML `E_INVALIDARG`) as soon as the view was created:

- The AI settings dialog bound a `ComboBox` to `IReadOnlyList<AiProviderPreset>` (a compiler-generated list type). Fixed with `ListMap.AiPresets` (copy into an `ObservableCollection`, as the other dialogs do).
- The assistant panel bound each message's `Segments` (`IReadOnlyList`) to an `ItemsRepeater`: sending any message crashed the app when the answer arrived. Fixed with `AssistantMap.Segments`.

## Not verified here (needs a real keyboard, a real provider or more driving)

- Ctrl+Enter in the message box: synthetic Ctrl+Enter (SendKeys and `keybd_event`) did not send; the Send button was used. Not confirmed on a real keyboard.
- Masked `Authorization` header in the preview: a loopback provider needs no key, so the header never exists; a remote provider cannot be used without a real endpoint.
- Preview: unticking a part changing the summary; the "Your text" and "System prompt" expanders opened.
- The Ollama / LM Studio servers themselves (none installed): only the preset and the stub were exercised. "Test connection" was not pressed.
- Consent "Cancel" and "Continue" paths, turning the assistant off again, vault locked / no vault wording in the panel.
- Tab order and the accessible names read by a screen reader (only the UI Automation names used by the script were exercised, e.g. "Message to the assistant", "Send", "Stop", "Review...").
- Resize and reopen of the panel (width persistence), the Explain / generate-tests / description entry points in editors and folder settings, applying a proposal (Replace, Append, Apply, Open as new tab), cURL paste, "Write description", dark/light for every screen (all captured in both, but only a sample was read).
- The Cancel button of the preview and review dialogs uses the same accent fill as the primary button (and the default focus is on Cancel in the "Contact 127.0.0.1?" dialog): cosmetic, not fixed.
