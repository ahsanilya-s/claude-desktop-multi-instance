# The PowerShell version

The original single-script tool. It still works, and each release includes it as `claude-desktop-multi-instance.zip`.
It has no usage dashboard, no separate taskbar button and no sign-in link routing; [Twinstance](../README.md) has.
Both can look after the same instances.

## Quick start

You need Windows 10 or 11, with [Claude Desktop](https://claude.ai/download) installed for your Windows account.
Open **PowerShell** (no admin needed) and paste:

```powershell
$dir = "$env:USERPROFILE\ClaudeInstances"
$zip = "$env:TEMP\claude-desktop-multi-instance.zip"
Invoke-WebRequest -UseBasicParsing https://github.com/ahsanilya-s/claude-desktop-multi-instance/releases/latest/download/claude-desktop-multi-instance.zip -OutFile $zip
Expand-Archive $zip $dir -Force
Unblock-File "$dir\Open-ClaudeInstance.ps1"
powershell -NoProfile -ExecutionPolicy Bypass -File "$dir\Open-ClaudeInstance.ps1" -Setup
```

You should see:

```text
Desktop shortcuts ready: Claude 2, Claude - choose instance.
```

Then:

1. Double-click **Claude 2** on your desktop. A second Claude window opens.
2. **Sign in with your email address**, and type the code from the email into the Claude 2 window. If the first
   sign-in button opens your web browser, pick the email option instead; it may be under "Sign in another way".
   Google and browser sign-in hand the result back to your normal Claude, which is a
   [known Claude Desktop limitation](https://github.com/anthropics/claude-code/issues/98549).
3. Open **Claude - choose instance** on your desktop whenever you want the list of all your instances.

If you would rather look first, download the zip from the
[latest release](https://github.com/ahsanilya-s/claude-desktop-multi-instance/releases/latest). You can check it
against `SHA256SUMS.txt` and read the script, which is a single file. Then run only the last line above. To
**update**, paste the same commands again: your instances, labels and sign-ins are kept.


## Everyday use

| To | Do this |
| --- | --- |
| Open Claude 2 | Double-click **Claude 2** on the desktop |
| See all instances | Double-click **Claude - choose instance**, then press the instance's number |
| Add Claude 3, 4, … | Picker → **New instance** |
| Name an instance | Picker → **Set label**. The shortcut and window title change within seconds |
| Close an instance completely | Picker → select it → **Quit** |
| Open your normal Claude | From the Start menu as usual, or picker → Claude 1 |

Picker keys:

- **1-9** open that number.
- **Enter** opens the selected row.
- **Esc** closes the picker.

### Command line

Every command starts with
`powershell -NoProfile -ExecutionPolicy Bypass -File "$env:USERPROFILE\ClaudeInstances\Open-ClaudeInstance.ps1"`,
followed by one of these options:

| Options | What it does |
| --- | --- |
| *(none)* or `-Name Instance2` | Opens Claude 2, and creates it on first use |
| `-Name Instance3` | Opens Claude 3. Any name of letters, digits and dashes works, for example `-Name Work` |
| `-Name Instance2 -Label Work` | Sets the label without opening it. To remove a label, clear it with **Set label** in the picker |
| `-Name Instance2 -Quit` | Quits Claude 2 properly. Never touches your normal Claude |
| `-Picker` | Shows the picker |
| `-List` | Prints every instance with its sign-in state, window state and data folder |
| `-Setup` | Rebuilds the icons and desktop shortcuts. Run it again after moving the folder |
| `-Version` | Prints the version |

Built-in help: `Get-Help "$env:USERPROFILE\ClaudeInstances\Open-ClaudeInstance.ps1" -Full`

Example `-List` output:

```text
No Name            Label SignedIn  Open Folder
-- ----            ----- --------  ---- ------
 1 (normal Claude) Main      True  True C:\Users\you\AppData\Local\Claude-Data\claude_pzs8sxrjxfjjc
 2 Instance2       Work      True False C:\Users\you\AppData\Roaming\Claude-Instance2
```


## How it works

Claude Desktop is an Electron app. Electron and Chromium accept a `--user-data-dir` switch, and the app's "only one
copy at a time" lock belongs to that data folder. A copy started with a different folder therefore runs alongside
your normal Claude. The script:

1. Finds the installed Claude Desktop: the current MSIX version from claude.ai or the Microsoft Store, or the older
   per-user installer.
2. Starts it with `--user-data-dir="%APPDATA%\Claude-<Name>"`.
3. Waits for the window, then starts a tiny title helper. The helper renames "Claude" to "Claude 2 - Work" and exits
   when that instance exits.
4. Makes desktop shortcuts that run the script hidden with Windows PowerShell.

| Where | What it writes |
| --- | --- |
| The folder you installed to | `instances.json` (numbers and labels), `icons\`, `titles\`, `claude-256.png` (a copy of your installed Claude icon) and `bin\ClaudeTitleKeeper-v1.exe`. The helper exe is compiled on your PC from C# source inside the script |
| `%APPDATA%\Claude-<Name>` | The instance's own Claude data: sign-in, settings, MCP configuration, cache |
| `%LOCALAPPDATA%\Claude-<Name>\logs` | Claude's own logs for that instance |
| Desktop | One `Claude N - Label.lnk` per instance, plus `Claude - choose instance.lnk` |

The tool makes no network requests and needs no admin rights. [SECURITY.md](../SECURITY.md) lists exactly what it reads
and writes.


## Limitations

- **It is unofficial.** A Claude Desktop update can change how the app starts. One 2026 Microsoft Store build
  ignored `--user-data-dir` ([#103068](https://github.com/anthropics/claude-code/issues/103068)); the current
  version works again. If an update breaks this tool, please open an issue.
- **Sign-in in extra instances needs an email code.** Google and browser sign-in finish in your normal Claude
  ([#98549](https://github.com/anthropics/claude-code/issues/98549)).
- **Self-updates can restart an instance as your normal profile.** This has been reported when Claude restarts itself
  after an update ([#104138](https://github.com/anthropics/claude-code/issues/104138)). If Claude 2 suddenly shows your
  main account, close that window and open Claude 2 from its shortcut.
- **Memory.** Each open instance is a full Claude Desktop, around 1 GB on the maintainer's PC. Quit instances you are
  not using; the X only hides them.
- **Taskbar.** Unless Twinstance is running, extra instances keep Claude's normal taskbar icon and may be grouped with it. The number shows in the
  window title and on the desktop shortcut.
- **The "Signed in" column is a best guess** from the instance's settings file.
- **Work PCs.** If your organization manages Claude Desktop on your PC, for example by blocking personal accounts,
  follow its rules.
- **Moving the folder** breaks the shortcuts until you run `-Setup` again.


## Troubleshooting

- **Claude 2 opened with my normal account.** It was started without its own data folder, for example after an
  automatic update. Close it, then open Claude 2 from its shortcut.
- **Claude 2 shows a blank white window.** Quit it in the picker and open it again. On the maintainer's PC this
  happened after Claude 2 had been hidden in the tray for a long time while memory was low.
- **The window title stays "Claude".** The helper starts as soon as the window exists, which can take up to 30 seconds.
  Check that `bin\ClaudeTitleKeeper-v1.exe` exists and that antivirus did not block it. It is compiled on your PC, so
  it is unsigned.
- **"Claude Desktop is not installed for this Windows account."** Install Claude Desktop from
  [claude.ai/download](https://claude.ai/download) while signed in to Windows as yourself.
- **"Running scripts is disabled on this system."** Use the full `powershell -NoProfile -ExecutionPolicy Bypass
  -File …` command, or the shortcuts. This allows this one script without changing your system policy.
- **The download fails with "Could not create SSL/TLS secure channel"** (older Windows 10). Run
  `[Net.ServicePointManager]::SecurityProtocol = 'Tls12'` first.

There are more answers on the [FAQ and troubleshooting page](https://ahsanilya-s.github.io/claude-desktop-multi-instance/faq.html).


## Remove an instance or uninstall

1. Quit the instance in the picker and delete its desktop shortcut.
2. Delete its data: `%APPDATA%\Claude-<Name>` and `%LOCALAPPDATA%\Claude-<Name>`. On current Claude versions the data is
   inside `%LOCALAPPDATA%\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\Claude-<Name>`. You are then signed out there; your
   chats stay in your account.
3. Remove its entry from `instances.json`, or delete the folder `%USERPROFILE%\ClaudeInstances` to uninstall the tool.
