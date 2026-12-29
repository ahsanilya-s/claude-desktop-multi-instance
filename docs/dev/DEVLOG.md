# Development log

Short record of the work on version 1.0 and why things went the way they did. Newest last.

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
