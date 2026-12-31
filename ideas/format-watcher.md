# A watcher for file formats that nobody documents

Useful tools read the files of other programs: chat histories, settings, caches. Nobody promises that these stay the same, and one
update can break several tools at once. A watcher could learn how the files look, notice what is new and tell the authors before users do.

| | |
| --- | --- |
| What you build | A public history of the shapes of files that other tools depend on |
| Kind | Developer tool, data |
| Level | Final-year project, master's thesis |
| Size | 3 to 5 months (a guess); it grows with data |
| You need | JSON in any language, CI for the runs |
| Field | Data formats, software maintenance |
| Sources read | 2 requests to a maker, own experience |
| Updated | 31 December 2026 |

## The problem

A tool reads `config.json` of an app. After an update a field is a list instead of a text. The tool crashes, or worse, shows a wrong number.
Its author learns it from a complaint.

## Is it real?

Users asked for a documented schema of the session files of Claude Code
([#53516](https://github.com/anthropics/claude-code/issues/53516), April 2026). The request was closed as not planned. A
[second report](https://github.com/anthropics/claude-code/issues/47977) shows that even the place of such files surprises people. Twinstance
reads these files as well and has to say in its README that any update can break this.

Not checked: how often such formats really change. That is the first thing the project would find out.

## What exists

Schema inference from examples is well known (for JSON for example [quicktype](https://github.com/glideapps/quicktype)). Schema registries
exist for data that you produce yourself. No tool was found that watches formats made by **others** over many versions.

## First version

1. Take samples of a format and learn its shape: fields, types, which are always there, which values come from a short list.
2. **Keep the shape, never the content.** No text of a person leaves the PC. This has to be true in the code, not only in the promise.
3. Compare the shape of version B with version A. Three kinds of news: added, gone, changed its type or meaning.
4. For each piece of news say who is affected: a tool declares in a small file which fields it reads.
5. Publish the shapes as a history that everybody can look at.

## Questions worth answering

- How stable are undocumented formats? Take five apps and all versions of one year. How many changes would have broken a reader?
- How many samples does it take until a new shape is really new, and not just rare?
- Can a change of **meaning** be seen? The field `used` stays a number, but was a share and is now a percentage. Look at the spread of the
  values.

## Hard parts

- Rare shapes. After 100 files you have not seen what happens at a limit or after a crash.
- Getting samples in an honest way: your own files, made-up sessions, or people who send shapes on purpose.
- Read what the maker's terms say about such files, and do not take programs apart.

## Start from here

- [JsonLines.cs](../src/Twinstance/Core/Work/JsonLines.cs) goes through gigabytes without building objects, [explained here](../notes/very-long-json-lines.md)
- [Usage.cs](../src/Twinstance/Core/Usage.cs) shows how a reader behaves well when a field is missing: "no figure", never 0

## What could go wrong

The watcher becomes the thing that breaks. Let it fail loudly and alone.
