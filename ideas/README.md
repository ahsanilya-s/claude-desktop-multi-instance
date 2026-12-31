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
| [A check that says "this change is layout only"](layout-only-check.md) | A pull request check that says what is only moved or wrapped, and shows the rest | Developer tool | The parser of one language: Roslyn, TypeScript or tree-sitter | Final-year project |
| [A statement on AI use, made from your own logs](ai-use-statement.md) | A first draft of the statement, made from the logs on the PC, for the student to correct | Tool for people | Any language that reads JSON and text files | Final-year project |
| [A project logbook that writes its own first draft](project-logbook.md) | A weekly page from commits and files, with the two questions only you can answer | Tool for people | Git and any language | Final-year project |
| [Claims in documents that check themselves](claim-checker.md) | A build step that warns when a sentence in a document is no longer true | Developer tool | Any language, HTTP, some text comparison | Final-year project, open source |
| [Every screen of a desktop program, in a picture, for each change](screen-catalogue.md) | One page with pictures of all windows, old beside new, for each pull request | Developer tool | C# with WPF, WinForms, WinUI or Avalonia, GitHub Actions | Final-year project, open source |
| [A checker for Urdu and other right-to-left text in user interfaces](nastaliq-check.md) | A tool that puts real Urdu text into a page and reports what is cut off | Developer tool | JavaScript or C#, and somebody who reads Urdu | Final-year project |
| ["Where did this app put my files?" for packaged Windows apps](packaged-app-finder.md) | A window that shows where a Store app keeps its files, and saves a copy of them | Tool for people | C#, C++ or Rust, Windows | Own product, final-year project |
| [What does this installer leave behind? A public list for each release](install-footprint.md) | A public list of what popular programs leave on a PC after removal | Data, developer tool | PowerShell or C#, a virtual machine or GitHub Actions | Final-year project |
| [A watcher for file formats that nobody documents](format-watcher.md) | A public history of the shapes of files that other tools depend on | Developer tool, data | JSON in any language, CI for the runs | Final-year project, master's thesis |
| [Permission in plain words, with a read-back that people check](permission-sentences.md) | A reader for sentences about access, and a test of which read-back people check | Research with a prototype | Any language, 20 to 30 people for a study; a language model is optional | Master's thesis, final-year project |
| [Do people understand what they allow? A test bench for permission windows](permission-windows.md) | A page that shows permission windows during a task and measures what was understood | Research with a prototype | A web page, simple statistics, 30 or more people | Final-year project |
| [Handing work to another AI: briefs by rules against briefs by a model](handover-briefs.md) | An experiment: the same half-done tasks, handed over in four ways | Research, measurement | Any language, statistics, some money for model calls or a local model | Master's thesis, research |
| [How long until an AI assistant answers a new fact correctly?](ai-answer-delay.md) | Public data on when new facts are answered, and whether they are answered right | Research, data | Any language, a website, access to 3 to 5 assistants | Final-year project, master's thesis |
| [`try` for Windows: see what a command would change before it does](try-for-windows.md) | A command that runs another one, shows what it would change, and asks | Developer tool, systems | C, C++, Rust or Go, and interest in how Windows opens files | Master's thesis, final-year project |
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

- The links in "Is it real?" and "What exists" were opened in December 2026. "No tool was found" means that a search did not find one, not
  that there is none.
- Sizes and months are guesses. Nobody has built these yet, as far as we know.
- "Not checked" stands where something was not checked. Begin there.
- You may use everything here, also for a product: [MIT licence](../LICENSE). Your university may want you to name your sources.

## Looked at and left out

These come up often, and good answers exist already. Take one only if you know what is missing in them:

| Idea | Why not |
| --- | --- |
| Find passwords and keys in the logs of AI tools | Several open-source scanners appeared in 2026 |
| Show how much of a plan's limit is used | Dozens of trackers |
| Test prompts by changing them on purpose | At least two open-source tools, and papers |
| Boards on which several AI agents share tasks | Many, and the tools themselves add it |
| Search old AI conversations | Built into some tools, many add-ons |
| Find out what is missing in documentation from people's questions | Sold by several companies |
| A list of project ideas by an AI, without sources | Hundreds. That is why this one has sources |

## Add one, or say what became of it

Open an [idea issue](https://github.com/ahsanilya-s/claude-desktop-multi-instance/issues/new?template=project_idea.yml) or copy
[the template](TEMPLATE.md) and send a pull request. It needs a person with the problem and at least two sources that others can open.

You are building one of these? Tell us in the [discussions](https://github.com/ahsanilya-s/claude-desktop-multi-instance/discussions). Your
project gets a link here, also if the answer was "it does not work". That saves the next one half a year.
