# Development log

Short record of the work and why things went the way they did. Newest last.

**29 December 2026**

- **Audit of v0.1.** Test suite: 30 of 30 passed, yet three real faults were found by watching it run: windows grouped under
  the original's taskbar icon, sign-in links going to the original, and "signed in" always No (Windows redirects a packaged
  app's AppData files). See the table in ARCHITECTURE.md.
- **Research** by five agents: Claude's official help pages and terms, Windows shell and default-app documentation, other
  open-source tools, installers and signing, search wording. Outcome: read only local files, no usage endpoint, no tokens.
- **Experiments** with throwaway Claude copies: taskbar separation through window properties works from another process; a
  link placed after `--user-data-dir` reaches that instance; the end-of-session messages close an instance in about a second.
- **Program written** in C#/WPF. A rewrite of the script was needed because a hidden script cannot stay resident, own a tray
  icon, answer links and label windows. The script stays available and got the sign-in fix.
- **First test run: 38 of 40.** One real fault (an empty path crashed the check that guards deletion), one wrong test.
- **Looking at rendered screens** found dark text on blue buttons, a light scroll bar in dark mode, shifted column headings and
  cut-off reset times. All fixed.
- **Four independent reviews** (correctness, security, usability, rules) found more than 20 serious or medium faults that
  42 passing tests had missed. The worst: "Run without installing" crashed in release builds, a link could go to an instance that had already
  signed in, removed 0.1 instances came back, and deleting data failed on paths over 260 characters. All fixed; most got a test.
- **Install test**: the first run stalled because the test script waited for the installed app itself. Fixed in the script.
- **First GitHub run: 47 of 48.** The dashboard test assumed Claude Desktop is installed, and the servers do not have it. The test
  now brings its own stand-in. The program was right.
- **Live test**: see TEST-RESULTS.md. The second process seen for about five seconds after "open again" is Claude's own
  hand-over to the running copy, not a second window.

**30 December 2026: shared work**

- **Asked for:** go on with one account's work in another, without explaining it again, with few tokens and with permission.
- **Rules first.** Anthropic's terms neither allow nor forbid going on with a second account after a limit. Decision: the
  person starts every handover, and nothing is tied to a limit.
- **Looked at the files.** The record of each conversation lies below its account and organisation. So permission belongs to
  the account, not to the window: people sign out and in again, and one window can hold the work of several accounts.
- **Brief by rules, not by a model.** An account at its limit could not summarise its own work, and a summary costs tokens.
- **Plugin.** Its module passes the person's words over standard input, so no shell reads them. The command for Claude
  versions without modules broke on an apostrophe; its instructions now say how to quote one.
- **29 tests found two real faults:** an answer was lost when a background job reported after it, and "page 2 of the requests"
  gave request 2.
- **Looking at the screens** found white round buttons in dark mode, Enter deleting a note, a right click that acted on the
  line chosen before, and titles of other people's conversations in plain sight.
- **Trials with a fresh Claude** that got only the brief: it finished a half-done task in one go. In the second trial it knew
  the state of a very long conversation, but could not tell that Claude's own summary was older than the brief. The brief
  now says so.
- **An independent review found 12 faults that 84 passing tests had missed.** The worst: a conversation without a folder could
  be shared as "everything", an everyday word such as "work" was taken for the name of an account, and an answer was called
  the end while tests still ran in the background. Each now has a test. Writing those found one more, and comparing the
  brief with what happened next in real conversations another: a turn can end without a word.
- **A trial showed a gap:** asked to go on with stopped work, a new Claude wanted to know how it had been done, and that could
  not be looked up. Now it can, step by step with the commands.
- **A second independent review proved 12 more faults,** each with a made-up conversation. The worst: "continue" after a limit hid
  what the person really wanted, "share with everyone except Claude 2" shared with everyone, and a list of permissions that
  another program held for a moment counted as empty and was written over. The last one also exists for the settings of 1.0.0.
- **Reading sentences was built anew.** Looking for known words in them could not be made safe. A sentence about sharing now has
  to be understood to its last word, else nothing changes and Claude asks.
- **Random checks found what lists of examples had not.** Sentences: "revoke the salaries for the second Claude" ended sharing
  for all. Conversations, next to a simple model of what the person wants: "continue" typed twice counted as one line written
  twice, and work cut short because the app was closed was called finished after a small question. Sharing by three accounts,
  next to a model of who may read what: no difference in 2,250 steps.

