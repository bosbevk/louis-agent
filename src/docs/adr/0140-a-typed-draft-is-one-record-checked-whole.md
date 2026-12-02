# 0140. A typed draft is one record, checked whole

**Status:** Accepted · **Date:** 2026-12-02 · **Recorded:** 2026-12-02 (F41.3.2, Louis's "yes, write the ADR for
typed drafts", on the rule his pick B1 of F41.3's review set: "every typed draft is shaped the same way")

![0140 at a glance: a draft the model proposes is one record, its tool's one parameter; it is checked in stages that each hand back every problem as a DraftProblem; it is proved aside and kept only whole; and a person decides on the version they read](diagrams/0140-a-typed-draft-is-one-record-checked-whole.svg)

## Context

Some of what an agent makes isn't a reply but a proposal that will be kept: a skill today, and a dispute letter for
the bill checker next (F171.3). Before F41.3, the skill came to `CreateSkill` as five loose strings, and the check
stopped at the first thing wrong. A draft with seven mistakes came back seven times, one mistake each, and on the
trap eval the model took seven calls to a clean draft in every repeat. Each new kind of draft would also have found
its own way to say what's wrong, so the person and the model would read a different shape for every one.

F41.3 settled the shape on the skill, and F41.3.2 built it. Louis's review of F41.3 set two things for every kind of
draft, not just the skill: its record nested as the tool's one parameter, "every typed draft is shaped the same
way", and a contract a dispute can implement "without knowing how skills work", so that F41.3 doesn't "become a
skill-validation system".

## Decision

- **A draft the model proposes is one record, its tool's one parameter.** The tool takes it as `draft`, one required
  object holding its fields, each with its description, as `CreateSkill(SkillDraft draft)` does. A new kind of draft
  is a new record in the project that owns it, shaped the same way.
- **Its check hands back every problem it finds, never only the first.** Each is a `DraftProblem`, in
  `LouisAgent.Abstractions`: the words the model reads, the field it is in, and the values that would do where there
  is a known set. `DraftProblem` names no kind of draft, so a pack's check of its own draft and the engine's check
  of a skill hand back the same thing, and neither depends on the other.
- **The check runs in stages, and a later stage only once the earlier ones are clean.** Each stage answers with all
  of its problems at once. A stage with an effect, such as running a skill's script, comes last, so nothing runs on
  a draft that doesn't read.
- **A draft is proved aside and kept only whole.** It is written and checked where nothing reads it, and published
  in one step only when every stage is clean; a failed attempt leaves a draft already waiting exactly as it was.
- **A person decides on the version they read.** The decision carries the draft's version, taken from its content,
  and holds only for that version, as ADR 0138 says for every decision about a draft.

This binds the framework and every pack: the engine's skill and any typed draft a pack adds.

## Consequences

- A new kind of draft writes its record, its stages and its texts, and gets the shape of the answer, the staging
  and the person's decision from what is already there. F171.3's dispute is the next one.
- The model fixes a whole stage in one round. On the trap eval, the skill went from seven calls to a clean draft to
  5.3 on average, the name and the files' four problems each answered at once.
- A nested record is a shape the model can misread. A field whose type the schema doesn't say is a guess, and the
  guess changes with the fields around it: the skill's example, a JSON object with no type, came as text in every
  repeat once it was nested, which cost the rest of the rounds. FX326 gave the skill's two JSON fields their type,
  `object`, through a marker the engine's schema hook reads.
- A stage that stops on its first check brings the old problem back inside the stage: the skill's example, given
  as text, was refused before its own problems were listed, until FX326 made a field sent as text a problem of its
  own field, said beside the name's problems in the first stage.

## Links

- The plans, with Louis's picks, as they stood when F41 closed:
  [F41.3, typed drafts](https://github.com/bosbevk/louis-agent/blob/f5e7eb261/src/docs/plans/F41.3-typed-drafts.md)
  and [F41.3.2, the skill as a typed draft](https://github.com/bosbevk/louis-agent/blob/f5e7eb261/src/docs/plans/F41.3.2-typed-drafts.md)
- How it works: [LouisAgent.Core](../projects/LouisAgent.Core.md),
  [LouisAgent.Abstractions](../projects/LouisAgent.Abstractions.md)
- What was learned: [Structured outputs](../learning/05-structured-outputs.md)
- Martin Fowler, [Replacing throwing exceptions with notification in validations](https://martinfowler.com/articles/replaceThrowWithNotification.html)

---
[Docs index](../README.md) · Related: [ADR 0138](0138-a-call-waits-for-a-person-bound-to-its-answer.md) · [ADR 0080](0080-a-tool-when-it-improves-the-prompt.md) · [ADR 0041](0041-json-through-records-by-hand-only-for-bytes.md)
