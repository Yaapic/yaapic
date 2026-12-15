# Authentication

The **Auth** tab of a request signs it with Basic, Bearer, API key, OAuth 2.0, JWT, Digest or AWS Signature v4 credentials. This page
describes each type and the client certificates for mutual TLS.

**Before you start:** open the Bookstore API sample workspace ([Workspace and files](Workspace-and-Files)) and select the `local`
environment. The **Auth demos** folder holds one request per type, each sent to the sample API at `{{baseUrl}}`.

## Choose a type

1. Open a request and select the **Auth** tab. A dot next to **Auth** shows that the request uses authentication.
2. Open the **Type** list and choose **None**, **Basic Auth**, **Bearer Token**, **API Key**, **OAuth 2.0**, **JWT**, **Digest** or
   **AWS Signature v4**.
3. Fill in the fields that appear, then select **Send**.

Authentication belongs to each request: in 0.6.0 a folder or collection cannot pass its credentials down to the requests inside it.
Set the type on every request that needs it.

Every field accepts `{{variables}}`. If you add a header yourself with the name the authentication would use (for example
`Authorization`) and leave it enabled, your header is sent and the authentication header is not added. A pre-request script runs before
the authentication is applied, so it can change the variables that the fields use.

### Keep secrets out of the fields

The fields of the **Auth** tab are saved as plain text in the request file. When a password, secret or key field holds a literal value,
Yaapic shows **Client secret is stored as plain text in the request. Use a secret variable instead.** (the name of the field changes).
Define a secret variable and write `{{name}}` in the field instead. See [Secrets and the vault](Secrets-and-the-Vault). The sample
workspace uses `demo-*` values because they protect nothing.

If the vault is locked, a secret variable stays unresolved until you unlock it.

## Basic

![The Auth tab with Basic Auth: a username and a masked password](images/11-auth-basic.png)

| Field | What it does |
|---|---|
| **Username** | The user name |
| **Password** | The password, masked on screen |

Yaapic sends `Authorization: Basic <base64 of username:password>`.

Try it: open **Basic** in **Auth demos** and select **Send**. The sample API answers `200 OK` with `"authenticated": true`.

## Bearer

| Field | What it does |
|---|---|
| **Token** | The token. Yaapic sends `Authorization: Bearer <token>` |

Try it: open **Bearer**, which uses `{{token}}` from the `local` environment (`demo-token`), and select **Send**. The `/auth/echo`
endpoint returns the headers it received, and you can read `Authorization: Bearer demo-token` in the response.

## API key

![The Auth tab with API Key: the key X-Api-Key, its value and the Header placement](images/11-auth-api-key.png)

| Field | What it does |
|---|---|
| **Key** | The name of the header or query parameter, for example `X-Api-Key` |
| **Value** | The key itself |
| **Add to** | **Header** or **Query Params** |

With **Header**, Yaapic adds the header `X-Api-Key: demo-key`. With **Query Params**, it adds a query parameter with that key and value to the URL.

Try it: open **API key** and select **Send**. The sample API answers `200 OK`.

## OAuth 2.0

![The Auth tab with OAuth 2.0 client credentials: the client authentication, token placement and the status line Valid until with the Get new token and Clear token buttons](images/11-auth-oauth2-client-credentials.png)

Yaapic gets an access token from your token endpoint and sends it with the request. Choose the flow in **Grant type**:
**Client credentials**, **Authorization code (PKCE)** or **Password**.

| Field | What it does |
|---|---|
| **Grant type** | The flow to use |
| **Access token URL** | The absolute `http` or `https` URL of the token endpoint |
| **Authorization URL** | Authorization code only: the page where the user signs in |
| **Redirect URI** | Authorization code only. Default `http://127.0.0.1:8742/callback` |
| **Client ID** | The client identifier |
| **Client secret** | The client secret. Optional for the authorization code flow. Use a `{{variable}}` |
| **Username**, **Password** | Password grant only |
| **Scope** | Optional scopes of the token request |
| **Audience** | Optional audience of the token request |
| **Client authentication** | **Send as Basic auth header** (default) or **Send in the request body** |
| **Add token to** | **Header** (with a **Header prefix**, `Bearer` by default) or **Query Params** (with a **Query parameter name**, `access_token` by default) |

### Client credentials and password

