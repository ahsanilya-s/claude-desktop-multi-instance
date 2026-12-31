# Troubleshooting

## Signing in

**The sign-in opened in my normal Claude.** Windows sent the link there. Use the code from the e-mail instead of the
link, or choose **Set up sign-in links** in Twinstance.

**I chose Twinstance in Windows Settings but links still open the first Claude.** Look at the button in Twinstance: it
should say "Sign-in links: on". If not, open Windows Settings > Apps > Default apps, search for `CLAUDE` under link
types, and choose Twinstance. A Claude reinstall can reset this choice.

**The browser signs me in with the wrong account.** Your browser is still signed in to the first account. Choose
another account there, or open the link in a private window.

## Windows and taskbar

**Claude 2 is under my normal Claude's icon.** Twinstance must be running; look for its icon in the notification area.
Turn on **Settings > Start Twinstance with Windows** to keep it so. If an old pinned icon does not light up, unpin it,
open Claude 2, right-click its taskbar button and pin that.

**Claude 2 shows my normal account.** That window was started without its own folder, which can happen when Claude
restarts itself after an update. Close it and open Claude 2 from Twinstance.

**Claude 2 closed by itself.** A Claude update closes every Claude. Twinstance opens the others again if it is running.

**Quit does not close it.** Claude may be asking you something; look at its window. Twinstance never forces it.

## Usage figures

**"No figure".** Claude has not saved one for this account on this PC, or your plan has no such limit. Opening
**Settings > Usage** in that Claude shows the live figure and may lead Claude to save one.

**The figure is old.** Claude saves it only now and then. Twinstance cannot ask for a new one.

**Two Claudes show the same figure.** They are signed in to the same account and share one limit.

## Shared work

**Claude does not know `/twinstance`.** Open **Shared work** in Twinstance; the button on the right should say "In Claude:
on". A conversation that was already open learns the request when you open it again. It works in the Code tab, not in
Cowork or Chat.

**"No other conversation was found".** Both conversations must be about the same folder or git repository. Start the new one
in that folder, or name the other one: `/twinstance continue from Claude 1 login page`. Chats of the Chat tab are stored at
Anthropic, not on your PC.

**Nothing happens after `/twinstance continue`.** Look for a Twinstance window that asks for permission. It can be behind
another window. The request waits a few minutes; if you allow it later, run the request again.

**"Nothing was changed: …".** Twinstance did not understand every word of a request to share or stop. A permission is for one
account at a time and has no exceptions, conditions or time limits. Say `share with Claude 2`, `share conversation with Claude
2` or `stop with Claude 2`, or use the **Shared work** window.

**"Twinstance cannot read its settings", or its permissions.** Another program holds the file, often a virus scanner or a
backup. Nothing is lost. Try again in a moment.

**The panel in Claude says "Twinstance is closed".** What it shows can be old. Choose **Open it** there.

**"Its text is no longer on this PC".** Claude deletes old conversation files after a while. The entry in the list stays.

**A conversation shows "(title not shown)", a note or task "(text not shown)".** It belongs to an account that is not signed in
to any Claude here now.

**"Note 2 belongs to Claude 1".** In Claude, an account can remove only its own notes. You can remove any of them in **Shared
work**.

**Two Claudes changed the same file.** Permission does not lock files. Let each one take its own task (`/twinstance tasks`),
or let one work in a separate copy (a git worktree).

## Upgrading from version 0.1

Install Twinstance and open it. Instances made by the PowerShell version appear with their names. Their data stays
where it is, so you stay signed in. Their taskbar, desktop and Start menu shortcuts are changed to open through
Twinstance; copies of the old ones are in `%LOCALAPPDATA%\Twinstance\backup`. You can then delete the shortcut
"Claude - choose instance" and the folder `%USERPROFILE%\ClaudeInstances`.

## Still shared by all Claudes

Windows or Claude allow only one of each per user: the Quick Entry shortcut, Claude's own "open at login" setting, the
Claude in Chrome connection, and the name on Claude's notifications.

## Where things are

| What | Where |
| --- | --- |
| The program | `%LOCALAPPDATA%\Programs\Twinstance` |
| Settings, icons, log | `%LOCALAPPDATA%\Twinstance` |
| Permissions, notes, tasks and what was read | `%LOCALAPPDATA%\Twinstance\work\shared.json` |
| The request `/twinstance`, if added | `%USERPROFILE%\.claude\skills\twinstance`, and the same in the separate folders below |
| Data of a new Claude 2 | `%LOCALAPPDATA%\Claude-Data\twinstance-2` |
| Its Claude Code settings, if separate | `%USERPROFILE%\.claude-twinstance-2` |
| Data of one made by version 0.1 | `%APPDATA%\Claude-Instance2`, or the same name inside Claude's package folder |

A note Claude leaves in `Claude-Data` says that folder may be deleted once Claude is uninstalled. That also deletes the
data of your extra Claudes.

## Command line

`Twinstance.exe` is in `%LOCALAPPDATA%\Programs\Twinstance`.

| Command | What it does |
| --- | --- |
| `Twinstance.exe` | Opens the dashboard |
| `Twinstance.exe open 2` | Opens Claude 2, or brings it forward |
| `Twinstance.exe quit 2` | Quits Claude 2 |
| `Twinstance.exe work list` | What `/twinstance list` does; run it from the Code tab. `work help` shows the rest |
| `Twinstance.exe --tray` | Starts in the notification area |
| `Twinstance.exe exit` | Closes Twinstance. Open Claudes stay open |
| `Twinstance.exe install --quiet` | Installs or updates without questions |
| `Twinstance.exe uninstall --quiet` | Uninstalls without questions |

## Uninstall

1. If you also want to delete the data of an extra Claude: open its **...** menu, choose **Remove**, and tick **Also
   delete its data**.
2. Windows Settings > Apps > Installed apps > Twinstance > Uninstall.

Your normal Claude and all chats in your accounts stay.

## Reporting a problem

Open an [issue](https://github.com/ahsanilya-s/claude-desktop-multi-instance/issues/new/choose) and attach the log
(**Help and about > Open log**). Links and e-mail addresses are masked in it; check it before you post.
