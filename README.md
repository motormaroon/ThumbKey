# ThumbKey

<img src="ThumbKey.png" alt="ThumbKey icon: a dark navy rounded square with a white mouse and a teal left-side thumb button" width="96" height="96" />

ThumbKey is a small Windows tray utility for the Logitech M720 Triathlon over Bluetooth. Press the left-side thumb button to send a keyboard shortcut—**Ctrl+Space** by default—without Logitech Options+ or a separate driver. A tap sends a tap; holding holds the shortcut until release, with a two-minute safeguard.

## Get it

Download one of these from the [Releases](../../releases) page. Both need 64-bit Windows 10 (1703) or later and target the M720 Bluetooth product (`B015`).

- **ThumbKey-Setup-x.y.z.exe**: installs for you alone, with no administrator prompt, into `%LocalAppData%\Programs\ThumbKey`. It adds a Start menu entry and an uninstaller under **Settings > Apps > Installed apps**, and can start ThumbKey when you sign in.
- **ThumbKey-x.y.z-portable.zip**: just the program. Unzip anywhere and run `ThumbKey.exe`.

The files aren't code-signed, so Windows SmartScreen may warn the first time: choose **More info**, then **Run anyway**. `SHA256SUMS.txt` has the checksums.

## Use it

- **Tray icon status:** The thumb button on the tray icon is **teal** when connected, **amber** while waiting or on error, and **grey** when paused. Point at it for details.
- **Left-click** the tray icon for quick controls: status, current shortcut, **Enabled**, **Reconnect**, and **Settings**.
- **Right-click** for the full menu: session press count, **Change shortcut**, **Start with Windows**, **Theme** (**System**, **Light**, or **Dark**, with Windows high-contrast support), **Check for updates**, **About ThumbKey**, and **Exit**.
- **Change shortcut:** press a key or chord, then click **Save** (or **Escape** to cancel). Existing global shortcuts may still respond during capture.
- **Reconnect** reopens the mouse immediately. ThumbKey also watches the Bluetooth link for power cycles, checks the button mapping periodically, and retries after errors.
- **With Logi Options+:** Use one button mapper at a time. While `logioptionsplus_agent.exe` runs, ThumbKey waits. Close Options+ and end that agent in Task Manager to try ThumbKey; to switch back, exit ThumbKey and reopen Options+.
- **Temporary mapping only:** Other mouse buttons keep their hardware functions, and nothing is written permanently to the mouse. Pausing or exiting restores the thumb button immediately (if the process is killed, power-cycle the mouse).

Windows blocks simulated keys in applications running as administrator.

## Updates

**Check for updates** looks for a newer GitHub release only when you ask, using an authenticated [GitHub CLI](https://cli.github.com/) (`gh`). Installed copies download the installer, verify it against `SHA256SUMS.txt`, and restart into the new version after confirmation. Portable copies open the release page.

## Command line

| Command | What it does |
|---|---|
| `ThumbKey.exe` | Starts ThumbKey (does nothing if a copy is already running). |
| `ThumbKey.exe --startup` | Starts the tray utility at sign-in. |
| `ThumbKey.exe --exit` | Closes the running copy and waits until it has stopped. |

## Settings and privacy

Preferences (shortcut and theme) are stored in `HKCU\Software\ThumbKey`. **Start with Windows** manages the `ThumbKey` entry under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Current status and session press count overwrite `%LOCALAPPDATA%\ThumbKey\status.txt`.

ThumbKey reads the mouse's Bluetooth address locally to watch link changes. It does not record audio, store dictation, or go online unless you choose **Check for updates**.

## Build it

Uses the C# compiler that ships with Windows and Windows 10/11 SDK metadata (`Windows.winmd`).

```powershell
.\build.ps1       # builds ThumbKey.exe (exit any running copy in this folder first)
.\release.ps1     # builds the portable ZIP, installer and SHA256SUMS.txt into dist\ (needs Inno Setup 6)
.\make-icon.ps1   # redraws ThumbKey.ico and ThumbKey.png
```

`Probe.cs` is a standalone read-only diagnostic. Compile it with `src\HidDevice.cs` and `src\HidPlusPlus.cs` as an x64 console app to query HID++ feature `1B04`, control `00D0`, and the diversion flag without changing the mouse.

## License

[MIT](LICENSE). ThumbKey is an independent utility and isn't affiliated with Logitech.