1. Open **OAuth 2.0 client credentials** (or **OAuth 2.0 password**) in **Auth demos**.
2. Select **Send**. Yaapic first posts to `{{baseUrl}}/oauth/token`, then sends the request with the token it received. The response of
   `/auth/echo` shows the `Authorization: Bearer ...` header.
3. Return to the **Auth** tab. The status line under the fields reads **Valid until** and the date the token expires.

Yaapic keeps the token in memory only. It is never written to the workspace, the history or the vault, and it is gone when you close
the app. A token counts as expired 30 seconds before its expiry time. Once it has expired, the next **Send** gets a new one, using the
refresh token when the server issued one.

To forget a token, select **Clear token** in the **Auth** tab, or open the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>) and choose
**Clear OAuth 2.0 tokens** to forget every token. The status line then reads **No token**.

### Authorization code with PKCE

This flow needs a browser sign-in with a real identity provider, so the sample API does not offer it and this page describes it from the
fields only.

1. Choose **Authorization code (PKCE)** and fill in **Authorization URL**, **Access token URL**, **Client ID** and **Redirect URI**.
2. Register the same redirect URI with your identity provider. Its host must be `127.0.0.1` or `localhost`, and its port is the port
   Yaapic listens on during the sign-in.
3. Select **Get new token**. Yaapic opens your default browser on the authorization URL and waits for the redirect. The wait ends after
   three minutes.

**Send** never opens a browser. Without a valid token it stops with **Get a token first: this grant needs an interactive sign-in.**,
and you select **Get new token** first. Yaapic always uses the PKCE method S256 and checks the `state` value of the answer.

Not supported in 0.6.0: the implicit flow, the device code flow, JWT bearer assertions, DPoP and tokens bound to a client certificate.

## JWT

![The Auth tab with JWT: the HS256 algorithm, a masked secret, the Base64 option and the JSON payload](images/11-auth-jwt.png)

Yaapic builds and signs a new JWT each time you send, and adds it to the request. Use it for APIs that expect a token you sign yourself.

| Field | What it does |
|---|---|
| **Algorithm** | `HS256`, `HS384`, `HS512`, `RS256`, `RS384`, `RS512`, `ES256`, `ES384` or `ES512` |
| **Secret** | `HS*` only: the shared secret as text |
| **Secret is Base64 encoded** | `HS*` only: select it when the secret is written in Base64 |
| **Private key (PEM)** | `RS*` and `ES*` only: the private key as PEM text |
| **Payload** | The claims, as a JSON object |
| **Extra header fields** | Optional JSON object merged into the token header. Yaapic always sets `alg` and `typ` |
| **Add the issued-at (iat) claim** | Adds `iat`, unless the payload already has it |
| **Expires in (seconds, 0 for never)** | Above 0, adds `exp`, unless the payload already has it |
| **Add token to** | **Authorization header** (with a **Header prefix**, `Bearer` by default) or **Query parameter** (with a **Query parameter name**, `token` by default) |

Not supported: `PS256`, `EdDSA`, encrypted tokens (JWE) and key files.

Try it: open **JWT signing (HS256)** and select **Send**. The `/auth/echo` response shows `Authorization: Bearer eyJ...`. Copy the token
and open it with **Decode JWT** to read its claims ([Code generation and JWT decoder](Code-Generation-and-JWT-Decoder)).

## Digest

| Field | What it does |
|---|---|
| **Username** | The user name |
| **Password** | The password |

Yaapic first sends a probe with the same method, URL and headers but no body (so a `POST` is not run twice) and no `Authorization`
header. It reads the `WWW-Authenticate: Digest` challenge in the `401` answer, then sends the real request with the answer to that
challenge. If the probe does not return a Digest challenge, the real request is sent unchanged.

Supported: MD5, MD5-sess, SHA-256 and SHA-256-sess, with `qop=auth` or no `qop`. A server that only offers `auth-int` produces the error
**Digest qop 'auth-int' is not supported.**

Try it: open **Digest** and select **Send**. The sample API answers `200 OK`.

## AWS Signature v4

![The Auth tab with AWS Signature v4: access key ID, masked secret key, region us-east-1 and service bookstore](images/11-auth-aws-sigv4.png)

| Field | What it does |
|---|---|
| **Access key ID** | The access key, for example `AKIDEXAMPLE` |
| **Secret access key** | The secret key, masked on screen |
| **Session token** | Optional token of temporary credentials |
| **Region** | The region, for example `us-east-1` |
| **Service** | The service name, for example `bookstore` |

