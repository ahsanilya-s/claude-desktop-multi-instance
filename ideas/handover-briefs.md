# Handing work to another AI: briefs by rules against briefs by a model

When an AI conversation gets too long, the work goes on in a new one with a short brief. Most tools let a model write it. Rules can choose it
from what was really said, for free. Inside one conversation both were compared; for a handover to a new one no comparison was found.

| | |
| --- | --- |
| What you build | An experiment: the same half-done tasks, handed over in five ways |
| Kind | Research, measurement |
| Level | Master's thesis, research |
| Size | 4 to 6 months (a guess) |
| You need | Any language, statistics, some money for model calls or a local model |
| Field | AI tools, evaluation |
| Sources read | 7 papers, 2 existing programs |
| Updated | 31 December 2026 |

## The problem

The next conversation knows only the brief. If a rule such as "never touch the old table" is missing in it, the next one touches the old
table. Nobody sees at the time of the handover what was left out.

## Is it real?

**It matters what is handed over, and more is not always better:**

- [Handoff Debt](https://arxiv.org/abs/2606.02875) (2026): the next model needed 20 to 46% fewer steps with notes than with the changed files
  alone (median), and 57 to 59% fewer with the whole history.
- [The Handoff Tax](https://arxiv.org/abs/2608.24358) (2026): a strong model took over from a weak one. The changed files alone brought back 64 and
  84% of the lost quality, a summary by a model 40 to 60%, the whole history 36 and 47%.
- [HSC-Bench](https://arxiv.org/abs/2610.36523) (2026): 1,039 tasks for such handovers, six models. It compares a state in fixed fields, the last
  messages, a told summary and everything.
- [AgentBaton](https://arxiv.org/abs/2610.35959) (2026): handing over at the right moment cut the cost by 65.9% on average.

**Rules against a model, inside one conversation:**

- [Compact-Bench](https://arxiv.org/abs/2610.31710) (2026): summaries by models kept at most 16.0% of the details that came up again later,
  picking by rules 79.1%.
- [The Complexity Trap](https://arxiv.org/abs/2508.21433) (2025): leaving out old results of tools by a rule halved the cost and solved about as
  many tasks as a summary by a model.
- [Wait... what was I doing?](https://arxiv.org/abs/2611.38421) (2026): the work kept its direction in 13 of 35 runs after a summary by a model, and
  in 12 and 24 after two ways by rules. The better one is the authors' own.

## What exists

- [The program of Handoff Debt](https://github.com/anjilab/agent-handoff-debt) (MIT): 75 tasks, cut at fixed places, with four ways to hand
  over.
- [RelayBench](https://github.com/Tbench-AI/relaybench) (December 2026): tasks in several legs, and a check for handover files. The company behind it
  reports 73.7% passed with such a file and 47.0% with the repository alone.
- [One brief by rules](../notes/brief-without-a-model.md) is in this repository, tested for what is in it and hardly for what follows from it.

**Missing:** rules against a model for a handover, at the same length, and a count of rules that were broken afterwards.

## First version

1. Take tasks with a check that says "solved", already cut in the middle: the 75 of Handoff Debt, or some of them.
2. Hand each over in five ways: everything, the changed files alone, notes by a model, a brief by rules, and both briefs together.
3. Give the two briefs the same length. Otherwise you measure length.
4. Put a rule into each first half that tests can check. Measure: solved or not, steps, cost, and **broken rules**.
5. Look at the failures by hand. What was missing?

## Questions worth answering

- Is a brief by rules as good as one by a model, at the same length? Where not, what kind of thing is missing?
- Do both together do better: rules for the facts, a model for the meaning?
- How often does a brief by a model say something that was never said? Search every sentence in the original.

## Hard parts

- Results differ from run to run. Do each at least five times, and plan the numbers before you start.
- A model that has seen the task in its training knows the answer without a brief. Use new tasks or change them.
- Models change every month. Write down name and date, keep all outputs.

## Start from here

- [Brief.cs](../src/Twinstance/Core/Work/Brief.cs) and its neighbours make the brief, [RandomBriefs.cs](../tests/Twinstance.Tests/Random/RandomBriefs.cs)
  makes conversations with known decisions and rules
- The order of what matters, in [the note](../notes/brief-without-a-model.md), is a guess from use. Your numbers could correct it

## What could go wrong

Both come out the same. Then rules are the better choice, because they are free and invent nothing. That is a result too.
