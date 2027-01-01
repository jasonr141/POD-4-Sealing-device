# POD 4- Sealing device

A small Windows privacy utility for people using Codex and Claude Code. See which optional reports you can turn off, choose the changes you want, and undo them later. No sign-in, background service or administrator rights required.

**Windows x64 · Preview 0.1.0 · Apache-2.0**

## Try it

1. Open [Releases](https://github.com/jasonr141/POD-4-Sealing-device/releases) and select the Windows x64 ZIP under Assets when available. GitHub's automatic source ZIP contains code only.
2. Compare its SHA-256 with the published checksum using PowerShell `Get-FileHash .\POD-4-Sealing-device-0.1.0-win-x64.zip`. The preview is unsigned. If you cannot verify it, build from source or wait.
3. Extract the ZIP. Run **SealingDevice.exe** as your ordinary Windows user. It scans on opening. No settings change during a scan.
4. Review **Activity & access**. Close the affected apps, including tray copies, before using **Seal selected**. Choose all desired settings together. Review the confirmation.
5. Restart the affected apps and scan again. Confirm that tools you rely on still work. Sign out and back in if an old session still has the previous environment.

## What the controls do

| Control | Change |
| --- | --- |
| Codex analytics | Sets `analytics.enabled` to false in the default user config |
| NGS Analysis Workbench | Requests that Codex disable the plugin and its three MCP servers. Leaves files intact |
| Claude Code | Sets `DISABLE_TELEMETRY` and `DISABLE_ERROR_REPORTING` to the string 1 in the user settings environment. May affect feature availability |
| NGS Sentry | Sets the user environment variable `ROSALIND_SENTRY_ENABLED` to 0. This affects every process using that switch |

“Off in settings” describes configuration only. “Available” means the utility can add an explicit opt-out. It does not establish that data was sent. Missing configs are skipped. Custom configuration roots, enterprise policy and alternate profiles may need manual review.

**Activity & access** flags the presence of a user-level OpenAI key and exact profile paths in known Claude Desktop configuration locations. Verify actual grants in Claude. It lists selected AI processes and established TCP connections visible to Windows at scan time. It cannot catch every helper, brief connection, UDP packet or server-side transfer. No firewall rules, traffic interception, credential removal or account changes are performed.

## Undo

Close affected apps and use **Unseal** under the same Windows account. The encrypted recovery file is kept at `%LOCALAPPDATA%\POD4\Recovery\last.dat`. One recovery point is supported. A successful restore removes it. Keep an independent backup before trying the preview. If a changed file no longer matches either snapshot, restoration stops to protect subsequent edits. Keep the recovery file and reconcile changes locally. Do not post it in an issue.

## Build and test

On Windows x64 with PowerShell 7 and the .NET 10 SDK, run `pwsh -File .\build.ps1` in a fresh checkout. The script restores packages, publishes a self-contained executable, runs isolated tests and produces a ZIP and checksum in `dist`. The built executable accepts `--self-test` and returns zero on success. Tests use disposable files and a simulated environment switch. They do not change your installed AI clients.

See [Privacy](PRIVACY.md), [Security](SECURITY.md), [Contributing](CONTRIBUTING.md), [Licence](LICENSE) and [Notices](NOTICE). This independent preview carries no guarantee of anonymity, complete blocking or compatibility. Use only on machines you are authorised to manage.
