# 0143. A run records what it was measured on, and runs are compared under one judge

**Status:** Accepted · **Date:** 2026-12-07 · **Recorded:** 2026-12-07 (FX371, Louis's review of #690: "the judge
should be fixed within an evaluation comparison or baseline, not permanently fixed for all future evaluation work")
· **Changed before merge:** 2026-12-07, by Louis's second review of #690: FX373, a replay records the models of the
live run it plays back, and FX374, "Link, no delta", no change counted across judges; and by his third review: FX375,
"One group per judge", the trend of the last runs; and by his fourth review: FX376, flips counted under one judge,
and FX377, a re-grade under another judge keeps no mark · Amends
[0134](0134-an-eval-is-one-file-of-conversations.md)

![0143 at a glance: every run records the agent's and the judge's model as the host resolved them, a re-grade keeps the agent's and names its own judge, and a re-grade under another judge asks every criterion again](diagrams/0143-a-run-records-what-it-was-measured-on.svg)

## Context

An eval's numbers mean something only beside what produced them: the model the agent answered on, how hard it
thought, and the judge that marked its criteria. Under ADR 0134 a run's file held none of that. A profile's name in
the host's settings, such as `anthropic`, says nothing once the profile's model changes, and two runs could be laid
side by side on the eval's page with nothing to show that one was Haiku 5.5 at medium and the other Sonnet 5.5 at low,
or that a different judge marked them. A re-grade made it worse: it keeps every mark whose turn and criterion are
unchanged, so a re-grade under a new judge held marks from two judges in one run.

Three shapes were weighed. Six flat fields on the run, the provider, model and thinking twice, which is the same three
values written out twice for every reader to format. A record of who marked each mark, on every mark, which is exact
for a mixed run but grows every file and threads the judge through the grader for a case the rule below removes. Or
one small value for a resolved model, held twice on the run, which is what was picked.

## Decision

Every run records the model its agent answered on and the model that judged it, as the host resolved them: the
provider, the model's own id and how hard it reasoned, never a profile's name.

- A run holds `AgentModel` and `JudgeModel`, each a `ResolvedModel(Provider, Model, Thinking)`, read from the same
  settings its client was built from. A live run records the host's agent and its judge. A replay asks neither: it
  plays back a live run's answers and its judge's marks, so it records that live run's two models, whatever the host
  runs now. A replay played with no judge at all records none for the judge.
- A re-grade asks no agent, so it keeps the graded run's agent model, and records the judge it ran under.
- A judge is fixed within a comparison or a baseline, not for all future work. A re-grade under a judge other than
  the graded run's asks the judge for every criterion again, so every mark in a run is the judge it names. A person's
  flip carries over only where the new judge gave the answer it flipped. Changing the judge on purpose this way makes
  a new baseline that the run page tells apart by its judge.
- Both are required in a run's file. A file without them is refused by name, never read as a run on no model
  (ADR 0049).

## Consequences

Each run page shows the agent's model and the judge's, so a reader sees at once when two runs were measured
differently. A deliberate change of judge costs one judge call per criterion of the re-graded run, and only then. Run
files written before this are refused and must be moved out of a host's data folder; the five kept as the record in
`demos/louis-agent/recordings/evals/skill-traps/runs/` are read by no code and stay in their older shape. A run is
compared with the run before only when the same judge marked both. Under another judge the pages still link the run
before, so a reader can trace what it was measured against, but count no change and tag no conversation as now
passing or failing. They say "Judged by another judge — this run establishes a new baseline" instead, and every run
in a list names its judge. A trend of the last runs draws a group for each judge, headed by it, with its own bars
and its own missed criteria counted against the runs it marked, so no trend and no tally mixes two judges. How often
a person flipped a criterion is counted over the runs that one judge marked, since a flip corrects that judge's
mark. And a re-grade under another judge keeps no mark: every criterion was asked again, so each is a judge call,
even where the new judge gave the same answer.

## Links

- [ADR 0134: an eval is one file of conversations](0134-an-eval-is-one-file-of-conversations.md)
- [ADR 0049: nothing is backward compatible before a sale](0049-nothing-is-compatible-before-a-sale.md)
- [ADR 0123: ask the type](0123-ask-the-type.md)
- Anthropic, [Model IDs and versioning](https://platform.claude.com/docs/en/about-claude/models/model-ids-and-versions):
  a model id names a pinned version; Inspect AI, [eval logs](https://inspect.aisi.org.uk/eval-logs.html): a log
  records its model and its scorer, and a rescore writes a new log; read 2026-12-07
- FX371 in the [fixes table](../fixes/README.md); `src/evals/LouisAgent.Evals.Contracts/Runs/Models/`,
  `src/evals/LouisAgent.Evals/Runs/Regrader.cs`
