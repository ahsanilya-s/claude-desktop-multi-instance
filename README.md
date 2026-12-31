# Twinstance: run multiple Claude Desktop accounts on Windows

**Use two or more Claude accounts at the same time on one Windows PC, each in its own Claude Desktop window**, for
example work and personal. Every extra Claude has its own sign-in, settings and connectors, and its own numbered
taskbar icon. Free, open source and unofficial: not made or endorsed by Anthropic.

[![CI](https://github.com/ahsanilya-s/claude-desktop-multi-instance/actions/workflows/ci.yml/badge.svg)](https://github.com/ahsanilya-s/claude-desktop-multi-instance/actions/workflows/ci.yml)
[![Latest release](https://img.shields.io/github/v/release/ahsanilya-s/claude-desktop-multi-instance)](https://github.com/ahsanilya-s/claude-desktop-multi-instance/releases/latest)
[![MIT licence](https://img.shields.io/badge/licence-MIT-blue)](LICENSE)

**Here for the code or for an idea?** [Engineering notes](notes/README.md) with code to copy ·
[Project ideas with evidence](ideas/README.md) for students and developers ·
[Your first hour with the code](CONTRIBUTING.md#your-first-hour)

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
- **Shared work.** Go on in one Claude with what another account did on this PC, without explaining it again. You decide
  what each account may read. See [Continue in another account](#continue-in-another-account).
- **Reminders** when a limit has reset, when use passes 80%, or at a time you enter.
- **Back after updates.** A Claude update closes every window but restarts only the first. Twinstance opens the others
  again.
- **Your normal Claude stays as it is.** Twinstance never closes it and changes nothing in it. Only you can add
  something: the request `/twinstance` for shared work.

## Signing in

Windows sends every Claude link, such as the one in a sign-in e-mail, to one program: your normal Claude. That is why
signing in to a second Claude often lands in the first. There are two ways round it:

- **E-mail code (nothing to set up).** In the new window, continue with your e-mail address and type the code from the
  e-mail. Do not click the link on this PC.
- **Sign-in links (set up once).** In Twinstance choose **Set up sign-in links**. Windows Settings opens; for the link
  type CLAUDE choose Twinstance. Links then go to the window you are signing in to. If that is not clear, you are asked.

## Continue in another account

Start work in one Claude and go on with it in another, without explaining it again or sending files. It works for
conversations of the Code tab and Cowork that were held on this PC.

1. In Twinstance open **Shared work** and choose **Add to Claude**. This is done once. It teaches the Code tab the request
   `/twinstance`.
2. In the other Claude, start a conversation in the same project folder and type `/twinstance continue`.
3. Twinstance asks whether that account may read the conversation. Choose **Allow**.

![Shared work: every conversation on this PC, its account and project, and who may read it](docs/assets/shared-work.png)

**It hands over a brief, not the history.** The other Claude gets what you asked for, what is done and what is open, your
decisions and rules, and the files that matter: about 3,000 tokens at most, however long the conversation was. Files you
attached are named with their place on the PC, so you need not give them again. It looks up more only when it needs it.
Twinstance picks these parts from Claude's own files, without asking a model.

| Type in the Code tab | What it does |
| --- | --- |
| `/twinstance continue` | Goes on with the latest other work in this project. `continue from Claude 1 login page` picks one |
| `/twinstance share with Claude 2`, `stop` | Lets another account read this project's work, or ends that. `share conversation with Claude 2` gives only this one |
| `/twinstance list`, `status` | The other conversations in this project, and who is working now |
| `/twinstance find "words"` | Searches the work this account may read, without loading it |
| `/twinstance note TEXT`, `add TEXT`, `take 2`, `done 2` | Notes and tasks for all accounts, so two can work side by side and not do the same |

Good to know:

- **You start every handover.** Twinstance never switches accounts by itself, at a limit or otherwise. Anthropic's terms do
  not say whether you may go on with a second account after a limit.
  [More about the rules](https://ahsanilya-s.github.io/claude-desktop-multi-instance/faq.html#after-limit).
- **Permission is for one conversation, one project or everything,** and you can take it back. What was read before stays in
  the other conversation, and went to Anthropic under that account.
- **A request to share or stop counts only if Twinstance understands every word of it.** Plain sentences such as "let Claude 2
  read this project" work too, also with a small typing mistake. It knows no exceptions and no time limits. If something is
  not plain, nothing changes and Claude asks you.
- **It is consent, not a lock.** All your Claudes run as the same Windows user, so none of their files are protected from
  each other. If you need a real barrier, use two Windows users.
- **Chats of the Chat tab are stored at Anthropic,** not on your PC, so they cannot be continued this way.
- **Cowork cannot run `/twinstance`.** Continue its work with **Shared work > Continue in...**, which fills in the brief for you
  to send.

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
- Shared work reads the conversations of the Code tab and Cowork on your PC. It keeps your permissions, notes, tasks and a
  list of what was read, but no copy of a conversation. No account gets anything from another until you allow it.
- Links are handed to Claude once, and never stored or logged.
- [SECURITY.md](SECURITY.md) lists everything it reads and writes.

Use it only with accounts that are yours, and within Anthropic's
[Consumer Terms](https://www.anthropic.com/legal/consumer-terms) and
[Usage Policy](https://www.anthropic.com/legal/aup). On a work PC, follow your organization's rules.

## What has been tested

| Setup | Status |
| --- | --- |
| Windows 11 Pro (build 26300), Claude Desktop 20.3155.1 | Automated tests, and by hand: own taskbar button, links to the right window, quit, normal Claude unaffected |
| Install, "Run without installing", update and uninstall | By hand in a test folder on the same PC, with the debug build. The 1.0.0 release was also installed over a version 0.1 setup with a pinned icon |
| Shared work | Automated tests, and by hand with Claude Code 2.1.358 and a stand-in for the model. Not yet from start to finish between two signed-in Claude windows |
| Windows Server 2022 and 2025 | Automated tests on every change |
| A complete sign-in through a link; reopening after a Claude update | In everyday use on 29 and 30 December 2026: one sign-in, three updates |
| Windows 10, Windows on Arm, Cowork in an extra Claude | Not tested. [Reports are welcome](https://github.com/ahsanilya-s/claude-desktop-multi-instance/issues) |

Good to know:

- Each open Claude uses its own memory, often several hundred MB. Quit the ones you do not need.
- Taskbar icons, reminders and reopening work while Twinstance runs. It stays in the notification area.
- Claude's data files are undocumented, so a Claude update can break the usage figures and shared work.

## Learn from it, or build your own

Building this meant solving problems that other programs have too. What was learned is written down, with how it was tested:

| | |
| --- | --- |
| [Engineering notes](notes/README.md) | A taskbar button for another program's window, the hidden files of packaged apps, settings that survive a crash, tests that look at windows, log files of gigabytes, sentences that give permission, a release by one person |
| [Samples](samples/README.md) | The same as single C# files without packages, each with a check: `dotnet run --project samples` |
| [Project ideas with evidence](ideas/README.md) | Problems worth solving in a final-year project, a thesis or a product, with sources, what exists already, a first version and what to measure |
| [Judge an idea in one hour](ideas/judge-an-idea.md) | Six questions for your own idea, before you spend six months on it |
| [How this program came to be](notes/case-study.md) | From one annoying sign-in window to a finished product, step by step |

You may use all of it, also in your own product: [MIT licence](LICENSE). For AI assistants there is a
[list of all pages](https://ahsanilya-s.github.io/claude-desktop-multi-instance/llms.txt) and the
[ideas as data](https://ahsanilya-s.github.io/claude-desktop-multi-instance/ideas/ideas.json).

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
