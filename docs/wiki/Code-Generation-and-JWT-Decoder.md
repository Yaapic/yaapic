# Code generation and JWT decoder

Two small tools for working with a request outside Yaapic: **Generate code** turns the open request into code you can paste into a
script or a terminal, and **Decode JWT** shows what is inside a JSON Web Token.

Both open from the command palette: press <kbd>Ctrl</kbd>+<kbd>K</kbd>, type a few letters of the command and press <kbd>Enter</kbd>.

## Generate code

**Before you start:** open the request you want to convert in a tab. The examples use **Create book** in the **Books** folder.

![The Generate code dialog showing the Create book request as a cURL command](images/07-codegen-curl.png)

1. Press <kbd>Ctrl</kbd>+<kbd>K</kbd>, type `Generate code` and press <kbd>Enter</kbd>. The **Generate code for this request** command
   opens the **Generate code** dialog.
2. Read the code in the editor. It starts as **cURL**.
3. Open the **Language** list to choose another language. The code changes at once.
4. Select **Copy** to put the code on the clipboard. The button reads **Copied** for a moment.
5. Select **Close**.

Yaapic remembers the language you chose and opens the dialog with it next time.

### Languages

| Language | The code uses |
|---|---|
| **cURL** | `curl` for a shell |
| **JavaScript (fetch)** | `fetch` |
| **Python (requests)** | the `requests` library |
| **C# (HttpClient)** | `HttpClient` |
| **PowerShell (Invoke-RestMethod)** | `Invoke-RestMethod` |
| **Go (net/http)** | the `net/http` package |

A [plugin](Plugins) can add more languages to the **Language** list. A plugin language shows as its name followed by the plugin name,
for example **HTTPie (HTTPie sample)**. If the plugin fails, the code pane shows the failure as a comment instead of code.

### What the code contains

The code is the request as Yaapic would send it:

- The method, the URL with its query parameters, the enabled headers and the body. A body read from a file is read from the same path.
- Variables are replaced by their values from the active environment. A variable that has no value stays as `{{name}}`, and the dialog
  lists it under **Unresolved variables**.
- The header of **Basic**, **Bearer** and **API key** authentication.
- For **OAuth 2.0** and **JWT** authentication, an `Authorization: Bearer` header with a placeholder where the token goes.
- For **Digest** and **AWS Signature v4**, a comment: your code has to compute the signature.

**Warning:** secret variables are replaced by their real values too, so the generated code can contain passwords and tokens. The dialog
says so: **The generated code may contain secrets (variables are resolved). Do not share it carelessly.** Yaapic does not write the code
to a file. It only shows it and copies it when you select **Copy**.

JavaScript, Python and C# are highlighted. cURL, PowerShell and Go appear as plain text.

## Decode JWT

A JWT is the three-part token, separated by dots, that many APIs hand out after you sign in. The decoder shows the header and the payload
so you can read the claims, and tells you whether the token has expired.

![The JWT decoder with a demo token: its header, its payload and the line saying the token has no expiry](images/07-codegen-jwt-decoder.png)

**Before you start:** copy a token. In the sample workspace, open **OAuth 2.0 client credentials** in the **Auth demos** folder and select
**Send**. Yaapic gets a token and sends it to the echo endpoint, which returns the request headers: copy the text after `Bearer ` in the
`Authorization` line of the body. The sample server issues this demo token, which protects nothing:

```
eyJhbGciOiJub25lIiwidHlwIjoiSldUIn0.eyJzdWIiOiJkZW1vIiwic2NvcGUiOiJib29rczpyZWFkIiwiaXNzIjoiYm9va3N0b3JlIn0.
```

1. Press <kbd>Ctrl</kbd>+<kbd>K</kbd>, type `Decode JWT` and press <kbd>Enter</kbd>.
2. Paste the token into the box, or select **Paste** to paste it from the clipboard.
3. Read the result. The decoder runs as you type and paste.

The dialog shows:

| Part | What it shows |
|---|---|
| Status line | **Valid, expires** and the time, **Expired** and the time, **Not valid yet, starts** and the time, or **No expiry** when the token has no `exp` claim |
| **Header** | The header of the token: its algorithm (`alg`) and type (`typ`) |
| **Payload** | The claims, such as `sub`, `scope` and `iss` |
| **Time claims** | The `exp`, `nbf` and `iat` claims as dates, when the token has them |
| Signature line | **Signature (not verified)**, or **Unsigned token (no signature)** when the third part is empty, as in the demo token |

If the text is not a JWT, a red message tells you why: a token needs exactly three dot-separated parts, and the header and the payload must
be Base64URL-encoded JSON objects.

**Warning:** the decoder never checks the signature, so it cannot tell you that a token is genuine. The dialog repeats it: **The signature
is never verified. Do not trust these claims.** Nothing is sent anywhere, and the token is decoded only when you paste or type it.

## See also

- [Sending HTTP requests](Sending-HTTP-Requests)
- [Authentication](Authentication)
- [Plugins](Plugins)
- [Working with responses](Working-with-Responses)
- [Keyboard shortcuts and command palette](Keyboard-Shortcuts-and-Command-Palette)
