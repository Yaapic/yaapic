# Installation and updates

Yaapic installs from the GitHub Releases page and then keeps itself up to date. This page covers the downloads, the first start, how
updates arrive and how to remove the app.

## Install Yaapic

1. Open the [Releases page](https://github.com/Yaapic/yaapic/releases) and select the latest release.
2. Download the file for your system from the assets of the release:

   | System | File |
   |---|---|
   | Windows | `Yaapic-win-Setup.exe` (or `Yaapic-win-Portable.zip`) |
   | macOS | `Yaapic-osx-Setup.pkg` (or `Yaapic-osx-Portable.zip`) |
   | Linux | `Yaapic.AppImage` |

3. Optional: check the download against the SHA-256 checksums of the release (`SHA256SUMS-win-x64.txt`,
   `SHA256SUMS-osx-arm64.txt` or `SHA256SUMS-linux-x64.txt`).
4. Run the installer. On Windows, `Yaapic-win-Setup.exe` installs Yaapic for your user account and starts it.

> **Note:** the builds are not code-signed unless the release notes say so. Windows SmartScreen or macOS Gatekeeper can ask you to
> confirm before the first start. On Windows, select **More info** and then **Run anyway**. On macOS, allow the app in **System
> Settings**.

On first start Yaapic opens an empty window. Continue with [Getting started](Getting-Started).

The command-line runner is a separate download (`yaapic-cli-<version>-<system>.zip` on the same release page). See
[Command-line runner](Command-Line-Runner).

## Automatic updates

An installed Yaapic checks the GitHub release list when it starts and then every hour while it runs. When a newer version exists, it
downloads it in the background. The update is applied only when you restart the app; Yaapic never restarts by itself.

The only request Yaapic makes for this is the one to GitHub for the release list. Nothing about you or your workspace is sent.

> **Note:** a copy built from source is never updated, and it reports that updates are not available.

### The update banner

A banner appears under the title bar when a newer version is found.

![The update banner reading "Version 1.4.0 is available." with a Download button](images/02-installation-update-banner.png)

| State | What the banner shows | What you can do |
|---|---|---|
| Available | **Version 1.4.0 is available.** | Select **Download**, or close the banner |
| Downloading | **Downloading version 1.4.0... 42%** | Select **Cancel** |
| Ready | **Version 1.4.0 is ready. Restart to update.** | Select **Restart to update** |

(The version number and the percentage above are examples.) If a check or a download fails, Yaapic shows the error in the banner and
keeps working with the current version.

### Update settings

Select the gear icon at the bottom of the rail to open **Settings**. The **Updates** section holds the update options.

![The Settings dialog with the Updates section: Update channel, Check for updates automatically and Check now](images/02-installation-settings-updates.png)

| Setting | What it does |
|---|---|
| **Update channel** | **Stable** offers released versions only. **Preview** also offers pre-releases. The default is the channel of the version you run. |
| **Check for updates automatically** | Turns the check at launch and every hour on or off. |
| **Check now** | Checks once, right away. The text above the button says when the last check ran. |

The command palette (<kbd>Ctrl</kbd>+<kbd>P</kbd> or the search icon in the title bar) also has **Check for updates** and, once a download
is ready, **Restart to update**.

## Uninstall

On Windows, open **Settings** > **Apps** > **Installed apps**, find Yaapic and select **Uninstall**.

Uninstalling keeps your data. Your workspaces stay where they are. The per-user folder `%APPDATA%\Yaapic` also stays: it holds your
preferences (language, accent colour, pane widths), the update settings and the vaults with your secret values. Delete that folder
yourself if you want to remove them too.

## See also

- [Getting started](Getting-Started)
- [Command-line runner](Command-Line-Runner)
- [Secrets and the vault](Secrets-and-the-Vault)
- [Building from source](https://github.com/Yaapic/yaapic#quick-start-about-15-minutes)
