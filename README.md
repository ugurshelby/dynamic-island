<p align="center"><img src="docs/images/icon.svg" width="88" height="88" alt=""></p>
<h1 align="center">Isoletta</h1>
<p align="center">
  A control panel on the edge of your screen and a small live island at the top.<br>
  For Windows and macOS. Free, open source, no account.
</p>
<p align="center">
  <a href="https://github.com/ugurshelby/dynamic-island/releases/latest/download/Isoletta-Windows-x64.zip"><b>Download for Windows</b></a> ·
  <a href="https://github.com/ugurshelby/dynamic-island/releases/latest/download/Isoletta-macOS.dmg"><b>Download for macOS</b></a> ·
  <a href="https://ugurshelby.github.io/dynamic-island/">Website</a> ·
  <a href="README.tr.md">Türkçe</a>
</p>
<p align="center">
  <a href="https://github.com/ugurshelby/dynamic-island/actions/workflows/build.yml"><img src="https://github.com/ugurshelby/dynamic-island/actions/workflows/build.yml/badge.svg" alt="Build status"></a>
  <a href="https://github.com/ugurshelby/dynamic-island/releases/latest"><img src="https://img.shields.io/github/v/release/ugurshelby/dynamic-island?label=release" alt="Latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="MIT license"></a>
</p>

![The Isoletta panel open at the left edge of a desktop, with volume, brightness, focus and media controls](docs/images/readme/en/hero.webp)

The panel waits at the edge of the screen as a thin handle. Move the pointer to it and the panel opens; move away and it closes. *Isoletta* is Italian for *little island*, and *Ada* is Turkish for *island*. Ada stays at the top centre and shows what is running now: a song, a timer, a volume change.

## What it does

**Ada follows what is running.** Pause a song, drag its timeline or check the time left in a focus session without switching windows.

![Ada showing a song, a focus timer, a volume change and a calendar notification](docs/images/readme/en/ada.webp)

**The calculator shows its work.** Type `x^3+sin(x)` to get the derivative, read each step, then plot it next to another function and list the roots and intersections.

![The calculator with a derivative, its worked steps and two functions on one graph](docs/images/readme/en/calculator.webp)

**AI limits at a glance.** If you use Claude Code, Codex or Antigravity on Windows, Isoletta shows how much of the 5-hour and weekly limits is left and when they reset. It asks the tools you already installed and does not open their credential files.

![Remaining 5-hour and weekly limits for Claude, Codex and Antigravity](docs/images/readme/en/limits.webp)

**Ada holds things for you.** On Windows, drop files on Ada, open the folder or message you need, and drag them out again. Mute every active microphone in Windows or keep the screen on from the same place.

Quick notes, a focus timer, volume per app, audio output, Wi-Fi and Bluetooth lists, and screenshots are in the same panel.

## Windows and macOS

| | Windows | macOS |
| --- | --- | --- |
| Edge panel, Ada, focus timer, notes, volume | Yes | Yes |
| Languages | Turkish, English | Turkish, English |
| Media | Any player that reports to Windows, including browsers | Music and Spotify, optional |
| Screen | Brightness of built-in displays | Dimming filter |
| Connections | Find, join and pair over Wi-Fi and Bluetooth | Wi-Fi status |
| Calculator | Worked solutions, up to four functions, roots and intersections | Numeric derivative and integral, one graph |
| Keep the screen on | Yes | Yes |
| AI limits, volume per app, notifications in Ada | Yes | No |
| File shelf, microphone switch, audio output | Yes | No |
| Opens from | Pointer, tray icon, Ctrl+Alt+K and Ctrl+Alt+A | Pointer, menu bar icon, ⌃⌥K and ⌃⌥A |

What your device offers can differ by hardware and permissions. The [Windows guide](windows/README.md) covers every control.

## Install

**Windows 10 2004 or later, x64.** Extract the whole ZIP to a folder that can stay, such as `%LOCALAPPDATA%\Programs`, and open `Isoletta\Isoletta.exe`. .NET is included. [Update, check and remove](windows/README.md#install-update-and-remove)

**macOS 13 or later, Apple silicon and Intel.** Open the DMG, drag Isoletta to Applications and start it from there.

The packages have no paid publisher certificate, so the first launch may show a warning:

- **SmartScreen:** choose *More info*, then *Run anyway*.
- **Gatekeeper:** try to open Isoletta once, then go to *System Settings → Privacy & Security* and choose *Open Anyway*. [Apple's guide](https://support.apple.com/102445)

Each [release](https://github.com/ugurshelby/dynamic-island/releases/latest) includes `SHA256SUMS.txt`, so you can check your download. You can also [build it yourself](CONTRIBUTING.md#build-and-check).

## Privacy

Isoletta has no server and no telemetry. It looks for a new version only when you press *Check for updates*. Notes and preferences stay on your computer: in `%LOCALAPPDATA%\Isoletta` on Windows and in the app's preferences on macOS. More in [SECURITY.md](SECURITY.md).

## Contributing

Reports and pull requests are welcome in English or Turkish. Start with [CONTRIBUTING.md](CONTRIBUTING.md). Changes are listed in [CHANGELOG.md](CHANGELOG.md).

## License

[MIT](LICENSE). Third-party notices for Fluent UI System Icons and NAudio are in [windows/NOTICE.txt](windows/NOTICE.txt). Isoletta is independent and not affiliated with Apple, Microsoft, Anthropic, OpenAI or Google.
