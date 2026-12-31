# Handing work to another AI: briefs by rules against briefs by a model

When an AI conversation gets too long, the work goes on in a new one with a short brief. Most tools let a model write it. Rules can choose it
from what was really said, for free. Which one leads to better work? No measurement was found. Make one.

| | |
| --- | --- |
| What you build | An experiment: the same half-done tasks, handed over in four ways |
| Kind | Research, measurement |
| Level | Master's thesis, research |
| Size | 4 to 6 months (a guess) |
| You need | Any language, statistics, some money for model calls or a local model |
| Field | AI tools, evaluation |
| Sources read | 4 papers |
| Updated | 31 December 2026 |

## The problem

The next conversation knows only the brief. If a rule such as "never touch the old table" is missing in it, the next one touches the old
table. Nobody sees at the time of the handover what was left out.

## Is it real?

Four papers from 2026 measure handovers between models, with briefs that models wrote:

- [Handoff Debt](https://arxiv.org/abs/2606.02875): with notes the next model needed 20 to 59% fewer steps (median).
- [The Handoff Tax](https://arxiv.org/abs/2608.24358): less than half of the lost quality came back.
- [HSC-Bench](https://arxiv.org/abs/2610.36523): 1,039 tasks for such handovers, six models.
- [AgentBaton](https://arxiv.org/abs/2610.35959): handing over at the right moment cut the cost by 65.9%.

None of them says how a brief made by rules does.

## What exists

The papers and their data, and many programs with a "summarise and go on" button. [One brief by rules](../notes/brief-without-a-model.md) is
in this repository, tested for what is in it and hardly for what follows from it.

## First version

1. Take 50 tasks with a check that says "solved": a small program with tests, for example from HSC-Bench.
2. Let a model work on each and stop it in the middle.
3. Four ways to go on: with everything, with a brief by a model, with a brief by rules, with nothing but the task.
4. Measure: solved or not, steps, cost, and **broken rules**. Put a rule into each first half that tests can check.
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

Both come out the same. Then rules are the better choice, because they are free and invent nothing. That is a result worth a paper.
