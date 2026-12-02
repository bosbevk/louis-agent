# 5 · Structured outputs: what F35 taught

> **Skill:** #5 in the [goal](../GOAL.md)'s map · **Stage:** F35 Recipe sources, with its children F35.1, F35.2, F35.4
> and F35.5 (2026-11-03 to 2026-11-05), then F41.3.2, the skill as a typed draft (2026-12-02), and FX326, its two JSON fields typed as objects
> (2026-12-03) · **Next:** results between agents typed from a schema (F39)

This skill is usually about what a model *writes*: ask for a shape, check it in code. F35 taught the other half first:
what a model *reads*. If a recipe reaches the model as checked data instead of a page of prose, its amounts can be
trusted, and a program can test the answer against them.

![Structured outputs: a page's own recipe data read first, a numbered print, checks that can test the answer, and what didn't work](diagrams/05-structured-outputs.svg)

## Before and after

**Before F35** the cook wrote recipes from search snippets and page text, and nothing could say whether they were right.
There was no check on it, because there was nothing to compare with.

**After F35** the cook searches recipe sites and reads a page with `ReadRecipe`, which prints the page's own data as
numbered lines. The eval then asks two things it couldn't ask before: did the recipe come from a page the cook read, and
is it that page's recipe?

All runs are the recipes eval, 3 repeats of 10 dishes, 30 answers each:

| Run | What it was | From a page it read | Judge: it's that page's recipe | Time | Cost an answer |
|---|---|---|---|---|---|
| `0722c7408705` | First measure, no minion | 25 | 28 | 60 s | $0.0070 |
| `8d9c642016ac` | With a minion on Haiku | 24 | 24 | 70 s | $0.0075 |
| `79ea99b3ec08` | Report shown as it is, calculator, no minion | 30 | 27 | 52 s | $0.0059 |
| `713d617be18b` | The same commit, with a local minion | 30 | 27 | 60 s | $0.0063 |

**The final code was not measured.** The two runs started after those fixes were both stopped, and F35 was closed on
Louis's call. So nothing here proves what the last fixes did to accuracy, time or cost. Those fixes are: more sums for the
calculator, whole eggs, servings as people, no shop question, the shop lookup first, the photo check and map links.

## What changed

Data first, text second ([ADR 0067](../adr/0067-a-pages-own-data-before-its-text.md)). Many recipe pages hide a
schema.org `Recipe` in their HTML for search engines. `SchemaOrgRecipe` is a Data Mapper: sites write the same recipe
in many shapes, and this is the one class that knows them, so the rest of the pack only sees a `Recipe` record.

Whole or not at all. A `Recipe` with no ingredients or no steps isn't returned. The page is read as text instead, and
the print says so, so the model never takes a page's prose for a recipe the page marked up.

A numbered print, not JSON. A model quotes a line by its number and reads a list better than braces.

The check can read the same thing. Because the print is exact, a judge can be shown the page and the answer, and a
fixed rule can test the link. Structure is what made this measurable at all.

## What didn't work

Structured data can be wrong. Taste's data says `1 serving` on a bobotie whose page says *Serves 6 to 8*. The judge
believed it, and wanted 4 kg of mince for four people. Reading data first is a default, not a promise, so a yield of
exactly one now gives way to the page's own words. The Food Fox's data names a photo on a server that no longer
answers.

Broken data stays broken. We tried reading Boerekos's JSON with a stray comma allowed. The real problem was a double
comma, and the data had no steps anyway, so we took the change back out. The fix would have helped no real page.

