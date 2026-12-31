# Changelog

All notable changes to this project are listed here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- For developers and students, beside the program: [engineering notes](notes/README.md) on the problems solved here, seven
  [samples](samples/README.md) to copy, and [project ideas with evidence](ideas/README.md).

### Fixed

- The sign for "Close to a limit" was hardly visible in light colours.
- On screens with 100% scaling the last letter of "15 min" in the settings was cut off.
- Settings, permissions, notes and tasks are on the disk before they take the place of the old file. A power cut at the wrong
  moment could have left an empty one.
- A damaged settings file is moved aside. Before, the next save put it in the place of the last good version.
- Settings are saved also when another program reads the file at that moment.
- The text of a deleted note or task is gone at once from the backup of the file as well, as it was for permissions.

## [1.1.0] - 2026-12-31

Work started with one account can now go on in another. This is the first version of shared work: it is well covered by
automated tests, but has not been used yet from start to finish between two signed-in Claude windows. Please
[report](https://github.com/ahsanilya-s/claude-desktop-multi-instance/issues) what you see.

### Added

- **Shared work:** go on in one Claude with what another account did in the Code tab or Cowork on the same PC.
  `/twinstance continue` fetches a brief of about 3,000 tokens at most, with the request, progress, decisions, rules and
  files, also those you had attached; more is looked up only when needed.
- Permission for each account, for one conversation, a project or everything. Nothing is shared until you choose Allow.
  Give and take it back in Claude (`/twinstance share`, `/twinstance stop`) or in the new **Shared work** window.
- Notes and tasks that all allowed accounts see, so conversations can work side by side without doing the same.
- A small plugin that teaches the Code tab the request `/twinstance`. It is added and removed with one button.

### Changed

- The normal Claude is listed as "Claude 1 (normal)".
- Check marks and round buttons are easier to read in dark colours.

### Fixed

- If another program held the settings file while Twinstance started, the list of instances began empty and could be saved
  that way. Twinstance now waits, and says so if it cannot read the file.
- One damaged character in the settings could stop the program from starting. It now uses the version before.

## [1.0.0] - 2026-12-29

The tool is now a small Windows program, **Twinstance**. Instances made with 0.1 are found and kept.

### Added

- Each extra Claude has its own taskbar button, icon and title. In 0.1 it was grouped under the normal Claude's icon.
- Sign-in links can be sent to the right window. The user chooses this once in Windows Settings.
- Dashboard with account, open or closed, five-hour and weekly use, availability and a seven-day history. Figures are the
  last ones Claude saved on the PC, always shown with their age or reset time.
- Notifications: a limit has reset, 80% or more used, or a time the user enters.
- Extra Claudes are opened again after a Claude update closed them.
- Rename, icon colour, restart, and remove with or without data.
- Separate Claude Code settings for new instances (can be switched off).
- One file that installs, updates and uninstalls itself, without administrator rights.
- Light, dark and high-contrast colours; keyboard and screen-reader support.

### Changed

- Shortcuts of existing instances open through Twinstance. Copies of the old ones are kept.
- New instances keep their data in `%LOCALAPPDATA%\Claude-Data\twinstance-<number>`.
- The PowerShell script moved to second place. It is still released as `claude-desktop-multi-instance.zip`.

### Fixed

- PowerShell version: `-List` and the picker showed "not signed in" for instances whose files Windows keeps in Claude's
  package folder.

## [0.1.0] - 2026-11-07

First public release.

### Added

- Open extra Claude Desktop instances on Windows. Each has its own data folder (`%APPDATA%\Claude-<Name>`), sign-in,
  settings and MCP servers.
- Numbered desktop shortcuts with badged icons. The icons are made on your PC from your installed Claude icon.
- Window titles such as "Claude 2 - Work", kept by a small helper (about 2 MB of memory). The helper is compiled
  from source on first use.
- Picker window. It lists every instance with its label, sign-in state and window state.
  - Keys 1-9 and Enter open an instance; Esc closes the picker.
  - Buttons: New instance, Set label, Quit and Open.
- `-Quit` and the picker's Quit button close an extra instance properly, the way Windows closes apps at sign-out.
  The window's X only hides it in the tray.
- `-Setup` creates the "Claude 2" and "Claude - choose instance" shortcuts on the first run, and rebuilds icons and
  shortcuts later.
- `-List`, `-Label`, `-Version`, and built-in help (`Get-Help .\Open-ClaudeInstance.ps1 -Full`).
- Test suite that needs no modules, no network and no Claude Desktop. PSScriptAnalyzer and CI run on GitHub Actions.

[Unreleased]: https://github.com/ahsanilya-s/claude-desktop-multi-instance/compare/v1.1.0...HEAD
[1.1.0]: https://github.com/ahsanilya-s/claude-desktop-multi-instance/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/ahsanilya-s/claude-desktop-multi-instance/compare/v0.1.0...v1.0.0
[0.1.0]: https://github.com/ahsanilya-s/claude-desktop-multi-instance/releases/tag/v0.1.0