Yaapic signs the request and puts the result in the headers (pre-signed URLs are not available). It adds `Authorization: AWS4-HMAC-SHA256
...`, `x-amz-date` and `x-amz-content-sha256`, plus `x-amz-security-token` when you set a session token. The signature covers `host`,
those headers and `content-type` when the request has one. The URL must be absolute.

The payload hash covers a text body or the content of a binary file. A `multipart/form-data` body is sent as `UNSIGNED-PAYLOAD`.

Try it: open **AWS Signature v4** and select **Send**. The `/auth/echo` response lists the `Authorization`, `x-amz-content-sha256` and
`x-amz-date` headers that Yaapic added.

## Client certificates

Some servers ask the client for a certificate (mutual TLS). Yaapic keeps a list of certificates and picks one for each host.

![The Client certificates dialog with two entries and the form of the Staging mTLS certificate](images/11-auth-client-certificates.png)

1. Open the command palette (<kbd>Ctrl</kbd>+<kbd>K</kbd>) and choose **Client certificates...**.
2. Select the **+** button (**Add a certificate**).
3. Fill in the form, then select **Save**.

| Field | What it does |
|---|---|
| **Name** | A label for the list |
| **Host pattern** | `api.example.com`, or `*.example.com`, optionally with a port such as `*.example.com:8443`. Only `https` requests use a certificate. When several entries match, the most specific one wins |
| **Format** | **PFX** (one file with the key) or **PEM** |
| **Certificate file** | The file, chosen with **Browse** |
| **Key file** | **PEM** only: the file that holds the private key |
| **Passphrase** | Optional. Yaapic stores it in the vault. Leave it empty to keep the current one |

Use the arrows to reorder entries and the bin button (**Remove the certificate**) to delete the selected one. The dialog opens with the
vault warning **Vault is locked: secret variables are not available.** while the vault is locked, because the passphrases live in it.
Select **Unlock** to unlock it. A request to a host that needs a certificate fails with a message asking you to unlock the vault, and
other hosts are not affected.

The list is saved in your user data folder, not in the workspace, so certificates and passphrases never travel with a shared workspace.
Yaapic checks the server certificate with the system trust store. It has no option to add your own authority or to skip the check.

## Plugin methods

A [plugin](Plugins) can add an authentication method, for example a custom request signature. When one is installed and enabled, it
appears in the **Type** list as the method name followed by the plugin name, such as **HMAC signature (HMAC sample)**. Choose it and
fill in the fields it asks for. Every field accepts `{{variables}}`.

The plugin signs the request just before it is sent, and sees that request and the values of its fields. If the plugin is removed or
disabled, the request fails with a message that names it. Generated code cannot reproduce the signature: Yaapic hands the code generator the note **Signed by the plugin {name}; not
reproduced.**

## Troubleshooting

| Message | What to do |
|---|---|
| **Get a token first: this grant needs an interactive sign-in.** | Authorization code: select **Get new token** |
| **Enter an absolute http or https token URL.** | Correct the **Access token URL** |
| **The redirect URI must be http://127.0.0.1:&lt;port&gt;/&lt;path&gt; or http://localhost:&lt;port&gt;/&lt;path&gt;.** | Use a loopback redirect URI |
| **The loopback port ... is already in use.** | Free the port, or change the port of the redirect URI and of the provider registration |
| **No redirect was received within 3 minutes. Try again.** | Select **Get new token** again |
| **The token endpoint answered with an unexpected response (HTTP ...).** | Check the URL, client ID, secret, grant and scope. The answer must be JSON |
| **The JWT payload must be a JSON object.** or **The extra JWT headers must be a JSON object.** | Correct the JSON |
| **The JWT secret or private key is empty.** or **The JWT secret is not valid Base64.** | Fill in the key, or clear **Secret is Base64 encoded** |
| **Enter a username and a password for Digest authentication.** | Fill in both fields |
| **The AWS ... is empty.** | Fill in the field. A variable that is not defined counts as empty |
| **Vault is locked: secret variables are not available.** | Unlock the vault. Secret variables stay unresolved until then |

## See also

- [Sending HTTP requests](Sending-HTTP-Requests)
- [Environments and variables](Environments-and-Variables)
- [Secrets and the vault](Secrets-and-the-Vault)
- [Code generation and JWT decoder](Code-Generation-and-JWT-Decoder)
- [Scripting](Scripting)
- [Plugins](Plugins)
