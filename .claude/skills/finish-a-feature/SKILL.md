---
name: finish-a-feature
description: Closes a feature, a cleanup or a child of a parent on its last step. Use when a plan's last step is reached or its done-when is met, before the pull request that finishes the work. Holds the list a feature finishes by, with its GitHub issue, the docs of every project it touched, the write-up, the plan folded and marked Done, and the row on the /now page.
---

# Finish a feature

The feature's *Done when* is met. This closes it, so the records, the docs and the code agree again. Four stops come
first.

1. **All of the list that is in this repository goes in the same commit**, so the specs, the docs and the `/now` page
   never drift apart. Nothing is left for a later tidy-up. The issue closes when the pull request merges.
2. **A live eval run waits for Louis's go.** It spends money.
3. **A new ADR waits for his approval.** Propose it in a few lines, the rule and its reason, before the file is
   written.
4. **`main` is merged in and the full suite of unit tests passes before the pull request.** That is in `/ship-it`.

## Finishing a feature

A cleanup (`CL`) finishes by the same list, and so does each child of a parent (`F49.1`).

1. **The task record:** close its GitHub issue with a comment that names the pull request and the date, mark the board
   item Done, and keep its relation links. GitHub Issues is the only record of what is open and done: add no row to
   `src/docs/work-log.md`, which is history.
2. **The feature detail:** if a private planning repository page describes the feature, fold lasting details into the project doc and mark the page Done.
3. **Spec:** if a spec in `src/docs/specs/` lists the feature in its *Implementation* map, mark it done there, and
   change anything the build proved different (for example F4's two cache markers instead of three).
4. **Limitations:** if the feature removes a known limitation, update the private planning repository page *Work log · Known limitations*.
5. **Measure:** for a feature that changes cost or quality, run its eval on Louis's go, since a live run spends
   money, and the write-up names the run and its numbers. The evals are being rebuilt
   ([ADR 0134](../../../src/docs/adr/0134-an-eval-is-one-file-of-conversations.md)), so until they run again the
   write-up says plainly that no eval measured it.
6. **The docs of every project it touched** (Louis, 2026-11-13): list the projects the feature's commits changed
   (`git diff --name-only main...HEAD`, by folder). For each one, read its design doc and its how-to (both show under
   `docs/` in the project in Rider), and what `src/docs/architecture/` says of it, against the code as it is now: the
   parts, the structure table, the settings, how to extend it. Its pictures too: one that no longer shows the code is
   changed in its JSON and redrawn with the tool ([Draw a diagram](../../../src/docs/guides/draw-a-diagram.md)), never
   by hand. Then what users see (settings in [SETUP](../../../src/docs/SETUP.md)), and the
   lists no single feature owns, when the feature adds a project, a pack, a host or a setting: the README's *Where it
   stands*, the relevant project pages, the indexes
   ([docs](../../../src/docs/README.md), [projects](../../../src/docs/projects/README.md), [guides](../../../src/docs/guides/README.md)) and the project
   structure in the [development guide](../../rules/repo-map.md). Last, the
   [feature catalogue](../../../src/docs/catalogue/README.md): the feature's row on its area's page says what it
   does, how far it is built and where it lives, a Planned row it builds becomes Built or Partial, and each new
   pack, tool, package or route is named there (`CatalogueTests` fails on one it doesn't name). Then search
   `src/docs/` and `.claude/` for the feature's id, and fix every sentence that still speaks of it as coming.
   Each craft builds its own docs ([ADR 0145](../../../src/docs/adr/0145-each-craft-builds-its-own-files.md)), and the
   path guard holds it: a project's design doc and its pictures (`docs/projects/**`, under `src/`, `packs/` or a demo)
   go in the software engineer's brief, and every other doc and picture on this list in the technical writer's. A docs
   step that spans both is two briefs, one for each.
7. **Decisions:** if the feature made a lasting decision, its [ADR](../../../src/docs/adr/README.md) is in the same PR; a decision it
   changed is superseded, not edited.
8. **Goal map:** in [docs/GOAL.md](../../../src/docs/GOAL.md#what-im-learning-the-whole-agent-architecture), move what the feature
   delivered into *Have today* and drop it from *Planned* or *Missing*; if it closes an open row in *Later*, remove
   that row.
9. **Write-up** (Louis, 2026-11-13): every feature and cleanup adds its section to the write-up of the skill it teaches
   in [docs/learning/](../../../src/docs/learning) (a new file when the skill has none yet), and its words to that write-up's row
   in the [list](../../../src/docs/learning/README.md): what was built, what was measured, the trade-offs, what didn't work. Claude
   writes it, for Louis to read afterwards. No test checks it, so read the row back in the list before the commit.
10. **Fold the plan and mark it Done** (Louis, 2026-10-28): move what lasts in the feature's plan, and in its doc if it has one (how
    it works, its settings, its limits, its open items), into its project's design doc in
    [docs/projects/](../../../src/docs/projects/README.md), its numbers and lessons into the write-up, and any open item into
    GitHub Issues. Mark the GitHub plan and feature detail Done after those records are updated.
11. **The `/now` page:** in `src/site/LouisAgent.SiteNow/public-work.json`, the feature's row says *Done* with its date
    (a child has a row of its own, which is how its parent's parts are counted), the parent's *Detail* says what is in
    and what is left. A *Detail* on an open row names by id only what is left, and says in words what is in
    (`PublicWorkTests`). When the next work has no parent on the page, it gets its own open row, and its id goes in the
    current milestone's *References*.
    Both sites read that file from `main` and nothing else fills it. Its words are for a visitor: no class names, and
    nothing private.

## Then

`/ship-it`, for the pull request that finishes the work.

## An example

F35, the cook's recipe sources. Its lessons became the write-up `src/docs/learning/05-structured-outputs.md`, named in
the write-ups' list. What lasts of its plans went into the projects' design docs. The plans were in this repository
then and were deleted in the pull request that closed it; a plan in the planning repository is marked Done instead.

## References

- GitHub Issues and the private planning repository, the system of record for work status and plans
- [The write-ups](../../../src/docs/learning/README.md), and the list of them
- [ADR 0013: the documentation's structure](../../../src/docs/adr/0013-documentation-structure.md), why a done plan
  is deleted
- [The goal's skill map](../../../src/docs/GOAL.md)
