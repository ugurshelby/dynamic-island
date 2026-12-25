# Changelog

Isoletta follows [semantic versioning](https://semver.org). Each section below becomes the notes of its release.

## 1.1.0

New on Windows:

- **Shelf**: drop files on Ada and they wait there until you drag them to another folder, app or message. The originals never move.
- **Microphone**: mute or unmute it for every app from Ada or with `Ctrl+Alt+M`. Ada shows when it is off.
- **Keep screen on**: one tap in Ada or the tray menu. It turns itself off when the battery reaches 20%.
- **Audio output**: switch between speakers, headphones and displays at the top of the volume mixer.
- **Check for updates** in settings. Isoletta asks GitHub only when you press it.
- Single alerts can be dismissed from Ada, and the arrow keys move the graph.

New on macOS:

- **Keyboard shortcuts**: `⌃⌥K` opens the panel and `⌃⌥A` opens Ada.
- **Keep screen on** in the menu bar menu.

Fixed on Windows:

- The edge panel no longer opens black, with its content cut off or missing.
- The volume and brightness bars move straight to the new level. They used to jump to the end after each step.
- Ada follows the volume keys and other apps at once instead of up to a second later.
- Isoletta now runs on .NET 10, which receives security fixes until November 2028. Support for .NET 9 has ended.
- `2e+1` in the calculator is now Euler's number times two plus one. It was read as 20.
- Fractions and powers draw `Ans`, `%`, `!` and `1.2e-3` where they belong, and `Ans` keeps the right value after you change the tab or the angle unit.
- Pressing an operator after a symbolic result continues the expression instead of clearing it.
- Keyboard focus stays in Ada when its content changes. Long alerts and the timeline scroll with the wheel.
- Saved Wi-Fi networks are matched by their real name and security, not by the profile name.
- Isoletta uses about a quarter less processor time at startup, and one unexpected error no longer closes it.
- Resuming from sleep no longer announces devices that were already connected.

Fixed on macOS:

- Ada stays below the notch and a hidden menu bar, and the panel stays beside a Dock on the same edge.
- Closing the panel returns the keyboard to the app you were using.
- Isoletta stops asking a player every second after you decline access to it.

## 1.0.0

First public release for Windows and macOS.

- **Edge panel**: volume, brightness, media, focus timer, quick notes and connections open from the side of the screen.
- **Ada**: a dynamic island at the top of the screen for playback, the running timer and level changes.
- **Calculator**: scientific functions, derivatives, integrals and graphs. Windows also shows worked solutions, and roots and intersections on graphs.
- **AI limits** (Windows): the remaining 5-hour and weekly limits of Claude Code, Codex and Antigravity, with optional alerts.
- **Languages**: Turkish and English. Isoletta follows the system language, and you can change it in settings.
- **Everyday options**: start with the system, keyboard shortcuts and a tray icon on Windows, a menu bar icon on macOS.

### Install

- **Windows 10 2004 or later, x64**: extract `Isoletta-Windows-x64.zip` and open `Isoletta\Isoletta.exe`. .NET is included.
- **macOS 13 or later, Apple silicon and Intel**: open `Isoletta-macOS.dmg` and drag Isoletta to Applications.

The packages have no publisher certificate, so SmartScreen or Gatekeeper may warn on first launch. The [website](https://ugurshelby.github.io/dynamic-island/#download) shows how to open them. Compare your download with `SHA256SUMS.txt`.
