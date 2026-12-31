---
name: twinstance
description: Go on with work that another Claude account did on this PC, look something up in it, or share this work. Use it when the person wants to continue, pick up or hand over work from another Claude, account or instance ("continue what Claude 1 was doing"), to share or stop sharing a conversation or project with one, or to keep notes and tasks for all of them.
argument-hint: "[continue | list | share | stop | note | tasks]"
---

<request>
$ARGUMENTS
</request>

The Twinstance app on this PC answers this request. Ask it with one command and then do what its answer says.

Put the request in these words (nothing after the command name means `continue`):

- `continue [from Claude 1] [words of the title]`: go on here with work of another account in this project
- `list`, `status`: the work in this project, and who is working now
- `read CODE [turn 3 | turn 3 steps | requests | decisions | summary | files | pictures]`, `find "words"`: look something up
- `share [conversation | project | everything | CODE] [with Claude 2]`, `stop [with Claude 2]`: let another account read this work, or end that
- `note TEXT`, `notes`, `tasks`, `add TEXT`, `take 2`, `done 2 RESULT`: keep notes and tasks for all accounts

The command, with those words in place of WORDS (an apostrophe in them is `'\''` in Bash and `''` in PowerShell):

- Bash tool: `"%TWINSTANCE_BASH%" work 'WORDS'`
- PowerShell tool: `& "%TWINSTANCE%" work 'WORDS' | Out-String`

It can take up to two minutes, because Twinstance may ask the person for permission in a window of its own.
