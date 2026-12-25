# Isoletta for Windows

[Türkçe](README.tr.md) · [Main README](../README.md)

A control panel on the left or right edge of your desktop and a small live island (**Ada**) at the top center. Requires Windows 10 version 2004 or later (x64).

## Install, update and remove

1. **Check the download (optional).** Compare the code below with the line for `Isoletta-Windows-x64.zip` in `SHA256SUMS.txt` on the [release page](https://github.com/ugurshelby/dynamic-island/releases/latest). The letters can be upper or lower case.

   ```powershell
   Get-FileHash "$HOME\Downloads\Isoletta-Windows-x64.zip"
   ```

2. **Extract the full ZIP** to a folder that can stay, such as `%LOCALAPPDATA%\Programs`. Do not run it from inside the ZIP. Keep all files together; .NET is included.
3. **Open `Isoletta\Isoletta.exe`.** The app has no paid publisher certificate, so SmartScreen may stop it: choose *More info*, then *Run anyway*. Three short steps show the panel and Ada on the first start.

- **Update:** Quit Isoletta from the tray icon, delete the old `Isoletta` folder and extract the new ZIP in the same place. Your note and settings are kept in another folder.
- **Uninstall:** Turn off *Start with Windows* in Settings, quit Isoletta, and delete the folder. To remove your note and settings too, delete `%LOCALAPPDATA%\Isoletta`.

## Open and close

- **Hover:** Hold the pointer over the edge handle, the narrow rail's top arrow, or compact Ada for ~180 ms to expand. Move away without interacting to collapse. Hover does not trigger while dragging.
- **Keyboard shortcuts:** `Ctrl+Alt+K` toggles the panel; `Ctrl+Alt+A` toggles and focuses expanded Ada; `Ctrl+Alt+M` mutes or unmutes the microphone. All are on by default.
- **Tray icon:** Left-click opens the panel. Right-click opens a menu to open the panel, show or hide Ada, start/pause/resume focus, keep the screen on, open settings, or quit.
- **Back and close:** Mouse Back, `Alt+Left`, or `Esc` steps back one level. In the graph, it closes any open sheet first, then returns to the keypad. In Ada, `Esc` collapses it.
- **Screenshot:** Opens the Windows Snipping Tool. Isoletta never redirects to Windows Settings.

## Settings

Open from the gear icon. The list scrolls and includes:

- **Screen edge:** Left or Right.
- **Language:** Automatic, Türkçe, or English. Updates the panel, Ada, and tray menu immediately.
- **Start with Windows:** Off by default. Adds or removes the `Isoletta` entry in Windows startup.
- **Collapse on focus loss**, **Open on hover** (applies to both the panel and Ada), and **Reduce motion** (turns off transitions on both windows; Windows' animation setting is also respected, and keyboard page switches have no delay).
- **Keyboard shortcuts:** Turns `Ctrl+Alt+K`, `Ctrl+Alt+A` and `Ctrl+Alt+M` on or off. Shows a message if another app already uses a shortcut.
- **AI limit alerts:** Shown only when a supported AI CLI is installed.
- **Island settings:** Turn Ada on or off, hide it in fullscreen apps, enable notification previews, or turn notifications off.
- **Check for updates:** Asks GitHub for the latest version and opens the download page if there is one. Isoletta never checks on its own.
- **Hide to edge** and **Quit Isoletta**.

## Ada

Ada runs at the top center of the primary screen in the same process as Isoletta. When idle it shows time, connection, and battery. Click to open quick controls; it expands for active media or a running focus timer. Switch views with the bottom icons or right-click menu.

- **Scroll and keyboard:** Wheel adjusts volume, `Shift` + wheel adjusts brightness, and `Ctrl` uses fine steps. Volume and brightness changes show a temporary indicator. Volume, brightness, and seek bars can be dragged, scrolled, or adjusted with arrow keys when focused.
- **Shelf:** Drop files or folders on Ada to keep them within reach. Drag one out, or use *Drag all*, to drop them in another folder, app or message; click to open, right-click for more, press `Delete` to remove. The shelf holds up to 10 items, stores only their paths in memory and is empty after you quit. The originals are never moved or deleted.
- **Microphone:** Mutes every active microphone in Windows and reads each one back. A microphone you plug in while muted is muted too. Unmuting opens only the ones Isoletta muted, and a message tells you if a device refused. While all are muted, idle Ada shows a red microphone; click it to unmute. An app that uses its own audio driver instead of the Windows microphone list is outside this control. If you quit while muted, Windows keeps the microphones muted.
- **Keep screen on:** Stops the display and the computer from sleeping until you turn it off or quit. It ends by itself at 20% battery when not plugged in.
- **Media and focus:** When both are active, cover art and the countdown share the same area. Starting, pausing, resuming, or ending focus controls the same timer on both surfaces.
- **Notifications:** Shows only the sender app name by default. Enable message previews or disable notifications in *Panel settings → Island settings*. Only new notifications arriving after Ada starts are processed. The last 8 stay in memory only; open the bell icon to view, dismiss or clear them from Ada without affecting Windows notifications. During focus, normal notifications are counted and summarized at the end; Windows notification settings are not changed.
- **Status and fullscreen:** Airplane mode, network, USB, Bluetooth, charging, and low-battery alerts follow what Windows reports. Ada hides in fullscreen apps by default.

## Calculator

Open from the panel or Ada quick controls. Stays open when you switch windows; `Esc` returns to the panel. Copy outputs plain text.

### Typing

Use the keypad or keyboard. Decimal comma and dot, parentheses, implicit multiplication (`2π`, `3x`), and scientific notation (`1.2e-3`) work. Opening `(` auto-inserts `)`; type `)` or Space to exit, and press Backspace inside empty `()` to delete both. Select an expression before pressing root or power to wrap it.

- **Basic:** Four operations, square, square root, and percent (`200×15%` = 30).
- **Scientific:** Trig, logs, powers, roots, and factorial. Default is `RAD`; `DEG` uses degrees (`sqrt(144)+2sin(30)` = 13 in DEG). Right-click `sin`, `cos`, or `tan` for inverse functions, and `√` for cube or nth root. Keyboard syntax includes `root(3;27)`, `abs(-5)`, `ln(e)`, `log(100)`, `asin(1)`, and `pi`.
- **History:** `Enter` or `=` saves the result. `Ans` inserts the last numeric result. Use the clock button or right-click `Ans` to restore the last 12 calculations. History stays in memory and clears on exit.

### Derivative and integral

- **Derivative:** Leave `x` blank to show the symbolic formula; enter `x` to evaluate (`x^3+sin(x)` at `x = 0` in RAD is `1`).
- **Integral:** Leave both bounds blank for indefinite integrals of supported polynomials, powers with linear inner functions, and basic trig expressions. Enter two finite bounds for numeric integration (`sin(x)` from `0` to `π` in RAD is about `2`). Calculations are limited to real numbers; do not use on intervals with singularities or improper integrals.

### Steps

Press `Ctrl+J` or **Steps** to view rules, inner derivatives, bounds, and results. When no symbolic antiderivative is found, definite integrals show the numeric method. **Summary** hides explanations; **Explain** restores them.

### Graph

Press `Ctrl+G` from any tab to plot expressions such as `5x^2`. Zoom with the wheel or `Ctrl` + `+`/`−`, drag or use the arrow keys to pan, and double-click or press `Ctrl+0` to reset. Adding another function keeps your current view. Hover a curve to read values. A derivative point draws an orange tangent; integral bounds shade the area. Finite sampling is used, so very fast changes or singularities can be missed.

- **Extra functions:** `+ Function` (`Ctrl+N`) adds up to 3 expressions (right-hand side only; blank lines are skipped). Kept until exit or *Clear → Plot together*.
- **Points:** **Points** (`Ctrl+M`) lists roots (colored circles), intersections (white circles), and local extrema (diamonds) in the visible x-range. Values are numeric approximations: zoom in to check close points, rapid oscillations, discontinuities, or narrow domains. Overlapping intervals are not listed point by point. Local extrema are compared only with immediate neighbors, not the full domain.

### Shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+1`–`4` | Switch tab (Basic, Scientific, Derivative, Integral) |
| `Ctrl+L` | Select expression |
| `Tab` | Move to `x` or integral bounds |
| `Enter` / `=` | Save result |
| `Ctrl+Delete` | Clear calculation |
| `Ctrl+R` / `Ctrl+U` / `Ctrl+P` | Insert square root / power / `π` |
| `Ctrl+G` | Open graph (`Ctrl` + `+`/`−` zoom, `Ctrl+0` reset) |
| `Ctrl+N` | Add up to 3 extra functions |
| `Ctrl+M` | List roots, intersections, and local extrema |
| `Ctrl+J` | Show worked steps |

## Media

Isoletta compares active Windows media sessions. In automatic mode, a playing source wins; if all players are paused, the last playing source stays selected while its session remains open. Click the track area or right-click the player controls to pick a source, return to automatic selection, or open local media.

- **Seek and controls:** Hover the timeline to preview the target time, then drag or click when the player supports seeking. Previous and next enable only when the player allows them.
- **Late metadata:** Ada keeps your last seek position, does not show the previous track's duration for a new track, and updates artwork once it arrives. Missing artwork shows a colored note icon.
- **Browser audio only:** If a browser exposes only an audio session, Isoletta mutes and unmutes the browser; track title and skip commands are not available.

## Wi-Fi and Bluetooth

Left-click toggles the adapter. Right-click (or `Shift+F10` when focused) opens the list from both the narrow rail and the full panel. Top-right arrows refresh the scan.

- **Wi-Fi:** Select a network to confirm open networks, enter a password, or use a saved Windows profile. Click the connected network to disconnect without turning Wi-Fi off. New personal connections use manual connect mode; enterprise networks need an existing profile. Windows may require location permission to scan.
- **Bluetooth:** Lists paired and nearby devices. Put a new device in pairing mode and select it; depending on the request, enter a PIN, type the displayed code on the device, or confirm matching codes (Windows may also ask to confirm). Disconnecting keeps the pairing. Reconnect works for compatible Bluetooth audio drivers and GATT-capable Bluetooth LE devices. Some keyboards and mice wake and connect on their own; connections held by another app may remain active.
- **Privacy:** Isoletta does not save network passwords or device PINs in its files or logs; Windows manages those records.

## Sound and brightness

- **Sliders:** One wheel notch moves 4 points (`Shift`: 1 point). Precision touchpad steps accumulate; reversing direction or pausing resets the remainder. Drag for faster changes. When focused: Up/Down arrows move 4 points (`Shift`: 1), `Page Up`/`Page Down` move 10, `Home`/`End` jump to min/max.
- **Quick actions:** Speaker mutes or unmutes. The sun icon and right-click open preset levels.
- **Built-in display:** Brightness controls internal displays available through Windows WMI.
- **Audio output:** The first row of the volume mixer shows the current output. Choose another to make it the Windows default, also for calls.
- **Volume mixer:** Lists active and idle audio sessions on the default output device. Adjust volume and mute per app; click *Refresh* to see new sessions. If an app name cannot be resolved, the process name is shown.
- **Battery and power:** Lists installed Windows power plans (including standard plans that Windows may hide while Balanced is active), applies your choice directly, and verifies the active plan after switching.

## Focus timer

Pick a preset or enter minutes and seconds (`00:01` to `23:59:59`). The duration you start with is saved. While running or paused, add or subtract 5 minutes. Right-click Focus to start or end directly. Closing Isoletta stops the timer. Windows notification settings are not changed.

## Notes

Quick notes save automatically as plain text to `%LOCALAPPDATA%\Isoletta\not.txt`. If a note cannot be saved, Isoletta does not quit until you save it or choose to discard it. Use the copy button to copy the whole note.

## AI limits

Shown in the bottom tool row only if **Claude Code**, **Codex**, or **Antigravity** is installed. Displays remaining 5-hour and weekly quotas with reset times; click a card for model groups or approximate local usage details. Data refreshes on open (cached for 5 minutes) or via the refresh button.

Isoletta queries the installed CLI tools directly from a neutral temp folder. It never opens credential files. Claude Code answers its own `/usage` command without a model. In case a version does not know that command, the call names a model that does not exist, so Anthropic refuses it and no quota is spent; that version is not asked again. Enable **AI limit alerts** in Settings to check every 15 minutes and warn when a primary quota reaches 15% or lower.

## Files Isoletta writes

- `%LOCALAPPDATA%\Isoletta\not.txt` — Quick note (plain text).
- `%LOCALAPPDATA%\Isoletta\not-<date>.txt`: Written only when another Windows session changed the note at the same time, so neither text is lost.
- `%LOCALAPPDATA%\Isoletta\microphones.txt`: The microphones that Isoletta muted, so it can open the same ones after a restart. Deleted when you unmute.
- `%LOCALAPPDATA%\Isoletta\preferences.txt` — Panel and Ada settings.
- `%LOCALAPPDATA%\Isoletta\errors.log`: Technical details of an unexpected error, written only when one happens (at most two files of 64 KB). It is never sent anywhere.
- `%LOCALAPPDATA%\Isoletta\claude-usage-blocked.txt`: The installed Claude Code version that does not know `/usage`, so it is not asked again.
- `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (`Isoletta`) — Written only when *Start with Windows* is on; deleted when turned off.
- `%TEMP%\Isoletta` — Empty working folder used when running AI CLI checks so they do not load project instructions or hooks.

Third-party notices for Fluent UI System Icons and NAudio are in [NOTICE.txt](NOTICE.txt).

## Checks for developers

Build instructions and contribution rules live in [CONTRIBUTING.md](../CONTRIBUTING.md). Requires the .NET 10 SDK on Windows.

```powershell
./windows/package.ps1                      # publish dist/Isoletta, run --check, build ZIP
.\dist\Isoletta\Isoletta.exe --check             # layout, input, calculator and status checks -> checks.log
.\dist\Isoletta\Isoletta.exe --preview --lang en # render English preview PNGs (omit --lang en for Turkish)
.\dist\Isoletta\Isoletta.exe --check --usage     # include live AI CLI limit reads
```

`--profile <full folder path>` starts a separate copy with its own files next to the installed app. [scripts/measure.ps1](../scripts/measure.ps1) uses it to compare idle processor use, memory and startup of two builds under the same conditions.

Optional probes (run with `--check`, defined in [package.ps1](package.ps1) and `Checks/`):

| Flag | What it tests |
| --- | --- |
| `--scan` | Runs a Wi-Fi scan and logs counts. |
| `--scan-bluetooth` | Turns Bluetooth on if needed, scans for 14 s, then restores its state (paired devices may auto-connect). |
| `--test-local` | Creates a silent Windows player and tests transport commands (`local-check.log`). |
| `--test-player` | Sends commands only to the test track playing in Chrome from [Checks/player.html](Checks/player.html) (`player-check.log`). |
| `--same-brightness` | Writes the current built-in display brightness back and verifies the readback. |
| `--test-microphones` | Mutes all microphones for a moment, reads each one back and restores them. Stops if one is in use. |
| `--same-output` | Selects the current default audio output again and verifies it. |
| `--probe-listener` | Checks whether Windows toast notification enumeration succeeds. |
