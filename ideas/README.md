# Final-year software project ideas, each with evidence

Ideas for a final-year project, a thesis or a first product. They came out of building and testing a real Windows program. Each one names a
problem that people have, sources you can open, what exists already, a first version, questions to answer with numbers, and code to start
from.

| | |
| --- | --- |
| Updated | 31 December 2026 |

<!-- list -->
| Project idea | What you build | Kind | You need | Level |
| --- | --- | --- | --- | --- |
| [The right window for a link, for every app](link-picker.md) | A small program that sends each link to the right one of several windows or accounts | Tool for people | C#, C++ or Rust, Windows | Final-year project, own product |
| [A crash test for settings files](settings-crash-test.md) | A bench that breaks settings files at every point, and a table of who loses data | Developer tool, measurement | C#, C++, Rust or Python, Windows | Final-year project |
| [A check that says "this change is layout only"](layout-only-check.md) | A pull request check that says what is only moved or wrapped, and shows the rest | Developer tool | One language and its parser, for example C# and Roslyn | Final-year project |
| [A statement on AI use, made from your own logs](ai-use-statement.md) | A first draft of the statement, made from the logs on the PC, for the student to correct | Tool for people | Any language that reads JSON and text files | Final-year project |
| [A project logbook that writes its own first draft](project-logbook.md) | A weekly page from commits and files, with the two questions only you can answer | Tool for people | Git and any language | Final-year project |
| [Claims in documents that check themselves](claim-checker.md) | A build step that warns when a sentence in a document is no longer true | Developer tool | Any language, HTTP, some text comparison | Final-year project, open source |
| [Every screen of a desktop program, in a picture, for each change](screen-catalogue.md) | A library that draws all windows in every state off-screen, and says which ones have no picture | Developer tool | C# with WPF, WinForms, WinUI or Avalonia, GitHub Actions | Final-year project, open source |
| [A checker for Urdu and other right-to-left text in user interfaces](nastaliq-check.md) | A tool that puts real Urdu text into a page and reports what is cut off | Developer tool | JavaScript or C#, and somebody who reads Urdu | Final-year project |
| ["Where did this app put my files?" for packaged Windows apps](packaged-app-finder.md) | A window that shows where a packaged app keeps its files, and saves a copy of them | Tool for people | C#, C++ or Rust, Windows | Own product, final-year project |
| [What does this installer leave behind? A public list for each release](install-footprint.md) | A public list of what popular programs leave on a PC after removal | Data, developer tool | PowerShell or C#, and Windows Sandbox (not in Windows Home) or a virtual machine | Final-year project |
| [A watcher for file formats that nobody documents](format-watcher.md) | A public history of the shapes of files that other tools depend on | Developer tool, data | JSON in any language, CI for the runs | Final-year project, master's thesis |
| [Permission in plain words, with a read-back that people check](permission-sentences.md) | A reader for sentences about access, and a test of which read-back people check | Research with a prototype | Any language, 20 to 30 people for a study; a language model is optional | Master's thesis, final-year project |
| [Do people understand what they allow? A test bench for permission windows](permission-windows.md) | A page that shows permission windows during a task and measures what was understood | Research with a prototype | A web page, simple statistics, 30 or more people | Final-year project |
| [Handing work to another AI: briefs by rules against briefs by a model](handover-briefs.md) | An experiment: the same half-done tasks, handed over in five ways | Research, measurement | Any language, statistics, some money for model calls or a local model | Master's thesis, research |
| [How long until an AI assistant answers a new fact correctly?](ai-answer-delay.md) | Public data on when new facts are answered, and whether they are answered right | Research, data | Any language, a website, access to 3 to 5 assistants | Final-year project, master's thesis |
| [`try` for Windows: see what a command would change before it does](try-for-windows.md) | A command that runs another one in a copy, shows what it would change, and warns about changes elsewhere | Developer tool, systems | C#, C++, Rust or Go, and interest in how Windows opens files | Master's thesis, final-year project |
<!-- end -->

## Find one that fits you

- **Want something people use after a month?** The right window for a link, the packaged-app finder, the logbook.
- **Want a clear result for a report?** The crash test for settings files, the layout-only check, the installer list. They end in a table.
- **Want to do research?** Permission in plain words, permission windows, handing work to another AI, how long an AI answer takes.
- **Want something hard?** `try` for Windows.

Not sure whether an idea is any good, one of these or your own? [Judge it in one hour](judge-an-idea.md).

**With an AI assistant:** give it this address and say what you know, how much time you have and what interests you:
`https://ahsanilya-s.github.io/claude-desktop-multi-instance/ideas/ideas.json`. Then let it search for what has changed since the date on
the idea, and open the links yourself. An assistant will tell you that your idea is new. It cannot know.

## What you can rely on, and what not

- The links in "Is it real?" and "What exists" were opened in December 2026. "None was found" means that two searches with different words did
  not find one, not that there is none.
- Before the pages went online, an AI with the task to prove them wrong read all of them against their sources. Eight sentences about what
  exists were wrong and are corrected. There will be more: [tell us](https://github.com/ahsanilya-s/claude-desktop-multi-instance/issues).
- Sizes and months are guesses.
- "Not checked" stands where something was not checked. Begin there.
- You may use everything here, also for a product: [MIT licence](../LICENSE). Your university may want you to name your sources.

## Has somebody built it already?

Perhaps, and perhaps last week: nine of the tools named on these pages were made in December 2026. Search again before you begin. If you find
one, the idea is not dead. Build on it, compare two of them, or answer the questions on the page: tools are many, and numbers are rare.

## Looked at and left out

These come up often, and good answers exist already. Take one only if you know what is missing in them:

| Idea | For example |
| --- | --- |
| Find passwords and keys in the logs of AI tools | [whatileaked](https://github.com/selan-ai/whatileaked), [broomsticks](https://github.com/digitaldrreamer/broomsticks) |
| Show how much of a plan's limit is used | [ccusage](https://github.com/ccusage/ccusage), [Claude-Usage-Tracker](https://github.com/hamed-elfayome/Claude-Usage-Tracker) |
| Test prompts and compare models | [promptfoo](https://github.com/promptfoo/promptfoo) |
| Boards on which several AI agents share tasks | [kanbots](https://github.com/leodavinci1/kanbots), [agent-viewer](https://github.com/hallucinogen/agent-viewer) |
| Search old AI conversations | [omnilogue](https://github.com/jhlee0409/omnilogue), [coding_agent_session_search](https://github.com/Dicklesworthstone/coding_agent_session_search) |
| A long list of project ideas | [FinalYear-Project-Ideas](https://github.com/praveenscience/FinalYear-Project-Ideas) and many more. This list is short and has sources |

## Add one, or say what became of it

Open an [idea issue](https://github.com/ahsanilya-s/claude-desktop-multi-instance/issues/new?template=project_idea.yml) or copy
[the template](TEMPLATE.md) and send a pull request. It needs a person with the problem and at least two sources that others can open.

You are building one of these? Tell us in the [discussions](https://github.com/ahsanilya-s/claude-desktop-multi-instance/discussions). Your
project gets a link here, also if the answer was "it does not work". That saves the next one half a year.
