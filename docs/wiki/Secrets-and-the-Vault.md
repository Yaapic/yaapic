# Secrets and the vault

A secret variable holds a value you must not share, such as a token or an API key. Yaapic keeps its value in an encrypted vault on
your computer instead of in the workspace files, so it never reaches Git.

**Before you start:** open a workspace ([Workspace and files](Workspace-and-Files)) and read
[Environments and variables](Environments-and-Variables). The examples use the `apiKey` variable of the `local` environment in the
Bookstore API sample workspace, with the fictional value `demo-key`.

## Set up the vault

![The Set up the secret vault dialog with the Windows account (DPAPI) option selected and the Passphrase option below it](images/10-vault-setup.png)

You create the vault once per workspace, the first time you need a secret. The status bar shows **No vault** until then.

1. Press <kbd>Ctrl</kbd>+<kbd>K</kbd>, type `Set up the secret vault`, and press <kbd>Enter</kbd>. You can also select **No vault**
   in the status bar.
2. Under **Protect the vault with**, choose how the key of the vault is protected (see the table below).
3. For **Passphrase**, type the passphrase twice in **Passphrase** and **Confirm passphrase**. It needs at least 8 characters.
   **Create vault** stays disabled until the two entries match, and the dialog shows **Passphrases do not match** when they do not.
4. Select **Create vault**. The status bar now shows **Vault unlocked**.

| Protector | What it does |
|---|---|
| **Windows account (DPAPI)** | Ties the vault key to your Windows account. The vault unlocks itself when you open the workspace |
| **Passphrase** | Asks you for the passphrase each time you open the workspace. Works on every system |

On Windows both options are offered, and **Windows account (DPAPI)** is selected first. Keep a passphrase safe: Yaapic cannot read the
vault without it. See [Platform notes](#platform-notes) for macOS and Linux.

## Mark a variable as secret

![The local environment with the apiKey row masked as dots and its blue lock button](images/10-vault-secret-row.png)

1. Press <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>E</kbd> to open the **Environments** dialog and select the environment.
2. Select the lock button at the end of the row of the variable. It turns blue and the value is masked as dots.
3. Select **Save**. The value moves to the vault and the workspace file keeps only an empty value and `secret: true`.

The lock buttons are greyed out until a vault exists. The same lock button is in the **Globals** table, and collection variables can
be secret too.

To type the value of an empty secret row, select the eye button (**Reveal**) first, select the **Value** box and type. The cell
masks again when you select the eye button a second time.

> **Note:** If you type into a masked, empty secret cell without revealing it first, the cell takes only the first character. Reveal
> it before you type.

To make a secret variable plain again, select its blue lock button once more and **Save**. Yaapic then writes the value into the
workspace file in clear text.

### Use a secret

Use a secret like any other variable: write `{{apiKey}}` in a header, a parameter, the body or an authentication field. Authentication
fields (passwords, tokens, API key values) are stored as plain text in the request file, so write `{{apiKey}}` in the field instead of
the value. See [Authentication](Authentication).

## Lock and unlock

Locking makes Yaapic forget the decrypted values until you unlock again.

| Task | How |
|---|---|
| Lock | Select **Vault unlocked** in the status bar and choose **Lock vault**, or choose **Lock the vault** in the command palette |
| Unlock | Select **Vault locked** in the status bar, or choose **Unlock the vault...** in the command palette. Type the passphrase in the **Unlock the secret vault** dialog and select **Unlock** |

A wrong passphrase shows **Wrong passphrase** and keeps the vault locked. While the vault is locked, the **Environments** dialog shows
**Vault is locked. Unlock it to view or edit secret values.** with an **Unlock** link, and the secret rows stay masked.

A request that uses a secret still goes out while the vault is locked, but the secret has no value. A warning above the response says
**Vault is locked: secret variables are not available.**

> **Note:** A vault protected by your Windows account unlocks itself, so locking it is rarely needed. Its unlock box still asks for a
> passphrase and accepts any text, because the key comes from your Windows account.

## The AI assistant key

If you use the optional [AI assistant](AI-Assistant), its API key is stored in the vault of the workspace too, one key per provider. The
assistant needs the vault unlocked, and Yaapic masks every vault value, the key included, in what it sends.

## What is never written

- **Workspace files.** The environment, collection and globals files hold `secret: true` and an empty value, never the secret.
- **Exports.** Secret values are never exported ([Import and export](Import-and-Export)).
- **Reports and the console.** Reports of the collection runner and the command-line runner, and the output of scripts, show a secret
  value as `••••` ([Collection runner](Collection-Runner)).
- **History.** Yaapic stores a request with its `{{variables}}` as you typed them, so a secret stays out of the history. A value you
  type straight into a field is stored as typed.

The response from a server is shown as it arrives: if a server echoes your secret in its answer, you see it.

## Where the vault is stored

The vault is one file per workspace and per user, outside the workspace. On Windows it is
`%APPDATA%\Yaapic\vaults\<workspace id>.vault`, where `<workspace id>` is the content of `.yaapic/workspace.id` in the workspace. Do not
edit or share it. See [Workspace and files](Workspace-and-Files#files-outside-the-workspace) for the other systems.

### Move to another computer or a teammate

Secrets do not travel with the workspace. After you clone or copy a workspace, the secret variables exist with empty values.
Set up a vault on the new computer and type each value again.

## Secrets in the command-line runner

`yaapic-cli` never opens the vault. Give it a secret through an environment variable named `YAAPIC_VAR_` followed by the name of the
variable:

```powershell
$env:YAAPIC_VAR_apiKey = "demo-key"
yaapic-cli run ./bookstore --folder "Bookstore API" --environment local
```

The value wins over the environment, collection and globals values. See [Command-line runner](Command-Line-Runner).

## Platform notes

On macOS the setup dialog offers **macOS Keychain** and **Passphrase**. On Linux it offers **Secret Service** and **Passphrase**, and
uses the passphrase when the Secret Service is not available. The vault file is in `~/Library/Application Support/Yaapic/vaults` on
macOS and in `$XDG_DATA_HOME/Yaapic/vaults` (or `~/.local/share/Yaapic/vaults`) on Linux. The screenshots on this page are from Windows.

## See also

- [Environments and variables](Environments-and-Variables)
- [Workspace and files](Workspace-and-Files)
- [Authentication](Authentication)
- [Command-line runner](Command-Line-Runner)
- [Import and export](Import-and-Export)
- [AI assistant](AI-Assistant)
