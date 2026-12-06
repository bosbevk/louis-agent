---
name: finish-a-feature
description: Closes a feature, a cleanup or a child of a parent on its last step. Use when a plan's last step is reached or its done-when is met, before the pull request that finishes the work. Holds the list a feature finishes by, with its work-log rows, the docs of every project it touched, the write-up, and the plan folded and deleted.
---

# Finish a feature

The feature's *Done when* is met. This closes it, so the work log, the docs and the code agree again. Four stops come
first.

1. **All of the list goes in the same commit**, so the work log, the specs and the docs never drift apart. Nothing is
   left for a later tidy-up.
2. **A live eval run waits for Louis's go.** It spends money.
3. **A new ADR waits for his approval.** Propose it in a few lines, the rule and its reason, before the file is
   written.
4. **`main` is merged in and the full suite of unit tests passes before the pull request.** That is in `/ship-it`.

## Finishing a feature

A cleanup (`CL`) finishes by the same list, and so does each child of a parent (`F49.1`).

1. **The work log:** delete the feature's open row, and add its done row (id, date, what in a few
   words) under *Features* (or *Cleanups* for a `CL`) in the [work log](../../../src/docs/work-log.md), newest first, with the
   count above (`WorkLogTests` holds the counts).
2. **The features folder** (`src/docs/features/`): if the feature has a doc there, it is folded and its row leaves that folder's table (step 10).
3. **Spec:** if a spec in `src/docs/specs/` lists the feature in its *Implementation* map, mark it done there, and
   change anything the build proved different (for example F4's two cache markers instead of three).
4. **Limitations:** if the feature removes a known limitation (F10: tool rounds), delete it from the
   work log's [Known limitations](../../../src/docs/work-log.md#known-limitations) (the one list).
5. **Measure:** for a feature that changes cost or quality, run its eval on Louis's go, since a live run spends
   money, and the write-up names the run and its numbers. The evals are being rebuilt
   ([ADR 0134](../../../src/docs/adr/0134-an-eval-is-one-file-of-conversations.md)), so until they run again the
   write-up says plainly that no eval measured it.
6. **The docs of every project it touched** (Louis, 2026-11-13): list the projects the feature's commits changed
   (`git diff --name-only main...HEAD`, by folder). For each one, read its design doc and its how-to (both show under
   `docs/` in the project in Rider) against the code as it is now: the parts, the structure table, the settings, how
   to extend it. Its pictures too: one that no longer shows the code is changed in its JSON and redrawn with the tool
   ([Draw a diagram](../../../src/docs/guides/draw-a-diagram.md)), never by hand. Then what users see (settings in
   [SETUP](../../../src/docs/SETUP.md)), and the lists no single feature owns, when the feature adds a project, a pack, a host or a
   setting: the README's *Where it stands*, the [ROADMAP](../../../ROADMAP.md)'s *What exists*, the indexes
   ([docs](../../../src/docs/README.md), [projects](../../../src/docs/projects/README.md), [guides](../../../src/docs/guides/README.md)) and the project
   structure in the [development guide](../../rules/repo-map.md). Last, the
   [feature catalogue](../../../src/docs/catalogue/README.md): the feature's row on its area's page says what it
   does, how far it is built and where it lives, a Planned row it builds becomes Built or Partial, and each new
   pack, tool, package or route is named there (`CatalogueTests` fails on one it doesn't name). Then search
   `src/docs/` and `.claude/` for the feature's id, and fix every sentence that still speaks of it as coming.
7. **Decisions:** if the feature made a lasting decision, its [ADR](../../../src/docs/adr/README.md) is in the same PR; a decision it
   changed is superseded, not edited.
8. **Goal map:** in [docs/GOAL.md](../../../src/docs/GOAL.md#what-im-learning-the-whole-agent-architecture), move what the feature
   delivered into *Have today* and drop it from *Planned* or *Missing*; if it closes an open row in *Later*, remove
   that row.
9. **Write-up** (Louis, 2026-11-13): every feature and cleanup adds its section to the write-up of the skill it teaches
   in [docs/learning/](../../../src/docs/learning) (a new file when the skill has none yet), and its words to that write-up's row
   in the [list](../../../src/docs/learning/README.md): what was built, what was measured, the trade-offs, what didn't work. Claude
   writes it, for Louis to read afterwards. `WriteUpsTests` fails for a done row no write-up names; the ones owed
   on 2026-11-13 are listed in it, and that list only shrinks.
10. **Fold and delete** (Louis, 2026-10-28): move what lasts in the feature's plan, and in its doc if it has one (how
    it works, its settings, its limits, its open items), into its project's design doc in
    [docs/projects/](../../../src/docs/projects/README.md), its numbers and lessons into the write-up, and any open item into the
    work log's open table; then delete the plan, its pictures and the doc with `git rm`, and take the plan's row
    out of the plans' index and the doc's out of that folder's table. If the session refuses `git rm`, stop and
    give Louis the command; the commit waits until they are gone. The work log's row (step 1) is what stays.

## Then

`/ship-it`, for the pull request that finishes the work.

## An example

F35, the cook's recipe sources, closed by this list. Its open row went and its done row came in. Its
lessons became the write-up `src/docs/learning/05-structured-outputs.md`, named in the write-ups' list. What lasts
of its plans went into the projects' design docs, and the plans were deleted in the pull request that closed it.

## References

- [The work log](../../../src/docs/work-log.md), held by `WorkLogTests`
- [The write-ups](../../../src/docs/learning/README.md), held by `WriteUpsTests`
- [ADR 0013: the documentation's structure](../../../src/docs/adr/0013-documentation-structure.md), why a done plan
  is deleted
- [The goal's skill map](../../../src/docs/GOAL.md)