**31 December 2026: shared work, checked further**

- **A third independent review proved 12 more faults.** The worst: "yes" was tied to an older request and not to what Claude had
  just offered, of two requests cut by limits the first was given up, an order under a very long paste was lost, and the
  second look left out decisions. Each has a test now.
- **Typing mistakes.** With one or two random slips, 71 of 2,100 sentences led to a question about something else. Now a slip is
  mended only if the words are not plain as they are: 13 of 3,000.
- **Counting instead of guessing.** Counts on the 131 real conversations of the test PC (no text was looked at) showed that most
  attachments are Claude's own reading and not files the person gave, that a message can come in while Claude works without a
  sign of it, and that the newest decisions were left out where there were many.
- **The random conversations had been too short and had no standing rules.** With long texts and rules they found that the last
  rule of a list was always dropped, that a rule at the end of a shortened request was lost, and that one kind of request was
  told nowhere.
- **Testing the tests.** About 50 deliberate faults, one at a time, showed what no test would have noticed: 13 have a test now.
  They also led to a real fault: rules beyond the eighth, search results beyond the twelfth and tasks beyond the thirtieth
  were left out without a word. Every shortened list says so now. The made-up conversations, permissions and sentences became
  part of the tests.
- **Two tests passed here and failed on GitHub's small machines.** One kept the threads busy that had to answer it. The other
  showed a real fault: that clock ticks only every 16 ms, and two tasks written within one tick stood in the wrong order in the
  window. Such ties are part of the tests now, and all tests also pass with seven copies on two processors.

**31 December 2026: the repository as a resource**

- **Who it is for.** The front page answered one question: how to use two accounts. Others could use what was learned on the way,
  and found nothing about it. So there are now notes, samples and project ideas, and the front page names them in one line, below the
  program.
- **The code first.** It had grown into long lines with several steps in each. A tool of our own unfolded them, one step to a line:
  10,305 lines became 24,620, and the release build before and after is the same byte for byte. Then the largest files were split by
  topic, and shared work got its own folder. [How it was shown](../../notes/reformat-without-changing.md).
- **Writing about it found faults in it.** The note on settings files says "onto the disk before the swap" and "move a damaged file
  aside". Twinstance did neither. The note on window tests describes two checks for cut-off and faint texts that only its sample had. Added to
  the tests, they found a warning sign with a contrast of 1.8 to 1.
- **The first drafts said too much.** "Every AI tool asks", "universities want", "nobody answers this": sentences without a source
  were cut or got one. Searches before writing ruled out seven ideas that others have already built; they are listed too.
- **One source for each text.** Notes and ideas are Markdown files that read well on GitHub. A script makes the web pages, the
  lists, the sitemap and the list for AI assistants from them, and stops at links to files that do not exist. CI checks that
  they are up to date.
- **Then two reviewers tried to prove it wrong.** Both were AI agents that had not written a word of it. In the notes and samples they
  found 23 faults. The worst: an instruction that would have deleted the entries of all programs in Windows' list of default apps,
  a settings file that was not saved while another program was reading it, and a test whose names were too tame to show a fault that was
  there. Two were in Twinstance itself: the settings were not saved in that moment either, and the text of a deleted note stayed in
  the backup. In the ideas, eight sentences about what exists were wrong, because tools had appeared in the same month, and about
  twenty citations said more than their source. Each point was checked again at its source before it was changed.
- **Then GitHub's servers said no.** Every test passed here, at 150% scaling, and two failed there, at 100%. The new check for cut-off
  texts measured a copy of each text, and the copy lacked one setting: a false alarm. Looking into it showed what nobody had noticed, the
  two reviewers included: texts with a bold word and buttons with an access key were not looked at, because WPF says that they are empty.
  With both mended, one real fault was left: at 100% the last letter of "15 min" in the settings was cut off. The check has a test of its
  own now, with a window full of known faults.
- **What to do next time:** search twice, the second time sorted by last update; open the paper and not only its summary; let somebody
  else try to break every sample before it is called one; test the check before you trust it.
- **Not done:** no promise about places in searches or answers of assistants. Nobody can give one, and no measurement was found
  that `llms.txt` changes anything. It is there because it costs nothing.
