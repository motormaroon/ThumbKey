<p>
  <img src="ThumbKey.png" alt="ThumbKey icon" width="72" height="72" />
</p>

# ThumbKey

A Windows x64 tray utility for the Logitech M720 Triathlon connected over Bluetooth. Press the thumb button to send a keyboard shortcut. The default is **Ctrl+Space**. A tap sends a tap. Holding the button holds the shortcut until release, with a two-minute safeguard. The receiving application determines what the shortcut does.

## Getting started

Run ThumbKey.exe from the portable ZIP or use the per-user installer. Windows handles Bluetooth pairing. No separate driver is required. This build targets the M720 Bluetooth product B015 only.

Use one button mapper at a time. While logioptionsplus_agent.exe runs, ThumbKey waits. Close Options+ and end that agent in Task Manager to try ThumbKey. Keep Options+ installed until you are happy with the switch. If it starts at sign-in, ThumbKey will wait again. To go back, exit ThumbKey and launch Options+.

- The thumb button on the tray icon is teal when connected, amber while waiting or on error, and grey when paused. Hover for details. Left-click for quick controls.
- Right-click for the press count, shortcut, theme, sign-in option and Exit.
- **Check for updates** uses GitHub CLI to access the private repository. Install and sign in to GitHub CLI with an account that can read the repository. Checks happen only when requested. Installed copies offer to download and install a newer version after confirmation and checksum verification. Portable copies offer the release page.
- Choose **Change shortcut**, press a key or chord, then click Save. Press Escape to cancel. Existing global shortcuts may respond during capture.
- Reconnect opens the mouse again. ThumbKey watches the Bluetooth link for power cycles, checks the button mapping periodically and retries after communication errors.
- Pause or exit to release the thumb button to its default behaviour. If the process is killed, power-cycle the mouse to clear temporary diversion.

The other mouse buttons keep their hardware functions. ThumbKey never programs a permanent mapping. Windows may block simulated keys in applications running as administrator.

## Local files and building

Preferences are stored in HKCU\Software\ThumbKey. The current status and session press count overwrite %LOCALAPPDATA%\ThumbKey\status.txt. ThumbKey reads the mouse's Bluetooth address locally to watch connection changes. It does not record audio, store dictation, or send data to a server.

Run `.\build.ps1` in PowerShell with the app closed. The build uses the Windows .NET Framework x64 compiler and Windows SDK metadata (Windows.winmd). Run `.\release.ps1` with Inno Setup 6 to produce the ZIP, installer and checksums in dist. Use --exit to stop a running copy. --startup starts the tray utility.

Probe.cs is a separate read-only diagnostic. Compile it with src\HidDevice.cs and src\HidPlusPlus.cs as an x64 console program. It queries HID++ feature 1B04, control 00D0 and the current diversion flag without changing the mouse.

## License

[MIT](LICENSE)
