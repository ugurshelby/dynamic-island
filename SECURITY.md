# Security

Please report a vulnerability through [GitHub's private form](https://github.com/ugurshelby/dynamic-island/security/advisories/new), not in a public issue. Include the Isoletta version, your system and the steps to reproduce it.

Only the latest release receives fixes.

## What Isoletta touches

- Notes and preferences stay on your computer. Isoletta has no account, server or telemetry.
- A Wi-Fi password or Bluetooth PIN you type goes to Windows. Isoletta does not write it to its own files or logs.
- **AI limits** runs the command line tools you already installed and reads the numbers they print. Isoletta does not open their credential files.
- **Check for updates** asks GitHub for the latest version number, only when you press it. The request carries the app name and nothing about you or your computer.
- `errors.log` on Windows records unexpected errors on your computer only. It can contain file paths, so read it before you attach it to a report.
- The packages have no publisher certificate. Compare your download with `SHA256SUMS.txt` on the release page.
