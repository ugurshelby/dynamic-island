# Security

Please report a vulnerability through [GitHub's private form](https://github.com/ugurshelby/dynamic-island/security/advisories/new), not in a public issue. Include the Marelo version, your system and the steps to reproduce it.

Only the latest release receives fixes.

## What Marelo touches

- Notes and preferences stay on your computer. Marelo has no account, server or telemetry.
- A Wi-Fi password or Bluetooth PIN you type goes to Windows. Marelo does not write it to its own files or logs.
- **AI limits** runs the command line tools you already installed and reads the numbers they print. Marelo does not open their credential files.
- The packages have no publisher certificate. Compare your download with `SHA256SUMS.txt` on the release page.