A minion that saves nothing. A free local model doing the search sounded like an easy saving. The search was only
about 7% of an answer, and the whole answer came out 7% dearer and 8 s slower, at the same accuracy
([ADR 0081](https://github.com/bosbevk/louis-agent/blob/puls-moved-out/demos/puls/docs/adr/0081-the-cook-searches-for-itself.md)). Measure the whole answer, not the
part you changed.

A check that passes broken things. `recipe-image` asked where an image came from, never whether it loads, and passed 8
of 55 images that wouldn't load from this PC. Some of those may load in a browser, which is why it's only a sign.

The photo check broke working photos (FX46). The first version counted any failure as *gone*. Food & Home's photos sit
on a host whose `robots.txt` answers 500, so our rules forbid the fetch, and good photos vanished: 3 of 5 answers had
one, against 27 of 30 before. The unit tests passed, because their fake fetcher had no site rules, and Louis caught it
by looking at the answers. "We may not check" isn't "broken".

## What it taught, in one line each

Put the rule where it can hold. Arithmetic in the prompt kept slipping (1 teaspoon × ⅔ as 2⅔), and code doesn't
([ADR 0080](../adr/0080-a-tool-when-it-improves-the-prompt.md)). A tool still needs using: the cook called the
calculator in 13 of 30 answers.

Don't pay a model to copy. Puls's answer was about 96% the cook's report, at the output rate. Showing the report as it
is removed a whole request ([ADR 0079](../adr/0079-show-a-specialists-report.md)).

A judge has to be able to tell. The local judge caught 5 of 12 answers we broke on purpose, and the paid one all 12.
Try a judge on known-bad answers before trusting its passes.

Read a number with its noise. The paid judge agrees with itself on about 25 of 30, so 27 against 28 is no difference.

## F41.3.2: a draft the model proposes, checked whole (2026-12-02)

F35 was about what a model reads. F41.3.2 is the other half, the one most people mean: what a model writes, given a
shape, and checked in code. The agent can make a skill of its own, a folder with a `SKILL.md`, a JSON Schema of its
parameters, a script and one example call. Before this, `CreateSkill` took those as five loose strings and stopped at
the first thing wrong. A draft with seven mistakes came back seven times, one mistake each, and the model paid a whole
round for every one.

**One typed proposal, checked in stages.** `CreateSkill` now takes one parameter, a `SkillDraft` record, and
`SkillDrafting` checks it in four stages: the name, the files, the example's arguments, then a real run of the
example. A stage that finds anything answers with every problem it found, one line each, the field it is in and, where
there is a known set, the valid options ("use .py, .ps1, .sh"). That is Fowler's Notification pattern, a list of
`DraftProblem`s collected instead of an exception thrown at the first. A later stage runs only once the earlier ones
are clean, so the script never runs on files that don't read. It is Anthropic's evaluator-optimizer loop with code as
the evaluator: the model proposes, the code says exactly what's wrong, and the model fixes it. And a draft is proved in
a staging folder beside the drafts, then published whole, so a failed attempt never touches a draft that already waits.

**The measure, against a prediction made first.** A trap eval, `skill-traps`, hands the agent one skill's files
verbatim with seven mistakes in them, each one a check finds alone: a name with a capital and an underscore; a
description with a colon, a Ruby script and two parameter types no call can hold; and an example that leaves out the
required argument and names one the skill doesn't take. The agent submits it as given, then fixes only what is
refused. The plan predicted seven `CreateSkill` calls to a clean draft before, and four after: the name, the files'
four problems at once, the example's two at once, then clean. Each side ran twice with three repeats on Haiku, the
run files are kept in `demos/louis-agent/recordings/evals/skill-traps/runs/`, and one read-only script,
`count-rounds.ps1`, counts all of them the same way.

| Side | Runs | Calls to a clean draft, each repeat | Mean | Drafted | Cost (agent, judge) |
|---|---|---|---|---|---|
| Before | `20261202-154835`, `20261202-154950` | 7, 7, 7, 7, 7, 7 | 7.0 | 6 of 6 | $0.028, $0.003 |
| After | `20261202-171730`, `20261202-171827` | 5, 5, 5, 6, 5, 6 | 5.3 | 6 of 6 | $0.025, $0.003 |

The before side was exactly the prediction. The after side beat the old code by almost two rounds, and missed the
prediction by more than one.

**Why it missed, read from the calls.** The first two stages did just what was planned: call one named the bad name,
and call two listed all four file problems together, and the model fixed all four at once. Every extra round was in
the example. A `JsonElement` field gets no `type` in the schema Microsoft.Extensions.AI writes, so nothing told the
model the example is an object. When the five fields were loose, it guessed an object every time. Nested in the
record, beside three strings and a `parameters` field that is JSON *as text*, it sent the example as a string in
every repeat. The answer to that was the general "the arguments must be a JSON object", which checks first and stops,
so the example's two real problems were never listed. In two repeats the model then over-corrected and sent
`parameters` as an object too, which failed in binding before our code ever saw it. Those are the two sixes.

**What it taught.** A field with no type in a schema is a guess, and the guess changes with the shape around it.
Nesting the proposal was right for every field that said its type, and wrong for the one that didn't. And a check
that stops early is the old problem again, inside a stage: listing every problem only helps if no check before them
ends the answer. FX326 types both JSON fields as objects and says precisely when either comes as text, and these
after runs are its before.

**Typing the two fields, and what it measured.** FX326 marks the parameters and the example with a small attribute,
which the engine's schema hook reads to write `"type": "object"` for each. They stay `JsonElement`, so a field sent as
text still binds, and the first stage then answers it as a problem of its own field, beside the name's. The
prediction, before any run, was four calls: one per stage, since no field would cost a round of its own any more. The
trap eval ran once, three repeats, and every repeat took exactly four. The first call was refused for its name alone.
The second listed the files' problems all at once: the description's `: `, the `.rb` script, and the rest. The third
listed the example's two, a required parameter left out and one the skill doesn't take. The fourth drafted cleanly.
Neither field came as text in any repeat, so the new problem was never needed: once the schema said `object`, the
model sent an object. From seven calls, to 5.3, to four, each step a thing the schema or the answer now says that it
used to leave to a guess. The run cost USD 0.0107 for the agent and 0.0013 for the judge.

## What's left

Typed results between agents are F39, still ahead. Two things this write-up once listed as left are built: the recipe library, with our own
copies as one more source, came with F35.3 ([its write-up](08-memory-and-retrieval.md)), and `ScaleRecipe` (F48.1)
scales a recipe from its yield, a range such as *4 to 6* included.

---
[Docs index](../README.md) · [Goal](../GOAL.md) · [All write-ups](README.md)
