# Twinstance: run multiple Claude Desktop accounts on Windows

**Use two or more Claude accounts at the same time on one Windows PC, each in its own Claude Desktop window**, for
example work and personal. Every extra Claude has its own sign-in, settings and connectors, and its own numbered
taskbar icon. Free, open source and unofficial: not made or endorsed by Anthropic.

[![CI](https://github.com/ahsanilya-s/claude-desktop-multi-instance/actions/workflows/ci.yml/badge.svg)](https://github.com/ahsanilya-s/claude-desktop-multi-instance/actions/workflows/ci.yml)
[![Latest release](https://img.shields.io/github/v/release/ahsanilya-s/claude-desktop-multi-instance)](https://github.com/ahsanilya-s/claude-desktop-multi-instance/releases/latest)
[![MIT licence](https://img.shields.io/badge/licence-MIT-blue)](LICENSE)

![The Twinstance dashboard: four Claudes with their e-mail address, five-hour and weekly use, status and an Open button](docs/assets/dashboard.png)

## Install

1. Download **`Twinstance.exe`** from the
   [latest release](https://github.com/ahsanilya-s/claude-desktop-multi-instance/releases/latest) and open it.
2. Choose **Install**. It installs for you only and needs no administrator rights.
3. Choose **Set up Claude 2**. A second Claude opens; sign in there with your other account.

You need Windows 10 or 11 and [Claude Desktop](https://claude.com/download).

> The program is not code-signed yet, so Windows may say "Windows protected your PC". Compare the file with
> `SHA256SUMS.txt` from the release, or [build it yourself](CONTRIBUTING.md#development-setup), then choose
> **More info** and **Run anyway**.

Already using the PowerShell version? Your instances, names and sign-ins are found and kept. See
[Upgrading](docs/TROUBLESHOOTING.md#upgrading-from-version-01).

## What you get

- **Real separation.** Each Claude is the official app you installed, with its own data folder: sign-in, settings,
  connectors (MCP servers) and cache.
- **Its own taskbar button.** "Claude 2 - Work" does not hide under your normal Claude's icon. You can pin it.
- **Sign-in links that reach the right window.** See [Signing in](#signing-in).
- **A dashboard.** Which account is where, what is open, and how much of the five-hour and weekly limits was used.
- **Reminders** when a limit has reset, when use passes 80%, or at a time you enter.
- **Back after updates.** A Claude update closes every window but restarts only the first. Twinstance opens the others
  again.
- **Your normal Claude stays as it is.** Twinstance never changes or closes it.

## Signing in

Windows sends every Claude link, such as the one in a sign-in e-mail, to one program: your normal Claude. That is why
signing in to a second Claude often lands in the first. There are two ways round it:

- **E-mail code (nothing to set up).** In the new window, continue with your e-mail address and type the code from the
  e-mail. Do not click the link on this PC.
- **Sign-in links (set up once).** In Twinstance choose **Set up sign-in links**. Windows Settings opens; for the link
  type CLAUDE choose Twinstance. Links then go to the window you are signing in to. If that is not clear, you are asked.

## About the usage figures

**They are the last figures Claude saved on your PC, not live ones.** Twinstance always shows how old a figure is or
when the limit resets, and shows "No figure" when there is none.

| Shown | Where it comes from |
| --- | --- |
| Percentage used | A small history file Claude Desktop writes now and then |
| "resets 14:30" | Exact: Claude itself gave this time when a limit was reached |
| "resets by 14:30" | The latest possible time: five hours after the reading. The real time can be earlier |

The live figure is in Claude under **Settings > Usage**. Reset times differ per account. Two windows on the same
account share one limit, and Twinstance does not raise or get around any limit.

## Privacy and safety

- It makes no network connections and has no telemetry.
- It checks whether a sign-in is stored, but never uses, copies or sends it. It does not read passwords or cookies.
- To find reset times it searches recent Claude Code session files on your PC for Claude's own limit messages, and keeps
  nothing else from them. Your accounts' e-mail addresses are kept in its own settings on this PC.
- Links are handed to Claude once, and never stored or logged.
- [SECURITY.md](SECURITY.md) lists everything it reads and writes.

Use it only with accounts that are yours, and within Anthropic's
[Consumer Terms](https://www.anthropic.com/legal/consumer-terms) and
[Usage Policy](https://www.anthropic.com/legal/aup). On a work PC, follow your organization's rules.

## What has been tested

| Setup | Status |
| --- | --- |
| Windows 11 Pro (build 26300), Claude Desktop 20.3155.1 | Automated tests, and by hand: own taskbar button, links to the right window, quit, normal Claude unaffected |
| Install, "Run without installing", update and uninstall | By hand in a test folder on the same PC, with the debug build |
| Windows Server 2022 and 2025 | Automated tests on every change |
| A complete browser sign-in through sign-in links; reopening after a real update | Built and tested in parts, not yet from start to finish |
| Windows 10, Windows on Arm, Cowork in an extra Claude | Not tested. [Reports are welcome](https://github.com/ahsanilya-s/claude-desktop-multi-instance/issues) |

Good to know:

- Each open Claude uses its own memory, often several hundred MB. Quit the ones you do not need.
- Taskbar icons, reminders and reopening work while Twinstance runs. It stays in the notification area.
- Claude's data files are undocumented, so a Claude update can break the usage figures.

## Help

- [Troubleshooting](docs/TROUBLESHOOTING.md) and [FAQ](https://ahsanilya-s.github.io/claude-desktop-multi-instance/faq.html)
- [Command line](docs/TROUBLESHOOTING.md#command-line), [uninstall](docs/TROUBLESHOOTING.md#uninstall)
- [Comparison with other ways](https://ahsanilya-s.github.io/claude-desktop-multi-instance/compare.html), such as a second
  Windows user or a browser profile
- [Contributing](CONTRIBUTING.md), [how it is built](docs/dev/ARCHITECTURE.md), [changes](CHANGELOG.md)

Prefer one readable script to a program? The [PowerShell version](docs/POWERSHELL.md) is still included in each release.

Made by [Ahsan Ilyas](https://github.com/ahsanilya-s), software engineer, open to remote work:
[ahsanilyas.me](https://ahsanilyas.me) · [LinkedIn](https://www.linkedin.com/in/sheikhahsanilyas)

MIT licence. Claude is a trademark of Anthropic; this project is not affiliated with Anthropic.
